using System.Text.Json;
using System.Text.Json.Nodes;
using AvaloniaCadEditor.Application.Export;

namespace AvaloniaCadEditor.Harness.Tools.Export;

/// <summary>
/// Grava objetos da cena em STL para o usuário fatiar, pelo mesmo serviço do comando <c>export</c>
/// (<see cref="SceneObjectExportService"/>). Não altera a cópia de trabalho, mas grava em disco: por isso não é
/// só de leitura (o Inspetor não a recebe e o resultado não vai para o cache do laço).
/// </summary>
public sealed class ExportStlTool : ICadTool
{
    private readonly StlExportSetup _setup;

    public ExportStlTool(StlExportSetup setup)
    {
        _setup = setup ?? throw new ArgumentNullException(nameof(setup));
    }

    public string Name => "export_stl";

    public string Description =>
        "Grava objetos da cena em arquivos STL (um por objeto) para o usuário imprimir. Use só quando o usuário pedir " +
        "para exportar ou fatiar. Os nomes são os de list_targets (instâncias de peça e sólidos soltos). Peça sai no " +
        "referencial dela, como foi desenhada; com frame 'world', como está na montagem. Use fine=true para impressão " +
        "(furos e arcos mais redondos). A pasta de saída é fixa e vem na resposta: repasse os caminhos ao usuário.";

    public bool IsReadOnly => false;

    public JsonObject ParametersSchema => ToolSchema.Object(
        ToolSchema.StringList("targets", "Nomes dos objetos a exportar. Vazio com all=true exporta todos os visíveis.", required: false),
        ToolSchema.Boolean("all", "Exportar todos os objetos visíveis da cena (padrão false).", required: false),
        ToolSchema.String("frame", "Referencial: 'local' (peça como foi desenhada, padrão) ou 'world' (como na montagem).",
            required: false, values: new[] { "local", "world" }),
        ToolSchema.Boolean("fine", "Resolução de impressão: mais triângulos nos arcos (padrão true).", required: false));

    public async Task<string> ExecuteAsync(JsonElement args, CadToolContext context, CancellationToken cancellationToken)
    {
        var a = new ToolArgs(args);
        var targets = a.StringList("targets");
        bool all = a.Bool("all", false);
        bool fine = a.Bool("fine", true);
        var frame = (a.OptionalString("frame") ?? "local").Trim().ToLowerInvariant() switch
        {
            "local" => SceneObjectFrame.Local,
            "world" or "mundo" => SceneObjectFrame.World,
            var other => throw new ToolArgumentException($"frame '{other}' não existe: use 'local' ou 'world'.")
        };

        if (targets.Count == 0 && !all)
            return "Erro: diga o que exportar em 'targets' (nomes de list_targets) ou use all=true.";
        if (targets.Count > 0 && all)
            return "Erro: use 'targets' ou all=true, não os dois.";

        var evaluation = await context.EvaluateAsync(cancellationToken);
        if (!evaluation.Success)
            return $"Erro: a cena não executa com as alterações atuais: {evaluation.ErrorMessage}";

        var settings = fine ? SceneObjectExportService.Fine(_setup.Settings()) : _setup.Settings();
        var service = new SceneObjectExportService(_setup.KernelFactory(), _setup.Stl);

        SceneObjectExportReport report;
        try
        {
            report = await service.ExportFeaturesAsync("cena", evaluation.Features, all ? null : targets,
                _setup.OutputFolder, frame, settings, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Erro: não foi possível gravar em {_setup.OutputFolder} ({ex.Message}).";
        }

        string result = report.Format();
        if (context.Changes.Count > 0)
        {
            result += "Atenção: exportado com as alterações deste turno, que o usuário ainda não aplicou (" +
                string.Join(", ", context.Changes.Select(c => c.FilePath)) + ").\n";
        }
        return result;
    }
}
