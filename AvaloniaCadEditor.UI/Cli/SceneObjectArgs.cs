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

/// <summary>Opções comuns de <c>list</c> e <c>export</c>, lidas dos argumentos.</summary>
internal sealed class SceneObjectArgs
{
    public string Folder { get; private set; } = Directory.GetCurrentDirectory();
    public List<string> Names { get; } = new();
    public string? Output { get; private set; }
    public bool All { get; private set; }
    public bool World { get; private set; }
    public bool Fine { get; private set; }
    public bool Json { get; private set; }
    public bool Measure { get; private set; }

    /// <summary>Null se os argumentos não fazem sentido (a mensagem vai para o stderr).</summary>
    public static SceneObjectArgs? Parse(IEnumerable<string> args, bool allowExportOptions)
    {
        var result = new SceneObjectArgs();
        var queue = new Queue<string>(args);
        string? folder = null;
        while (queue.Count > 0)
        {
            string a = queue.Dequeue();
            switch (a)
            {
                case "--json": result.Json = true; break;
                case "--mundo" or "--world": result.World = true; break;
                case "--fino" or "--fine": result.Fine = true; break;
                case "--medir" or "--geometry" or "-g" when !allowExportOptions: result.Measure = true; break;
                case "--todos" or "--all" when allowExportOptions: result.All = true; break;
                case "--nome" or "--name" or "-n" when allowExportOptions:
                    if (queue.Count == 0) return Fail($"{a} precisa de um nome.");
                    result.Names.Add(queue.Dequeue());
                    break;
                case "-o" or "--saida" or "--output" when allowExportOptions:
                    if (queue.Count == 0) return Fail($"{a} precisa de uma pasta.");
                    result.Output = queue.Dequeue();
                    break;
                default:
                    if (a.StartsWith('-')) return Fail($"Opção desconhecida: {a}");
                    if (folder != null) return Fail($"Mais de uma pasta de cena: '{folder}' e '{a}'.");
                    folder = a;
                    break;
            }
        }

        if (folder != null) result.Folder = folder;
        if (allowExportOptions && result.Names.Count == 0 && !result.All)
            return Fail("Diga o que exportar: --nome <objeto> (pode repetir) ou --todos. Veja os nomes com 'list'.");
        if (result.All && result.Names.Count > 0)
            return Fail("Use --nome ou --todos, não os dois.");
        return result;
    }

    private static SceneObjectArgs? Fail(string message)
    {
        Console.Error.WriteLine(message);
        return null;
    }

    public SceneObjectFrame Frame => World ? SceneObjectFrame.World : SceneObjectFrame.Local;

    /// <summary>Os settings de tesselação do usuário (os da tela) ou, com <c>--fino</c>, a resolução de impressão.</summary>
    public TessellationSettings Settings()
    {
        var current = new JsonTessellationSettingsProvider().GetSettings();
        return Fine ? SceneObjectExportService.Fine(current) : current;
    }

    public static SceneObjectExportService CreateService() =>
        new(new RoslynSceneEvaluator(), new OpenCascadeGeometryKernel(), new StlService());
}
