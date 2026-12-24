using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AvaloniaCadEditor.Domain.Features;

namespace AvaloniaCadEditor.Application.Export;

/// <summary>
/// Um componente da montagem no SolidCraft: um STEP, inserido uma vez, que as ocorrências reaproveitam.
/// </summary>
/// <param name="Name">Nome do componente no SolidCraft (o tipo da peça), único na montagem e sem <c>:</c>.</param>
/// <param name="StepFile">Caminho do STEP relativo à pasta do script (<c>pecas/Tipo.step</c>).</param>
/// <param name="Geometry">O que se grava no STEP: a definição da peça (referencial dela) ou, para instância
/// espelhada e sólido solto, a própria feature, já no mundo.</param>
/// <param name="Color"><c>#RRGGBB</c> da viewport, ou null quando a feature não tem cor.</param>
public sealed record SolidCraftComponent(string Name, string StepFile, IFeature Geometry, string? Color);

/// <summary>Uma colocação de um componente.</summary>
/// <param name="SceneName">Nome do objeto no código (<c>bloco_fixacao_losango_cima</c>).</param>
/// <param name="Index">1 para a primeira colocação do componente, 2 para a segunda…: o SolidCraft chama a
/// ocorrência de <c>Componente:Index</c>.</param>
/// <param name="Matrix">4x4 linha a linha, do referencial do componente para o mundo.</param>
public sealed record SolidCraftOccurrence(string SceneName, string Component, int Index, double[] Matrix)
{
    /// <summary>O nome que o SolidCraft dá à ocorrência, e pelo qual o script a move.</summary>
    public string OccurrenceName => $"{Component}:{Index}";
}

/// <summary>A montagem a gravar: componentes na ordem de inserção e as colocações de cada um.</summary>
public sealed record SolidCraftAssemblyPlan(
    IReadOnlyList<SolidCraftComponent> Components,
    IReadOnlyList<SolidCraftOccurrence> Occurrences)
{
    public SolidCraftAssemblyPlan Without(IReadOnlyCollection<string> components) => new(
        Components.Where(c => !components.Contains(c.Name)).ToList(),
        Occurrences.Where(o => !components.Contains(o.Component)).ToList());
}

/// <summary>
/// Decide a montagem a partir dos objetos da cena, com a mesma regra do COLLADA
/// (<see cref="SceneExportCollector"/>): peças com a mesma definição e a mesma cor são um componente só, com
/// uma ocorrência por instância; instância espelhada e sólido solto viram componente próprio, já no mundo
/// (o SolidCraft recusa matriz com espelho). Puro: não constrói nem grava nada.
/// </summary>
public static class SolidCraftAssemblyPlanner
{
    public const string PartsFolder = "pecas";

    public static SolidCraftAssemblyPlan Plan(IEnumerable<SceneObject> objects)
    {
        var components = new List<SolidCraftComponent>();
        var occurrences = new List<SolidCraftOccurrence>();
        var byKey = new Dictionary<(Guid Definition, string? Color), SolidCraftComponent>();
        var count = new Dictionary<string, int>(StringComparer.Ordinal);
        var names = new SceneExportCollector.UniqueNames();
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        SolidCraftComponent NewComponent(string? name, string fallback, IFeature geometry, string? color)
        {
            var component = new SolidCraftComponent(
                names.Take(CleanName(name), fallback), string.Empty, geometry, color);
            component = component with { StepFile = PartsFolder + "/" + UniqueFile(component.Name, files) };
            components.Add(component);
            return component;
        }

        void Place(SolidCraftComponent component, string sceneName, double[] matrix)
        {
            int index = count.TryGetValue(component.Name, out var n) ? n + 1 : 1;
            count[component.Name] = index;
            occurrences.Add(new SolidCraftOccurrence(sceneName, component.Name, index, matrix));
        }

        foreach (var obj in objects.Where(o => o.Visible))
        {
            string? color = SceneExportCollector.ParseColor(obj.Feature.Color)?.Hex;
            if (obj.Feature is PartInstance instance && !instance.Placement.IsMirrored)
            {
                var key = (instance.Definition.Id, color);
                if (!byKey.TryGetValue(key, out var component))
                {
                    component = NewComponent(instance.PartTypeName, "peca", instance.Definition, color);
                    byKey[key] = component;
                }
                Place(component, obj.Name, SceneExportCollector.MatrixOf(instance.Placement));
            }
            else
            {
                var component = NewComponent(obj.Name, obj.Kind == SceneObject.PartKind ? "peca" : "solido", obj.Feature, color);
                Place(component, obj.Name, Identity);
            }
        }

        return new SolidCraftAssemblyPlan(components, occurrences);
    }

