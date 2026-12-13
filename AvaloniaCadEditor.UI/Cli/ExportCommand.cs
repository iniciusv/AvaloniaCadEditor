using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AvaloniaCadEditor.Application.Export;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Infrastructure.IO;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;
using AvaloniaCadEditor.Infrastructure.Settings;

namespace AvaloniaCadEditor.UI.Cli;

/// <summary>
/// <c>AvaloniaCadEditor.UI export [pasta] (--nome X ... | --todos) [-o pasta-saida] [--mundo] [--fino] [--json]</c>:
/// grava um STL por objeto da cena, sem abrir a janela. Peça sai no referencial dela (<c>--mundo</c>: como está na montagem).
/// Códigos de saída: 0 = tudo gravado, 1 = erro na cena, nome não achado ou objeto vazio, 2 = uso incorreto ou pasta inválida.
/// </summary>
public static class ExportCommand
{
    public const string Name = "export";

    private const string Usage =
        "Uso: AvaloniaCadEditor.UI export [pasta-da-cena] (--nome <objeto> ... | --todos) [-o <pasta-saida>] [--mundo] [--fino] [--json]";

    public static bool IsInvocation(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Name, StringComparison.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        CliConsole.AttachToParentConsole();

        var options = SceneObjectArgs.Parse(args.Skip(1), allowExportOptions: true);
        if (options == null)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var project = CliConsole.LoadProject(options.Folder);
        if (project == null) return 2;

        string output = Path.GetFullPath(options.Output ?? Directory.GetCurrentDirectory());
        var report = SceneObjectArgs.CreateService()
            .ExportAsync(project, options.All ? null : options.Names, output, options.Frame, options.Settings())
            .GetAwaiter().GetResult();

        if (options.Json)
            CliConsole.WriteJson(new { report.SceneName, report.Frame, report.Success, report.Items, report.NameProblems, report.Errors });
        else
            CliConsole.Write(report.Format());
        return report.Success ? 0 : 1;
    }
}
