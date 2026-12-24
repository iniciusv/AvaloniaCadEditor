using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AvaloniaCadEditor.Application.Services;
using AvaloniaCadEditor.Infrastructure.Engines;
using AvaloniaCadEditor.UI.ViewModels;
using AvaloniaCadEditor.Views;

namespace AvaloniaCadEditor;

public partial class App : Avalonia.Application
{
	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			var geometryEngine = new MathGeometryEngine();
			var osnapService = new OSnapService(geometryEngine);
			var profileRecognitionService = new ProfileRecognitionService();
			var geometryKernel = new AvaloniaCadEditor.Infrastructure.OpenCascade.OpenCascadeGeometryKernel();
			var settingsProvider = new AvaloniaCadEditor.Infrastructure.Settings.JsonTessellationSettingsProvider();
			var evaluator = new AvaloniaCadEditor.Infrastructure.Scripting.RoslynSceneEvaluator();
			// O primeiro Run pagaria o JIT do Roslyn e a carga das referências; adianta isso em background.
			System.Threading.Tasks.Task.Run(AvaloniaCadEditor.Infrastructure.Scripting.RoslynSceneEvaluator.WarmUp);
			var selectionService = new SelectionService();
			
			var meshManager = new SceneMeshManager(geometryKernel, settingsProvider);
			var vcbService = new VcbInputService();
			var deletionService = new SceneDeletionService(selectionService);
			
			desktop.MainWindow = new MainWindow();
			var filePicker = new AvaloniaCadEditor.UI.Services.AvaloniaFilePickerService(desktop.MainWindow);
			
			var algorithms = new System.Collections.Generic.List<AvaloniaCadEditor.Application.Interfaces.IReconstructionAlgorithm>
			{
			    new AvaloniaCadEditor.Infrastructure.Engines.BaseFaceExtrusionAlgorithm(),
			    new AvaloniaCadEditor.Infrastructure.Engines.BaseProfileCutsAlgorithm(),
			    new AvaloniaCadEditor.Infrastructure.Engines.RansacReconstructionAlgorithm(),
			    new AvaloniaCadEditor.Infrastructure.Engines.BoundingBoxHeuristicAlgorithm()
			};
			var reconstructionService = new AvaloniaCadEditor.Application.Services.ShapeReconstructionService(algorithms, geometryKernel);
			var projectionService = new SketchProjectionService(meshManager, new AvaloniaCadEditor.Infrastructure.Geometry.ClipperPolygonUnion());
			
			var viewModel = new CadViewModel(geometryEngine, osnapService, meshManager, vcbService, deletionService, null!, profileRecognitionService, selectionService, settingsProvider, null, filePicker, reconstructionService, projectionService: projectionService,
				sceneFileWriter: new AvaloniaCadEditor.Infrastructure.Export.Collada.ColladaSceneWriter(),
				solidCraftExport: () => new AvaloniaCadEditor.Application.Export.SolidCraftExportService(
					new AvaloniaCadEditor.Infrastructure.OpenCascade.OpenCascadeGeometryKernel(),
					new AvaloniaCadEditor.Infrastructure.Export.SolidCraft.SolidCraftCli()));
			
			var scriptEditor = new SceneScriptViewModel(viewModel, evaluator, filePicker,
				confirmationService: new AvaloniaCadEditor.UI.Services.AvaloniaConfirmationService(desktop.MainWindow));
			viewModel.ScriptEditor = scriptEditor;

			var aiSettingsProvider = new AvaloniaCadEditor.Infrastructure.Settings.JsonAiSettingsProvider();
			// Harness de ferramentas da IA: ligado só aqui. Cada sessão ganha um kernel próprio, para o
			// cache das ferramentas não invalidar o da UI.
			var harnessStore = new AvaloniaCadEditor.Harness.Roles.JsonHarnessSettingsStore();
			// export_stl: grava em Documentos/AvaloniaCad/STL (ou StlExportFolder do harness_settings.json),
			// com um kernel novo a cada exportação e os settings de tesselação da tela.
			var stlExport = new AvaloniaCadEditor.Harness.Tools.Export.StlExportSetup(
				() => new AvaloniaCadEditor.Infrastructure.OpenCascade.OpenCascadeGeometryKernel(),
				new AvaloniaCadEditor.Infrastructure.IO.StlService(),
				settingsProvider.GetSettings,
				AvaloniaCadEditor.Harness.Tools.Export.StlExportSetup.DefaultFolder());
			var harnessFactory = new AvaloniaCadEditor.Harness.HarnessSessionFactory(aiSettingsProvider, harnessStore, evaluator,
				() => new AvaloniaCadEditor.Infrastructure.OpenCascade.OpenCascadeGeometryKernel(), stlExport: stlExport);
			var harnessSettings = new AvaloniaCadEditor.UI.ViewModels.Harness.HarnessSettingsViewModel(harnessStore, harnessFactory);
			viewModel.AiChat = new AvaloniaCadEditor.UI.ViewModels.AiChatViewModel(viewModel, scriptEditor, evaluator, aiSettingsProvider, harness: harnessSettings);

			var referenceGuideService = new AvaloniaCadEditor.Application.ReferenceGuides.ReferenceGuideService();
			viewModel.ReferenceGuides = new AvaloniaCadEditor.UI.ReferenceGuides.ReferenceGuidesViewModel(referenceGuideService, () => viewModel.Sketch.Features,
				reportError: message => viewModel.StatusText = message);
			viewModel.Drafting = new AvaloniaCadEditor.UI.Drafting.DraftingViewModel(viewModel,
				new AvaloniaCadEditor.Infrastructure.Scripting.RoslynLeverProbeFactory());

			// Biblioteca de peças: a pasta fica nas configurações; as miniaturas usam um kernel próprio, em segundo plano.
			var thumbnails = new AvaloniaCadEditor.Application.Library.PartThumbnailService(evaluator,
				() => new AvaloniaCadEditor.Infrastructure.OpenCascade.OpenCascadeGeometryKernel(),
				new AvaloniaCadEditor.Infrastructure.Library.DiskThumbnailCache());
			var library = new LibraryViewModel(scriptEditor,
				new AvaloniaCadEditor.Infrastructure.Library.DiskPartLibraryStore(), thumbnails, filePicker);
			viewModel.Library = library;
			library.CiteInChat = viewModel.AiChat.CiteLibraryPart;
			viewModel.AiChat.LibraryDocuments = () => library.LibraryDocuments;
			viewModel.ModelTree.SendPartToLibraryRequested += type => _ = library.SendToLibraryAsync(type);
			library.OpenPart = () => viewModel.EditContext;
			library.PickFace = viewModel.BeginFacePick;
			viewModel.PropertyChanged += (_, e) =>
			{
				if (e.PropertyName == nameof(CadViewModel.EditContext)) library.NotifyOpenPartChanged();
			};

			desktop.MainWindow.DataContext = viewModel;
		}

		base.OnFrameworkInitializationCompleted();
	}
}