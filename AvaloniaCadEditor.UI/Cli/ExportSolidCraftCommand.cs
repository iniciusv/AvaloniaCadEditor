using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AvaloniaCadEditor.Application.Export;
using AvaloniaCadEditor.Infrastructure.Export.SolidCraft;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;
using AvaloniaCadEditor.Infrastructure.Settings;

namespace AvaloniaCadEditor.UI.Cli;

/// <summary>
/// <c>AvaloniaCadEditor.UI export-solidcraft [pasta] [-o pasta-saida] [--so-arquivos] [--sobrescrever] [--json]</c>:
/// grava a cena como montagem para o SolidCraft (um STEP por peça, o script <c>montagem.json</c> e, com o
/// <c>solidcraft-cli</c> instalado, o projeto <c>.sc</c>), sem abrir a janela. Saída padrão:
/// <c>./&lt;Cena&gt;-solidcraft</c>. Códigos de saída: 0 = tudo gravado, 1 = erro na cena, peça sem sólido ou
/// falha do SolidCraft, 2 = uso incorreto ou pasta inválida.
/// </summary>
public static class ExportSolidCraftCommand
{
    public const string Name = "export-solidcraft";

    private const string Usage =
        "Uso: AvaloniaCadEditor.UI export-solidcraft [pasta-da-cena] [-o <pasta-saida>] [--so-arquivos] [--sobrescrever] [--json]";

    public static bool IsInvocation(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Name, StringComparison.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        CliConsole.AttachToParentConsole();

        string? folder = null, output = null;
        bool filesOnly = false, overwrite = false, json = false;
        var queue = new Queue<string>(args.Skip(1));
        while (queue.Count > 0)
        {
            string a = queue.Dequeue();
            switch (a)
            {
                case "--json": json = true; break;
                case "--so-arquivos" or "--files-only": filesOnly = true; break;
                case "--sobrescrever" or "--overwrite": overwrite = true; break;
                case "-o" or "--saida" or "--output":
                    if (queue.Count == 0) return Fail($"{a} precisa de uma pasta.");
                    output = queue.Dequeue();
                    break;
                default:
                    if (a.StartsWith('-')) return Fail($"Opção desconhecida: {a}");
                    if (folder != null) return Fail($"Mais de uma pasta de cena: '{folder}' e '{a}'.");
                    folder = a;
                    break;
            }
        }

        var project = CliConsole.LoadProject(folder ?? Directory.GetCurrentDirectory());
        if (project == null) return 2;

        output = Path.GetFullPath(output ?? Path.Combine(Directory.GetCurrentDirectory(), project.Name + "-solidcraft"));
        var service = new SolidCraftExportService(new RoslynSceneEvaluator(), new OpenCascadeGeometryKernel(), new SolidCraftCli());
        var settings = new JsonTessellationSettingsProvider().GetSettings();
        var report = service.ExportAsync(project, output, settings, buildDesign: !filesOnly, overwriteDesign: overwrite)
            .GetAwaiter().GetResult();

        if (json)
            CliConsole.WriteJson(new
            {
                report.SceneName,
                report.Folder,
                report.Success,
                Components = report.Plan.Components.Select(c => new { c.Name, c.StepFile, c.Color }),
                Occurrences = report.Plan.Occurrences.Select(o => new { o.OccurrenceName, o.SceneName, o.Component, o.Matrix }),
                report.Failed,
                report.Errors,
                report.DesignPath,
                report.DesignNote,
            });
        else
            CliConsole.Write(report.Format());
        return report.Success ? 0 : 1;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        Console.Error.WriteLine(Usage);
        return 2;
    }
}
