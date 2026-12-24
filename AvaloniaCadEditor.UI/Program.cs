using Avalonia;
using Avalonia.OpenGL;
using System;

namespace AvaloniaCadEditor;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // `AvaloniaCadEditor.UI.exe check <pasta> [--geometry]`: verifica uma cena sem abrir a janela.
        if (AvaloniaCadEditor.UI.Cli.CheckCommand.IsCheckInvocation(args))
        {
            Environment.ExitCode = AvaloniaCadEditor.UI.Cli.CheckCommand.Run(args);
            return;
        }

        // `list <pasta>` e `export <pasta> --nome X -o saida`: objetos da cena para STL, sem a janela.
        if (AvaloniaCadEditor.UI.Cli.ListCommand.IsInvocation(args))
        {
            Environment.ExitCode = AvaloniaCadEditor.UI.Cli.ListCommand.Run(args);
            return;
        }

        if (AvaloniaCadEditor.UI.Cli.ExportCommand.IsInvocation(args))
        {
            Environment.ExitCode = AvaloniaCadEditor.UI.Cli.ExportCommand.Run(args);
            return;
        }

        // `export-solidcraft <pasta> -o saida`: a cena como montagem do SolidCraft (STEP por peça + script + .sc).
        if (AvaloniaCadEditor.UI.Cli.ExportSolidCraftCommand.IsInvocation(args))
        {
            Environment.ExitCode = AvaloniaCadEditor.UI.Cli.ExportSolidCraftCommand.Run(args);
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // No Linux o padrão do Avalonia é GLX com OpenGL Core Profile, onde os shaders do
            // viewport (GLSL ES 1.00, sem #version) não compilam. Pede OpenGL ES, o mesmo ambiente
            // que o ANGLE dá no Windows, com GLX e renderização por software como alternativas.
            .With(new X11PlatformOptions
            {
                RenderingMode = new[] { X11RenderingMode.Egl, X11RenderingMode.Glx, X11RenderingMode.Software },
                GlProfiles = new[]
                {
                    new GlVersion(GlProfileType.OpenGLES, 3, 0),
                    new GlVersion(GlProfileType.OpenGLES, 2, 0),
                },
            })
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
