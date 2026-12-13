using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.Mesh;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Domain.ValueObjects;

namespace AvaloniaCadEditor.Application.Export;

/// <summary>Em que coordenadas o objeto sai.</summary>
public enum SceneObjectFrame
{
    /// <summary>Peça no referencial dela (como foi desenhada); sólido solto no mundo.</summary>
    Local,

    /// <summary>Tudo como está na montagem.</summary>
    World
}

/// <summary>Caixa do objeto exportado, em mm, no referencial em que saiu.</summary>
public sealed record SceneObjectBounds(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ)
{
    public double SizeX => MaxX - MinX;
    public double SizeY => MaxY - MinY;
    public double SizeZ => MaxZ - MinZ;

    public string FormatSize() =>
        string.Create(CultureInfo.InvariantCulture, $"{SizeX:0.###} x {SizeY:0.###} x {SizeZ:0.###} mm");

    public static SceneObjectBounds? Of(TriangleMesh mesh)
    {
        if (mesh.VertexCount == 0) return null;
        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        var p = mesh.Positions;
        for (int i = 0; i < p.Length; i += 3)
        {
            minX = Math.Min(minX, p[i]); maxX = Math.Max(maxX, p[i]);
            minY = Math.Min(minY, p[i + 1]); maxY = Math.Max(maxY, p[i + 1]);
            minZ = Math.Min(minZ, p[i + 2]); maxZ = Math.Max(maxZ, p[i + 2]);
        }
        return new SceneObjectBounds(Round(minX), Round(minY), Round(minZ), Round(maxX), Round(maxY), Round(maxZ));
    }

    private static double Round(double v) => Math.Round(v, 4);
}

/// <summary>Um objeto da listagem, com a geometria medida quando pedida.</summary>
public sealed record SceneObjectEntry(SceneObject Object, SceneObjectBounds? Bounds = null, int? Triangles = null);

/// <summary>Resultado de <see cref="SceneObjectExportService.ListAsync"/>.</summary>
public sealed record SceneObjectListReport(
    string SceneName,
    bool Success,
    IReadOnlyList<SceneObjectEntry> Objects,
    IReadOnlyList<ScriptDiagnostic> Errors)
{
    public string Format()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"AvaloniaCad list: {SceneName}");
        foreach (var e in Errors) sb.AppendLine(e.ToString());
        if (!Success)
        {
            sb.AppendLine($"FALHOU: {Errors.Count} erro(s).");
            return sb.ToString();
        }

        foreach (var entry in Objects)
        {
            var o = entry.Object;
            sb.Append(o.Name).Append("  ").Append(o.PartType != null ? $"peça {o.PartType}" : $"sólido {o.FeatureType}");
            if (!o.Visible) sb.Append("  (escondido)");
            if (entry.Bounds != null) sb.Append("  ").Append(entry.Bounds.FormatSize());
            if (o.File != null) sb.Append("  ").Append(o.File).Append(':').Append(o.Line);
            sb.AppendLine();
        }
        sb.AppendLine($"{Objects.Count} objeto(s).");
        return sb.ToString();
    }
}

/// <summary>Um objeto gravado (ou que falhou).</summary>
/// <param name="Path">Arquivo gravado; null se a malha saiu vazia.</param>
/// <param name="OpenEdges">Arestas de um triângulo só: buracos na malha.</param>
/// <param name="NonManifoldEdges">Arestas de mais de dois triângulos: volumes que se tocam numa aresta.</param>
/// <param name="Warnings">Avisos do kernel ao construir (chanfro que não cortou…) e da malha.</param>
public sealed record SceneObjectExportItem(
    string Name,
    string? Path,
    int Triangles,
    SceneObjectBounds? Bounds,
    int OpenEdges,
    int NonManifoldEdges,
    IReadOnlyList<string> Warnings,
    string? Error)
{
    public bool Success => Error == null;
}