    private static readonly double[] Identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];

    /// <summary><c>:</c> separa componente e número no nome da ocorrência: não pode estar no nome.</summary>
    private static string? CleanName(string? name) => name?.Replace(':', '_').Trim();

    private static string UniqueFile(string name, HashSet<string> used)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', ' ']).ToHashSet();
        string stem = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        if (stem.Length == 0) stem = "peca";
        string candidate = stem + ".step";
        for (int n = 2; !used.Add(candidate); n++) candidate = $"{stem}_{n}.step";
        return candidate;
    }
}

/// <summary>
/// O script de comandos do SolidCraft (<c>{"commands":[...]}</c>, o formato de <c>solidcraft-cli run</c> e do
/// <c>batch</c> do MCP) que monta o plano: cada componente entra por <c>file.insert_step</c> já na primeira
/// colocação, cada colocação seguinte é <c>occurrence.copy</c> + <c>occurrence.move</c> com a matriz absoluta.
/// Os caminhos são relativos à pasta do script: rode com <c>--script-relative</c>.
/// </summary>
public static class SolidCraftScript
{
    public static string Write(SolidCraftAssemblyPlan plan)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteStartArray("commands");
            foreach (var component in plan.Components)
            {
                var placements = plan.Occurrences.Where(o => o.Component == component.Name).OrderBy(o => o.Index).ToList();
                if (placements.Count == 0) continue;

                Command(json, "file.insert_step", p =>
                {
                    p.WriteString("path", component.StepFile);
                    p.WriteString("name", component.Name);
                    // Peça com mais de um sólido (um composto) viraria um produto por sólido, em subcomponentes
                    // com o mesmo nome: o nome deixaria de achar o componente e as ocorrências. Achatada, a peça
                    // é um componente só, com um corpo por sólido.
                    p.WriteBoolean("flatten", true);
                    Matrix(p, "matrix", placements[0].Matrix);
                });

                if (component.Color != null)
                    Command(json, "component.set_color", p =>
                    {
                        p.WriteString("component", component.Name);
                        p.WriteString("color", component.Color);
                    });

                foreach (var occurrence in placements.Skip(1))
                {
                    Command(json, "occurrence.copy", p => p.WriteString("component", component.Name));
                    Command(json, "occurrence.move", p =>
                    {
                        p.WriteString("occurrence", occurrence.OccurrenceName);
                        p.WriteString("space", "world");
                        Matrix(p, "to_matrix", occurrence.Matrix);
                    });
                }
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>
    /// Tabela ocorrência → objeto da cena: o SolidCraft não deixa dar nome à ocorrência (ela é
    /// <c>Componente:N</c>), e é aqui que se acha qual é o <c>bloco_fixacao_losango_cima</c>.
    /// </summary>
    public static string WriteOccurrenceTable(SolidCraftAssemblyPlan plan)
    {
        var sb = new StringBuilder("ocorrencia\tobjeto_na_cena\tcomponente\tarquivo\n");
        var files = plan.Components.ToDictionary(c => c.Name, c => c.StepFile, StringComparer.Ordinal);
        foreach (var o in plan.Occurrences)
            sb.Append(o.OccurrenceName).Append('\t').Append(o.SceneName).Append('\t')
              .Append(o.Component).Append('\t').Append(files[o.Component]).Append('\n');
        return sb.ToString();
    }

    private static void Command(Utf8JsonWriter json, string id, Action<Utf8JsonWriter> parameters)
    {
        json.WriteStartObject();
        json.WriteString("command", id);
        json.WriteStartObject("params");
        parameters(json);
        json.WriteEndObject();
        json.WriteEndObject();
    }

    /// <summary>As 3 primeiras linhas da 4x4 (rotação e translação), como o SolidCraft pede.</summary>
    private static void Matrix(Utf8JsonWriter json, string name, double[] matrix)
    {
        json.WriteStartArray(name);
        for (int i = 0; i < 12; i++) json.WriteNumberValue(Clean(matrix[i]));
        json.WriteEndArray();
    }

    /// <summary>
    /// Tira o ruído de seno e cosseno (6.1e-17 vira 0) e nada mais: arredondar a rotação a deixaria fora da
    /// tolerância de rigidez do SolidCraft (|RᵀR − I| até 1e-9).
    /// </summary>
    private static double Clean(double v) => Math.Abs(v) < 1e-12 ? 0 : v;
}
