using System;
using System.IO;
using System.Linq;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;

namespace AvaloniaCadEditor.UI.Cli;

/// <summary>
/// <c>AvaloniaCadEditor.UI.exe check [pasta] [--geometry] [--estilo] [--strict]</c>: verifica uma cena sem abrir a janela.
/// <c>--estilo</c> lista os avisos de editabilidade (CAD0201); <c>--strict</c> faz sólido não rastreável (CAD0200) reprovar.
/// Códigos de saída: 0 = cena válida, 1 = erros na cena, 2 = uso incorreto ou pasta inválida.
/// </summary>
public static class CheckCommand
{
    public const string Name = "check";

    public static bool IsCheckInvocation(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Name, StringComparison.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        CliConsole.AttachToParentConsole();

        var options = args.Skip(1).ToList();
        bool geometry = options.RemoveAll(a => a is "--geometry" or "-g") > 0;
        bool style = options.RemoveAll(a => a is "--estilo" or "--style") > 0;
        bool strict = options.RemoveAll(a => a is "--strict") > 0;
        if (options.Any(a => a.StartsWith('-')) || options.Count > 1)
        {
            Console.Error.WriteLine("Uso: AvaloniaCadEditor.UI.exe check [pasta-da-cena] [--geometry] [--estilo] [--strict]");
            return 2;
        }

        string folder = options.Count == 1 ? options[0] : Directory.GetCurrentDirectory();

        var project = CliConsole.LoadProject(folder);
        if (project == null) return 2;

        var service = new SceneCheckService(
            new RoslynSceneEvaluator(),
            geometry ? new OpenCascadeGeometryKernel() : null);

        var report = service.CheckAsync(project, geometry, new EditabilityCheckOptions(style, strict)).GetAwaiter().GetResult();
        CliConsole.Write(report.Format());
        return report.Success ? 0 : 1;
    }
}
