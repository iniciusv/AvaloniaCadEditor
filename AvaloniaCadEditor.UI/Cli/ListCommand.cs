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
/// <c>AvaloniaCadEditor.UI list [pasta] [--medir [--mundo] [--fino]] [--json]</c>: os objetos da cena que o
/// <c>export</c> aceita, com tipo e origem; <c>--medir</c> constrói cada um e dá o tamanho.
/// Códigos de saída: 0 = ok, 1 = erro na cena, 2 = uso incorreto ou pasta inválida.
/// </summary>
public static class ListCommand
{
    public const string Name = "list";

    private const string Usage = "Uso: AvaloniaCadEditor.UI list [pasta-da-cena] [--medir [--mundo] [--fino]] [--json]";

    public static bool IsInvocation(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Name, StringComparison.OrdinalIgnoreCase);

    public static int Run(string[] args)
    {
        CliConsole.AttachToParentConsole();

        var options = SceneObjectArgs.Parse(args.Skip(1), allowExportOptions: false);
        if (options == null)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var project = CliConsole.LoadProject(options.Folder);
        if (project == null) return 2;

        var report = SceneObjectArgs.CreateService()
            .ListAsync(project, options.Measure, options.Settings(), options.Frame)
            .GetAwaiter().GetResult();

        if (options.Json)
            CliConsole.WriteJson(new
            {
                report.SceneName,
                report.Success,
                Objects = report.Objects.Select(e => new
                {
                    e.Object.Name,
                    e.Object.Kind,
                    e.Object.PartType,
                    e.Object.FeatureType,
                    e.Object.Visible,
                    e.Object.File,
                    e.Object.Line,
                    Size = e.Bounds == null ? null : new[] { e.Bounds.SizeX, e.Bounds.SizeY, e.Bounds.SizeZ },
                    e.Triangles,
                }),
                report.Errors,
            });
        else
            CliConsole.Write(report.Format());
        return report.Success ? 0 : 1;
    }
}
