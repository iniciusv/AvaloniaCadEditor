using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.Scripting;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Scenes;

namespace AvaloniaCadEditor.Application.Export;

/// <summary>Um objeto exportável da cena: uma feature de topo que não é ferramenta.</summary>
/// <param name="Name">Nome no código (<see cref="IFeature.Name"/>), o que se passa ao <c>export</c>.</param>
/// <param name="Kind"><c>peca</c> (instância de <see cref="Part"/>) ou <c>solido</c> (sólido solto).</param>
/// <param name="PartType">Tipo da peça (<c>AdaptadorEndstop</c>); null em sólido solto.</param>
/// <param name="FeatureType">Tipo da feature (<c>BooleanFeature</c>, <c>BoxFeature</c>…).</param>
/// <param name="Visible">Falso se o código o escondeu: o <c>--todos</c> o deixa de fora.</param>
/// <param name="File">Arquivo da cena que o criou, quando se sabe.</param>
/// <param name="Line">Linha nesse arquivo (0 = não se sabe).</param>
public sealed record SceneObject(
    string Name,
    string Kind,
    string? PartType,
    string FeatureType,
    bool Visible,
    string? File,
    int Line)
{
    public const string PartKind = "peca";
    public const string SolidKind = "solido";

    /// <summary>A feature da execução que o gerou (não vai para a saída).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IFeature Feature { get; init; } = null!;
}

/// <summary>Um nome pedido que não resolveu para exatamente um objeto.</summary>
public sealed record SceneObjectNameProblem(string Requested, string Message, IReadOnlyList<string> Suggestions);

/// <summary>
/// O que da cena se pode exportar e como achar pelo nome. Puro: só lê as features de uma execução.
/// </summary>
public static class SceneObjectCatalog
{
    /// <summary>Cada feature de topo que não é ferramenta, na ordem do código.</summary>
    public static IReadOnlyList<SceneObject> List(IEnumerable<IFeature> features) =>
        features
            .Where(f => !f.IsTransientTool)
            .Select(Describe)
            .ToList();

    private static SceneObject Describe(IFeature feature)
    {
        var origin = FeatureOrigin.Of(feature);
        bool isPart = feature is PartInstance;
        return new SceneObject(
            feature.Name,
            isPart ? SceneObject.PartKind : SceneObject.SolidKind,
            (feature as PartInstance)?.PartTypeName,
            feature.GetType().Name,
            feature.IsVisible,
            origin?.FilePath,
            origin?.Line ?? 0)
        {
            Feature = feature
        };
    }

    /// <summary>
    /// Acha cada nome pedido: primeiro o nome exato, depois sem diferença de maiúsculas. Nenhum ou mais
    /// de um objeto é problema, com sugestões (nomes que contêm o termo). Nomes repetidos no pedido
    /// resolvem uma vez só.
    /// </summary>
    public static (IReadOnlyList<SceneObject> Found, IReadOnlyList<SceneObjectNameProblem> Problems) Resolve(
        IReadOnlyList<SceneObject> objects, IEnumerable<string> names)
    {
        var found = new List<SceneObject>();
        var problems = new List<SceneObjectNameProblem>();

        foreach (string requested in names.Distinct(StringComparer.Ordinal))
        {
            var matches = objects.Where(o => string.Equals(o.Name, requested, StringComparison.Ordinal)).ToList();
            if (matches.Count == 0)
            {
                matches = objects.Where(o => string.Equals(o.Name, requested, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (matches.Count == 1)
            {
                if (!found.Contains(matches[0])) found.Add(matches[0]);
                continue;
            }

            if (matches.Count > 1)
            {
                problems.Add(new SceneObjectNameProblem(requested,
                    $"'{requested}' é ambíguo: {matches.Count} objetos com esse nome.",
                    matches.Select(m => m.Name).ToList()));
                continue;
            }

            var suggestions = objects
                .Where(o => o.Name.Contains(requested, StringComparison.OrdinalIgnoreCase)
                         || (o.PartType?.Contains(requested, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(o => o.Name)
                .Take(10)
                .ToList();
            problems.Add(new SceneObjectNameProblem(requested,
                $"Nenhum objeto chamado '{requested}'.", suggestions));
        }

        return (found, problems);
    }

    /// <summary>
    /// Avalia o código da cena e lista os objetos; com erro de compilação ou de execução, nenhum objeto e os
    /// erros (ao menos um). É o começo de todo export sem a janela.
    /// </summary>
    internal static async Task<(IReadOnlyList<SceneObject> Objects, IReadOnlyList<ScriptDiagnostic> Errors)> EvaluateAsync(
        ISceneEvaluator evaluator, SceneProject project, CancellationToken cancellationToken)
    {
        var documents = project.ReadDocuments();
        var result = await evaluator.EvaluateAsync(documents, cancellationToken).ConfigureAwait(false);
        if (result.Success)
            return (List(result.Features), Array.Empty<ScriptDiagnostic>());

        var errors = result.Diagnostics.Where(d => d.Severity == ScriptDiagnosticSeverity.Error).ToList();
        if (errors.Count == 0)
        {
            errors.Add(new ScriptDiagnostic(string.Empty, 0, 0, ScriptDiagnosticSeverity.Error, "CAD0000",
                result.ErrorMessage ?? "Falha desconhecida ao avaliar a cena."));
        }
        return (Array.Empty<SceneObject>(), errors);
    }
}
