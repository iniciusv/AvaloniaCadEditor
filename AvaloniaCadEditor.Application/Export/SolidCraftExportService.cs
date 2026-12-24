using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Domain.Settings;

namespace AvaloniaCadEditor.Application.Export;

/// <summary>Resultado de <see cref="SolidCraftExportService"/>.</summary>
/// <param name="Folder">Pasta da saída (absoluta).</param>
/// <param name="Plan">O que foi montado: só os componentes cujo STEP saiu.</param>
/// <param name="Failed">Objeto da cena → por que ficou de fora (sem sólido, construção falhou).</param>
/// <param name="DesignPath">O <c>.sc</c> gravado pelo SolidCraft, ou null se não foi pedido ou não saiu.</param>
/// <param name="DesignNote">Por que o <c>.sc</c> não saiu, ou o comando para gerá-lo à mão.</param>
public sealed record SolidCraftExportReport(
    string SceneName,
    string Folder,
    SolidCraftAssemblyPlan Plan,
    IReadOnlyDictionary<string, string> Failed,
    IReadOnlyList<ScriptDiagnostic> Errors,
    string? DesignPath,
    string? DesignNote,
    bool DesignFailed)
{
    public const string ScriptFile = "montagem.json";
    public const string OccurrencesFile = "ocorrencias.tsv";

    public bool Success => Errors.Count == 0 && Failed.Count == 0 && !DesignFailed && Plan.Components.Count > 0;

    /// <summary>Uma linha para a barra de status da janela.</summary>
    public string StatusLine()
    {
        if (Errors.Count > 0) return $"✗ Exportar para o SolidCraft: {Errors.Count} erro(s) na cena.";
        if (Plan.Components.Count == 0) return "✗ Exportar para o SolidCraft: nada para exportar (nenhum objeto visível tem sólido).";

        var line = $"{(Success ? "✓" : "✗")} SolidCraft: {Plan.Occurrences.Count} peça(s) em {Plan.Components.Count} componente(s) em {Folder}.";
        if (DesignPath != null) line += $" Projeto: {Path.GetFileName(DesignPath)}.";
        if (DesignNote != null) line += " " + DesignNote;
        if (Failed.Count > 0) line += $" Sem sólido, ficaram de fora: {string.Join(", ", Failed.Keys)}.";
        return line;
    }

    public string Format()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"AvaloniaCad export-solidcraft: {SceneName} -> {Folder}");
        foreach (var e in Errors) sb.AppendLine(e.ToString());
        if (Errors.Count > 0)
        {
            sb.AppendLine($"FALHOU: {Errors.Count} erro(s) na cena, nada gravado.");
            return sb.ToString();
        }

        foreach (var component in Plan.Components)
        {
            var placed = Plan.Occurrences.Where(o => o.Component == component.Name).ToList();
            sb.Append(component.Name).Append(" -> ").Append(component.StepFile)
              .Append("  ").Append(placed.Count).Append(" ocorrência(s): ")
              .AppendLine(string.Join(", ", placed.Select(o => $"{o.OccurrenceName} = {o.SceneName}")));
        }
        foreach (var (name, reason) in Failed) sb.AppendLine($"erro: {name}: {reason}");

        sb.AppendLine($"Script: {Path.Combine(Folder, ScriptFile)}  (ocorrência → objeto: {OccurrencesFile})");
        if (DesignPath != null) sb.AppendLine($"Projeto SolidCraft: {DesignPath}");
        if (DesignNote != null) sb.AppendLine((DesignFailed ? "erro: " : "") + DesignNote);

        int failures = Failed.Count + (DesignFailed ? 1 : 0);
        sb.AppendLine(Success
            ? $"OK: {Plan.Occurrences.Count} peça(s) em {Plan.Components.Count} componente(s)."
            : $"FALHOU: {failures} erro(s); {Plan.Occurrences.Count} peça(s) em {Plan.Components.Count} componente(s) gravadas.");
        return sb.ToString();
    }
}

/// <summary>
/// Exporta a cena como montagem para o SolidCraft: um STEP exato (B-rep) por componente em <c>pecas/</c>, o
/// script <c>montagem.json</c> que insere cada componente e coloca as ocorrências, a tabela
/// <c>ocorrencias.tsv</c> e, com o <c>solidcraft-cli</c> instalado, o projeto <c>.sc</c> já montado.
/// <para>
/// Peça sai no referencial dela e a montagem carrega a matriz de cada instância: peças iguais são uma
/// definição só no SolidCraft, como na cena. Um kernel por serviço, como no <see cref="SceneObjectExportService"/>.
/// </para>
/// </summary>
public sealed class SolidCraftExportService
{
    private readonly ISceneEvaluator? _evaluator;
    private readonly IGeometryKernel _kernel;
    private readonly ISolidCraftCli? _cli;

