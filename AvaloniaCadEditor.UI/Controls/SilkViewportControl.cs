using System.Collections.Generic;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using AvaloniaCadEditor.Domain.Entities;
using AvaloniaCadEditor.Domain.ValueObjects;
using AvaloniaCadEditor.UI.Controls.Input;
using AvaloniaCadEditor.UI.Controls.Input.ContextMenus;
using AvaloniaCadEditor.UI.Controls.Rendering;
using AvaloniaCadEditor.UI.ViewModels;
using Silk.NET.OpenGL;

namespace AvaloniaCadEditor.UI.Controls;

public class SilkViewportControl : OpenGlControlBase
{
    private GL? _gl;
    private readonly CameraState _camera;
    private readonly ViewportShaderManager _shaderManager;
    private readonly ViewportInputHandler _inputHandler;
    private readonly List<IRenderPass> _renderPasses;

    public CadViewModel? ViewModel => DataContext as CadViewModel;

    /// <summary>Exposed so overlays outside the GL surface (e.g. reference-guide labels) can
    /// project world points to screen space using the same camera used for rendering.</summary>
    public CameraState Camera => _camera;

    /// <summary>Raised after each GL frame, so screen-space overlays can reposition themselves
    /// exactly when the camera/viewport actually changed, without polling.</summary>
    public event System.Action? FrameRendered;

    /// <summary>Retângulo da seleção por arraste (null = esconder) e se é janela (true) ou
    /// crossing (false); desenhado pelo <see cref="SelectionBoxOverlay"/>.</summary>
    public event System.Action<Rect?, bool>? SelectionBoxChanged;