/// <summary>Resultado de <see cref="SceneObjectExportService.ExportAsync"/>.</summary>
public sealed record SceneObjectExportReport(
    string SceneName,
    SceneObjectFrame Frame,
    IReadOnlyList<SceneObjectExportItem> Items,
    IReadOnlyList<SceneObjectNameProblem> NameProblems,
    IReadOnlyList<ScriptDiagnostic> Errors)
{
    public bool Success => Errors.Count == 0 && NameProblems.Count == 0 && Items.All(i => i.Success);

    public string Format()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"AvaloniaCad export: {SceneName} (referencial {(Frame == SceneObjectFrame.Local ? "local" : "mundo")})");
        foreach (var e in Errors) sb.AppendLine(e.ToString());
        foreach (var p in NameProblems)
        {
            sb.Append("erro: ").Append(p.Message);
            if (p.Suggestions.Count > 0) sb.Append(" Parecidos: ").Append(string.Join(", ", p.Suggestions)).Append('.');
            sb.AppendLine();
        }

        foreach (var item in Items)
        {
            if (!item.Success)
            {
                sb.AppendLine($"erro: {item.Name}: {item.Error}");
                continue;
            }
            sb.Append(item.Name).Append(" -> ").Append(item.Path)
              .Append("  ").Append(item.Triangles).Append(" triângulos");
            if (item.Bounds != null) sb.Append(", ").Append(item.Bounds.FormatSize());
            sb.AppendLine();
            if (item.OpenEdges > 0)
                sb.AppendLine($"  aviso: malha com buraco ({item.OpenEdges} aresta(s) aberta(s)); o fatiador pode precisar consertar.");
            if (item.NonManifoldEdges > 0)
                sb.AppendLine($"  aviso: {item.NonManifoldEdges} aresta(s) compartilhada(s) por mais de duas faces (volumes que se tocam numa aresta); o fatiador pode reclamar.");
            foreach (var w in item.Warnings) sb.AppendLine($"  aviso: {w}");
        }

        int written = Items.Count(i => i.Success);
        int failures = Errors.Count + NameProblems.Count + Items.Count(i => !i.Success);
        sb.AppendLine(Success
            ? $"OK: {written} arquivo(s) gravado(s)."
            : $"FALHOU: {failures} erro(s), {written} arquivo(s) gravado(s).");
        return sb.ToString();
    }
}

/// <summary>
/// Lista e exporta para STL os objetos de uma cena, sem a janela: avalia o código, acha os objetos pelo nome,
/// constrói a malha e grava. É o que está atrás dos comandos <c>list</c> e <c>export</c> da linha de comando e
/// da ferramenta <c>export_stl</c> do harness (que já tem as features avaliadas: <see cref="ExportFeaturesAsync"/>).
/// <para>
/// Use um kernel por instância do serviço e uma resolução só: o cache de malha por definição de peça do kernel
/// não separa resoluções.
/// </para>
/// </summary>
public sealed class SceneObjectExportService
{
    private readonly ISceneEvaluator? _evaluator;
    private readonly IGeometryKernel _kernel;
    private readonly IStlService _stl;

