using System.Text.Json;
using AiCore.Models;
using AvaloniaCadEditor.Application.Ai;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Harness.Tools;
using AvaloniaCadEditor.Harness.Tools.Export;
using AvaloniaCadEditor.Infrastructure.IO;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;
using FluentAssertions;

namespace AvaloniaCadEditor.Harness.Tests.Agents;

/// <summary>
/// A IA grava objetos da cena em STL (export_stl) pelo mesmo serviço do comando <c>export</c>. A pasta vem da
/// composição, nunca do modelo, e a cópia de trabalho não muda.
/// </summary>
public sealed class ExportStlToolTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "avaloniacad-tests", Guid.NewGuid().ToString("N"), "STL");

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_folder)!, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private StlExportSetup Setup() =>
        new(() => new OpenCascadeGeometryKernel(), new StlService(), () => new TessellationSettings(), _folder);

    private HarnessChatSession Session(ScriptedModel model, bool withExport = true) =>
        new(new LlmOptions { ApiKey = "fake" }, new CadScriptProtocol(), new RoslynSceneEvaluator(), new OpenCascadeGeometryKernel(),
            send: model.Send, stlExport: withExport ? Setup() : null);

    private static List<string> ToolResults(HarnessChatSession session) =>
        session.History.Where(m => m.IsTool).Select(m => m.Content).ToList();

    [Fact]
    public async Task Exporta_APecaPeloNome_NoReferencialDela_SemAlterarACena()
    {
        var model = new ScriptedModel()
            .ThenCall("export_stl", "{\"targets\":[\"placa_1\"]}")
            .ThenSay("Gravei.");
        var session = Session(model);

        var result = await session.SendAsync("Exporta a placa para eu imprimir", TestProject.Context);

        result.IsValid.Should().BeTrue(result.Error);
        result.Changes.Should().BeEmpty("exportar não altera o código");
        string path = Path.Combine(_folder, "placa_1.stl");
        File.Exists(path).Should().BeTrue();
        ToolResults(session)[0].Should().Contain(path).And.Contain("50 x 30 x 5 mm").And.Contain("OK: 1 arquivo(s) gravado(s).");
    }

    [Fact]
    public async Task ComAlteracoesDoTurno_ExportaACopiaDeTrabalho_EAvisa()
    {
        var model = new ScriptedModel()
            .ThenCall("replace_in_file", "{\"path\":\"Pecas/Placa.cs\",\"old_text\":\"Largura = 50\",\"new_text\":\"Largura = 80\"}")
            .ThenCall("export_stl", "{\"targets\":\"placa_1\",\"fine\":false}")
            .ThenSay("Pronto.");
        var session = Session(model);

        await session.SendAsync("Alarga a placa para 80 e exporta", TestProject.Context);

        ToolResults(session)[1].Should().Contain("80 x 30 x 5 mm").And.Contain("ainda não aplicou").And.Contain("Pecas/Placa.cs");
    }

    [Fact]
    public async Task NomeErrado_VoltaComSugestoes_ENaoGravaNada()
    {
        var model = new ScriptedModel()
            .ThenCall("export_stl", "{\"targets\":[\"placa\"]}")
            .ThenSay("Não achei.");
        var session = Session(model);

        await session.SendAsync("Exporta a placa", TestProject.Context);

        ToolResults(session)[0].Should().Contain("Nenhum objeto chamado 'placa'").And.Contain("placa_1").And.Contain("FALHOU");
        Directory.Exists(_folder).Should().BeTrue();
        Directory.GetFiles(_folder).Should().BeEmpty();
    }

    [Fact]
    public async Task SemAlvosNemAll_PedeOsNomes()
    {
        var model = new ScriptedModel().ThenCall("export_stl").ThenSay("ok");
        var session = Session(model);

        await session.SendAsync("Exporta", TestProject.Context);

        ToolResults(session)[0].Should().StartWith("Erro:").And.Contain("list_targets");
        Directory.Exists(_folder).Should().BeFalse();
    }

    [Fact]
    public async Task SoApareceQuandoAComposicaoLiga_ENuncaParaOInspetor()
    {
        var com = new ScriptedModel().ThenSay("ok");
        var sem = new ScriptedModel().ThenSay("ok");

        await Session(com).SendAsync("oi", TestProject.Context);
        await Session(sem, withExport: false).SendAsync("oi", TestProject.Context);

        com.Calls[0].ToolNames.Should().Contain("export_stl");
        sem.Calls[0].ToolNames.Should().NotContain("export_stl");
        new ExportStlTool(Setup()).IsReadOnly.Should().BeFalse("grava em disco: fica fora do Inspetor e do cache do laço");
    }

    [Theory]
    [InlineData("{\"t\":[\"a\",\" b \",\"\"]}")]
    [InlineData("{\"t\":\"a, b,\"}")]
    public void StringList_AceitaArrayOuTextoComVirgulas(string json)
    {
        using var doc = JsonDocument.Parse(json);

        new ToolArgs(doc.RootElement).StringList("t").Should().Equal("a", "b");
    }
}