    public SolidCraftExportService(ISceneEvaluator evaluator, IGeometryKernel kernel, ISolidCraftCli? cli)
        : this(kernel, cli)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    /// <summary>Sem avaliador: só <see cref="ExportFeaturesAsync"/>, para quem já executou a cena.</summary>
    public SolidCraftExportService(IGeometryKernel kernel, ISolidCraftCli? cli)
    {
        _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));
        _cli = cli;
    }

    /// <param name="buildDesign">Também gera o <c>.sc</c> pelo <c>solidcraft-cli</c>.</param>
    /// <param name="overwriteDesign">Substitui um <c>.sc</c> que já existe. Sem isto, ele é mantido: pode ter
    /// juntas e edições feitas no SolidCraft, e os STEPs novos chegam a ele por Atualizar vínculos.</param>
    public async Task<SolidCraftExportReport> ExportAsync(
        SceneProject project, string outputFolder, TessellationSettings settings,
        bool buildDesign = true, bool overwriteDesign = false, CancellationToken cancellationToken = default)
    {
        if (_evaluator == null)
            throw new InvalidOperationException("Serviço criado sem avaliador: use ExportFeaturesAsync.");

        var (objects, errors) = await SceneObjectCatalog.EvaluateAsync(_evaluator, project, cancellationToken).ConfigureAwait(false);
        if (errors.Count > 0)
            return new SolidCraftExportReport(project.Name, Path.GetFullPath(outputFolder),
                new SolidCraftAssemblyPlan([], []), new Dictionary<string, string>(), errors, null, null, false);

        return await ExportObjectsAsync(project.Name, objects, outputFolder, settings, buildDesign, overwriteDesign, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>O mesmo, sobre as features de uma execução que já aconteceu (a cena aberta na janela).</summary>
    public Task<SolidCraftExportReport> ExportFeaturesAsync(
        string sceneName, IEnumerable<Domain.Features.IFeature> features, string outputFolder, TessellationSettings settings,
        bool buildDesign = true, bool overwriteDesign = false, CancellationToken cancellationToken = default) =>
        ExportObjectsAsync(sceneName, SceneObjectCatalog.List(features), outputFolder, settings, buildDesign, overwriteDesign, cancellationToken);

    private async Task<SolidCraftExportReport> ExportObjectsAsync(
        string sceneName, IReadOnlyList<SceneObject> objects, string outputFolder, TessellationSettings settings,
        bool buildDesign, bool overwriteDesign, CancellationToken cancellationToken)
    {
        string folder = Path.GetFullPath(outputFolder);
        Directory.CreateDirectory(Path.Combine(folder, SolidCraftAssemblyPlanner.PartsFolder));

        var plan = SolidCraftAssemblyPlanner.Plan(objects);
        var failed = new Dictionary<string, string>(StringComparer.Ordinal);
        var dropped = new HashSet<string>(StringComparer.Ordinal);
        foreach (var component in plan.Components)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? reason = WriteStep(component, Path.Combine(folder, component.StepFile), settings);
            if (reason == null) continue;

            dropped.Add(component.Name);
            foreach (var o in plan.Occurrences.Where(o => o.Component == component.Name))
                failed[o.SceneName] = reason;
        }

        // Plano de trabalho e esboço não têm sólido por natureza: só é erro quando a construção falhou.
        foreach (var name in failed.Where(f => f.Value == NoSolid).Select(f => f.Key).ToList())
            failed.Remove(name);

        plan = plan.Without(dropped);
        await File.WriteAllTextAsync(Path.Combine(folder, SolidCraftExportReport.ScriptFile), SolidCraftScript.Write(plan), cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(folder, SolidCraftExportReport.OccurrencesFile), SolidCraftScript.WriteOccurrenceTable(plan), cancellationToken).ConfigureAwait(false);

        string? designPath = null, note = null;
        bool designFailed = false;
        if (buildDesign && plan.Components.Count > 0)
            (designPath, note, designFailed) = await BuildDesignAsync(sceneName, folder, overwriteDesign, cancellationToken).ConfigureAwait(false);

        return new SolidCraftExportReport(sceneName, folder, plan, failed, [], designPath, note, designFailed);
    }

    private const string NoSolid = "sem sólido";

    /// <summary>Null se gravou; senão, o motivo.</summary>
    private string? WriteStep(SolidCraftComponent component, string path, TessellationSettings settings)
    {
        var problemsBefore = _kernel.BuildProblems.Keys.ToHashSet();
        try
        {
            if (_kernel.ExportStep(component.Geometry, path, settings)) return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"o kernel falhou ao gravar o STEP ({ex.GetType().Name}: {ex.Message})";
        }

        var problems = _kernel.BuildProblems.Where(p => !problemsBefore.Contains(p.Key)).Select(p => p.Value).ToList();
        return problems.Count > 0 ? string.Join(" ", problems) : NoSolid;
    }

    private async Task<(string? Path, string? Note, bool Failed)> BuildDesignAsync(
        string sceneName, string folder, bool overwrite, CancellationToken cancellationToken)
    {
        string script = Path.Combine(folder, SolidCraftExportReport.ScriptFile);
        string design = Path.Combine(folder, DesignFileName(sceneName));
        string manual = $"solidcraft-cli run \"{script}\" --script-relative --save \"{design}\"";

        if (File.Exists(design) && !overwrite)
            return (null, $"{design} já existe e foi mantido (pode ter juntas feitas no SolidCraft). Para trazer a geometria nova, use Atualizar vínculos nele; para refazer a montagem, exporte com --sobrescrever.", false);

        if (_cli?.Locate() == null)
            return (null, $"solidcraft-cli não encontrado; para montar o projeto: {manual}", false);

        var result = await _cli.RunScriptAsync(script, design, cancellationToken).ConfigureAwait(false);
        if (result.Success && File.Exists(design)) return (design, null, false);

        string output = (result.StandardError + "\n" + result.StandardOutput).Trim();
        return (null, $"o SolidCraft não montou o projeto (saída {result.ExitCode}): {Truncate(output)}", true);
    }

    private static string DesignFileName(string sceneName)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        string stem = new string(sceneName.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return (stem.Length == 0 ? "montagem" : stem) + ".sc";
    }

    private static string Truncate(string text) => text.Length <= 2000 ? text : text[..2000] + "…";
}