    public SceneObjectExportService(ISceneEvaluator evaluator, IGeometryKernel kernel, IStlService stl)
        : this(kernel, stl)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    /// <summary>Sem avaliador: só <see cref="ExportFeaturesAsync"/>, para quem já executou a cena.</summary>
    public SceneObjectExportService(IGeometryKernel kernel, IStlService stl)
    {
        _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));
        _stl = stl ?? throw new ArgumentNullException(nameof(stl));
    }

    /// <summary>
    /// Resolução para impressão: deflexão linear até 0,01 mm, angular até 0,1 rad e perfis circulares com
    /// pelo menos 128 lados. Nunca piora o que o usuário já calibrou.
    /// </summary>
    public static TessellationSettings Fine(TessellationSettings baseSettings) => new()
    {
        LinearDeflection = Math.Min(baseSettings.LinearDeflection, 0.01),
        AngularDeflection = Math.Min(baseSettings.AngularDeflection, 0.1),
        ProfileSegments = Math.Max(baseSettings.ProfileSegments, 128),
        FaceSegments = baseSettings.FaceSegments,
        ShowInternalEdges = baseSettings.ShowInternalEdges,
        CreaseAngle = baseSettings.CreaseAngle,
        FeatureEdgeColor = baseSettings.FeatureEdgeColor,
        InternalEdgeColor = baseSettings.InternalEdgeColor,
    };

    /// <summary>Os objetos da cena; com <paramref name="measure"/>, constrói cada um para dar o tamanho.</summary>
    public async Task<SceneObjectListReport> ListAsync(
        SceneProject project, bool measure, TessellationSettings settings, SceneObjectFrame frame = SceneObjectFrame.Local,
        CancellationToken cancellationToken = default)
    {
        var (objects, errors) = await EvaluateAsync(project, cancellationToken).ConfigureAwait(false);
        if (errors.Count > 0)
            return new SceneObjectListReport(project.Name, false, Array.Empty<SceneObjectEntry>(), errors);

        var entries = objects.Select(o =>
        {
            if (!measure) return new SceneObjectEntry(o);
            var mesh = BuildMesh(o.Feature, frame, settings);
            return new SceneObjectEntry(o, SceneObjectBounds.Of(mesh), mesh.TriangleCount);
        }).ToList();

        return new SceneObjectListReport(project.Name, true, entries, Array.Empty<ScriptDiagnostic>());
    }

    /// <summary>
    /// Grava um STL por objeto em <paramref name="outputFolder"/> (<c>nome.stl</c>, sobrescreve). Sem nomes,
    /// exporta todos os visíveis. Um nome que não resolve ou um objeto que sai vazio é erro no relatório,
    /// mas não impede os outros.
    /// </summary>
    public async Task<SceneObjectExportReport> ExportAsync(
        SceneProject project,
        IReadOnlyList<string>? names,
        string outputFolder,
        SceneObjectFrame frame,
        TessellationSettings settings,
        CancellationToken cancellationToken = default)
    {
        var (objects, errors) = await EvaluateAsync(project, cancellationToken).ConfigureAwait(false);
        if (errors.Count > 0)
            return new SceneObjectExportReport(project.Name, frame, Array.Empty<SceneObjectExportItem>(), Array.Empty<SceneObjectNameProblem>(), errors);

        return await ExportObjectsAsync(project.Name, objects, names, outputFolder, frame, settings, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// O mesmo que <see cref="ExportAsync"/>, sobre as features de uma execução que já aconteceu (a cópia de
    /// trabalho do harness, por exemplo).
    /// </summary>
    public Task<SceneObjectExportReport> ExportFeaturesAsync(
        string sceneName,
        IEnumerable<IFeature> features,
        IReadOnlyList<string>? names,
        string outputFolder,
        SceneObjectFrame frame,
        TessellationSettings settings,
        CancellationToken cancellationToken = default) =>
        ExportObjectsAsync(sceneName, SceneObjectCatalog.List(features), names, outputFolder, frame, settings, cancellationToken);

    private async Task<SceneObjectExportReport> ExportObjectsAsync(
        string sceneName,
        IReadOnlyList<SceneObject> objects,
        IReadOnlyList<string>? names,
        string outputFolder,
        SceneObjectFrame frame,
        TessellationSettings settings,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SceneObject> chosen;
        IReadOnlyList<SceneObjectNameProblem> problems;
        if (names == null || names.Count == 0)
        {
            chosen = objects.Where(o => o.Visible).ToList();
            problems = Array.Empty<SceneObjectNameProblem>();
        }
        else
        {
            (chosen, problems) = SceneObjectCatalog.Resolve(objects, names);
        }

        Directory.CreateDirectory(outputFolder);
        var usedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<SceneObjectExportItem>();
        foreach (var obj in chosen)
        {
            cancellationToken.ThrowIfCancellationRequested();
            items.Add(await ExportOneAsync(obj, outputFolder, frame, settings, usedFileNames).ConfigureAwait(false));
        }

        return new SceneObjectExportReport(sceneName, frame, items, problems, Array.Empty<ScriptDiagnostic>());
    }

    private async Task<SceneObjectExportItem> ExportOneAsync(
        SceneObject obj, string outputFolder, SceneObjectFrame frame, TessellationSettings settings, HashSet<string> usedFileNames)
    {
        var problemsBefore = _kernel.BuildProblems.Keys.ToHashSet();
        TriangleMesh mesh;
        try
        {
            mesh = BuildMesh(obj.Feature, frame, settings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new SceneObjectExportItem(obj.Name, null, 0, null, 0, 0, Array.Empty<string>(),
                $"o kernel falhou ao construir a geometria ({ex.GetType().Name}: {ex.Message})");
        }

        var warnings = _kernel.BuildProblems
            .Where(p => !problemsBefore.Contains(p.Key))
            .Select(p => p.Value)
            .ToList();

        if (mesh.TriangleCount == 0)
        {
            string reason = warnings.Count > 0 ? string.Join(" ", warnings) : "o kernel gerou uma geometria vazia";
            return new SceneObjectExportItem(obj.Name, null, 0, null, 0, 0, Array.Empty<string>(), reason);
        }

        string path = Path.Combine(outputFolder, UniqueFileName(obj.Name, usedFileNames));
        await _stl.ExportAsync(mesh, path, asBinary: true).ConfigureAwait(false);

        var closure = MeshClosureCheck.Check(mesh);
        return new SceneObjectExportItem(
            obj.Name, path, mesh.TriangleCount, SceneObjectBounds.Of(mesh),
            closure.Open, closure.NonManifold, warnings, null);
    }

    /// <summary>
    /// A malha do objeto. Peça no referencial local: a malha da definição; espelhada na montagem, espelhada
    /// em X, para a peça não trocar de mão. Sólido solto, ou referencial do mundo: a malha como está na cena.
    /// </summary>
    private TriangleMesh BuildMesh(IFeature feature, SceneObjectFrame frame, TessellationSettings settings)
    {
        if (frame == SceneObjectFrame.Local && feature is PartInstance instance)
        {
            var local = _kernel.BuildFeatureMesh(instance.Definition, settings);
            return instance.Placement.IsMirrored ? local.Transform(Placement.MirrorX()) : local;
        }

        return _kernel.BuildFeatureMesh(feature, settings);
    }

    private async Task<(IReadOnlyList<SceneObject> Objects, IReadOnlyList<ScriptDiagnostic> Errors)> EvaluateAsync(
        SceneProject project, CancellationToken cancellationToken)
    {
        if (_evaluator == null)
            throw new InvalidOperationException("Serviço criado sem avaliador: use ExportFeaturesAsync.");

        var documents = project.ReadDocuments();
        var result = await _evaluator.EvaluateAsync(documents, cancellationToken).ConfigureAwait(false);
        if (result.Success)
            return (SceneObjectCatalog.List(result.Features), Array.Empty<ScriptDiagnostic>());

        var errors = result.Diagnostics.Where(d => d.Severity == ScriptDiagnosticSeverity.Error).ToList();
        if (errors.Count == 0)
        {
            errors.Add(new ScriptDiagnostic(string.Empty, 0, 0, ScriptDiagnosticSeverity.Error, "CAD0000",
                result.ErrorMessage ?? "Falha desconhecida ao avaliar a cena."));
        }
        return (Array.Empty<SceneObject>(), errors);
    }

    /// <summary><c>nome.stl</c> sem caracteres inválidos; repetido ganha <c>_2</c>, <c>_3</c>…</summary>
    private static string UniqueFileName(string name, HashSet<string> used)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':' }).ToHashSet();
        string stem = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        if (stem.Length == 0) stem = "objeto";

        string candidate = stem + ".stl";
        for (int n = 2; !used.Add(candidate); n++)
            candidate = $"{stem}_{n}.stl";
        return candidate;
    }
}