    public SilkViewportControl()
    {
        _camera = new CameraState();
        _shaderManager = new ViewportShaderManager();
        _inputHandler = new ViewportInputHandler();
        _inputHandler.SelectionBoxChanged += (rect, window) => SelectionBoxChanged?.Invoke(rect, window);
        _inputHandler.ContextMenuRequested += OpenContextMenu;

        // Exact rendering order preserved:
        // 1. Solid features (3D) — sombreado ou wireframe, um dos dois desenha (CadViewModel.IsWireframe)
        // 2. WorkPlane grid & axes — o depth das faces (sombreado ou prepasse do wireframe) vale
        //    daqui até o fim do quadro: a peça esconde grade, perfis e esboço atrás dela
        // 3. 2D profile faces
        // 4. Sketch wireframe & preview entities
        _renderPasses = new List<IRenderPass>
        {
            new SolidFeatureRenderPass(),
            new WireframeRenderPass(),
            new GridRenderPass(),
            new ProfileFaceRenderPass(),
            new PlaneReferenceRenderPass(),
            new SketchEntityRenderPass(),
            new AvaloniaCadEditor.UI.ReferenceGuides.ReferenceGuideRenderPass(),
            new AvaloniaCadEditor.UI.Drafting.DraftingRenderPass(),
            new ToolGuideRenderPass()
        };

        Focusable = true;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataContextProperty)
        {
            if (change.OldValue is CadViewModel oldVm)
            {
                oldVm.PropertyChanged -= ViewModel_PropertyChanged;
                if (oldVm.SelectionService != null)
                {
                    oldVm.SelectionService.SelectionChanged -= ViewModel_SelectionChanged;
                }
            }
            if (change.NewValue is CadViewModel newVm)
            {
                newVm.PropertyChanged += ViewModel_PropertyChanged;
                if (newVm.SelectionService != null)
                {
                    newVm.SelectionService.SelectionChanged += ViewModel_SelectionChanged;
                }
            }
        }
    }

    private void ViewModel_SelectionChanged()
    {
        RequestNextFrameRendering();
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (RequiresRedraw(e.PropertyName))
        {
            RequestNextFrameRendering();
        }
    }

    /// <summary>
    /// Propriedades do <see cref="CadViewModel"/> que mudam o que a viewport desenha. O realce do hover é
    /// aplicado por um timer depois que o mouse para, quando nenhum evento de mouse vai pedir um quadro: o que
    /// ficar fora daqui muda no ViewModel e não aparece na tela.
    /// </summary>
    public static bool RequiresRedraw(string? propertyName) => propertyName is
        nameof(CadViewModel.SolidMesh) or
        nameof(CadViewModel.Profiles) or
        nameof(CadViewModel.HoveredProfile) or
        nameof(CadViewModel.HoveredFeatureId) or
        nameof(CadViewModel.HoveredFaceProfile) or
        nameof(CadViewModel.IsWireframe) or
        nameof(CadViewModel.ProjectedPlaneReferences);

    protected override void OnOpenGlInit(GlInterface gl)
    {
        base.OnOpenGlInit(gl);

        _gl = GL.GetApi(gl.GetProcAddress);

        _gl.ClearColor(0.15f, 0.15f, 0.15f, 1.0f);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _shaderManager.Init(_gl);

        foreach (var pass in _renderPasses)
        {
            pass.Init(_gl);
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        if (_gl != null)
        {
            foreach (var pass in _renderPasses)
            {
                pass.Dispose(_gl);
            }

            _shaderManager.Dispose(_gl);
            if (_depthBuffer != 0)
            {
                _gl.DeleteRenderbuffer(_depthBuffer);
                _depthBuffer = 0;
            }
            _gl.Dispose();
            _gl = null;
        }

        base.OnOpenGlDeinit(gl);
    }

    // Depth buffer próprio, de 24 bits. Num contexto OpenGL ES (ANGLE no Windows, EGL no Linux) o
    // Avalonia cria o framebuffer do controle com GL_DEPTH_COMPONENT16; com near 0,1 e far de
    // 10 000+ isso não separa as faces e as de trás vazam pelas da frente (medido no Mesa/EGL:
    // 16 bits). Quando o framebuffer já vem com 24 bits ou mais, nada é trocado.
    private uint _depthBuffer;
    private int _depthWidth;
    private int _depthHeight;

    /// <summary>
    /// Garante que <paramref name="fb"/> tenha um depth de 24 bits do tamanho do controle em pixels.
    /// Reanexa a cada frame porque o Avalonia pode recriar o framebuffer ao redimensionar.
    /// </summary>
    private void EnsureDepthBuffer(GL gl, int fb)
    {
        gl.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            FramebufferAttachmentParameterName.DepthSize, out int depthBits);
        bool attached = _depthBuffer != 0 && depthBits >= 24;

        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        var size = PixelSize.FromSize(Bounds.Size, scale);
        if (attached && size.Width == _depthWidth && size.Height == _depthHeight) return;
        if (!attached && depthBits >= 24) return; // o framebuffer do Avalonia já tem precisão suficiente

        if (_depthBuffer == 0) _depthBuffer = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthBuffer);
        if (size.Width != _depthWidth || size.Height != _depthHeight)
        {
            gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24,
                (uint)size.Width, (uint)size.Height);
            _depthWidth = size.Width;
            _depthHeight = size.Height;
        }
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)fb);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, _depthBuffer);
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        if (_gl == null || Bounds.Height == 0 || Bounds.Width == 0) return;

        EnsureDepthBuffer(_gl, fb);
        _gl.Viewport(0, 0, (uint)Bounds.Width, (uint)Bounds.Height);
        _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

        _camera.AspectRatio = (float)(Bounds.Width / Bounds.Height);
        var viewMatrix = _camera.GetViewMatrix();
        var projMatrix = _camera.GetProjectionMatrix();

        _gl.UseProgram(_shaderManager.ShaderProgram);

        unsafe
        {
            _gl.UniformMatrix4(_shaderManager.Uniforms.ViewLoc, 1, false, (float*)&viewMatrix);
            _gl.UniformMatrix4(_shaderManager.Uniforms.ProjLoc, 1, false, (float*)&projMatrix);
        }

        var context = new RenderContext
        {
            ViewMatrix = viewMatrix,
            ProjMatrix = projMatrix,
            IdentityMatrix = Matrix4x4.Identity,
            ShaderProgram = _shaderManager.ShaderProgram,
            Uniforms = _shaderManager.Uniforms,
            Camera = _camera,
            ViewModel = ViewModel,
            Bounds = Bounds.Size,
            // Resolvido uma vez por frame, aqui, em vez de dentro de cada pass.
            Tessellation = ViewModel?.TessellationSettings ?? new Domain.Settings.TessellationSettings()
        };

        foreach (var pass in _renderPasses)
        {
            pass.Render(_gl, context);
        }

        FrameRendered?.Invoke();
    }

    public void SetStandardView(StandardView view, PartFrame? frame = null)
    {
        _camera.SetStandardView(view, frame);
        RequestNextFrameRendering();
    }

    public void SetOrthographic(bool orthographic)
    {
        _camera.IsOrthographic = orthographic;
        RequestNextFrameRendering();
    }

    public void HandlePointerWheelChanged(PointerWheelEventArgs e)
    {
        _inputHandler.HandlePointerWheelChanged(e, _camera, RequestNextFrameRendering);
    }

    public void HandlePointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        _inputHandler.HandlePointerPressed(e, this, Bounds.Size, _camera, ViewModel, RequestNextFrameRendering);
    }

    public void HandlePointerMoved(PointerEventArgs e)
    {
        _inputHandler.HandlePointerMoved(e, this, Bounds.Size, _camera, ViewModel, RequestNextFrameRendering);
    }

    public void HandlePointerReleased(PointerReleasedEventArgs e)
    {
        _inputHandler.HandlePointerReleased(e, this, Bounds.Size, _camera, ViewModel, RequestNextFrameRendering);
    }

    /// <summary>
    /// Menu do botão direito: no esboço, projetar a face/sólido sob o cursor
    /// (<see cref="SketchContextMenuBuilder"/>); com seleção, espelhar (<see cref="MirrorContextMenuBuilder"/>);
    /// sobre uma peça, enviá-la para a biblioteca (<see cref="LibraryContextMenuBuilder"/>). Em qualquer nível
    /// (cena, entidade aberta, esboço), esconder chanfros/fillets, por isso o menu sempre abre num clique sem arrastar.
    /// </summary>
    private void OpenContextMenu(Point position)
    {
        if (ViewModel is not { } vm) return;

        var items = new List<Control>();
        if (vm.CurrentMode == EditorMode.SketchEdit)
            items.AddRange(SketchContextMenuBuilder.Build(vm, vm.RaycastForProjection(RayAt(position)), RequestNextFrameRendering));

        void AddGroup(List<Control> group)
        {
            if (items.Count > 0 && group.Count > 0) items.Add(new Separator());
            items.AddRange(group);
        }

        AddGroup(MirrorContextMenuBuilder.Build(vm, RequestNextFrameRendering));
        if (vm.CurrentMode != EditorMode.SketchEdit)
            AddGroup(LibraryContextMenuBuilder.Build(vm, vm.PartTypeUnder(RayAt(position)), RequestNextFrameRendering));
        AddGroup([ViewportMenuItems.Toggle(AvaloniaCadEditor.UI.Resources.Strings.SuppressFilletsTemporarily, vm.IsFilletSuppressed,
            on => vm.IsFilletSuppressed = on, RequestNextFrameRendering)]);

        new ContextMenu { ItemsSource = items }.Open(this);
    }

    private AvaloniaCadEditor.Domain.ValueObjects.Ray RayAt(Point position) => _camera.ScreenPointToRay(
        new Vector2((float)position.X, (float)position.Y),
        new Vector2((float)Bounds.Width, (float)Bounds.Height));
}
