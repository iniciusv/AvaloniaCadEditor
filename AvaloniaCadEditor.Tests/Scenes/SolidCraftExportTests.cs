using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Export;
using AvaloniaCadEditor.Application.Interfaces;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Infrastructure.Export.SolidCraft;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;
using FluentAssertions;
using Xunit;

namespace AvaloniaCadEditor.Tests.Scenes;

/// <summary>
/// O export para o SolidCraft: avalia a cena de verdade, grava um STEP por componente no OCCT e o script de
/// montagem. O <c>solidcraft-cli</c> é falso, menos no último teste, que roda o instalado quando há um.
/// </summary>
public class SolidCraftExportTests
{
    private const string Scene = """
        var base_1 = new BoxFeature(new Point3D(0, 0, 0), 60, 40, 10) { Name = "base_1" };
        AddFeature(base_1);
        Add(new Calco(), at: Placement.At(0, 50, 0), name: "calco_reto");
        Add(new Calco(), at: Placement.At(100, 0, 0, rotationZDegrees: 90), name: "calco_girado");
        Add(new Calco(), at: Placement.MirrorX(atX: -50), name: "calco_espelhado");
        var escondido = new BoxFeature(new Point3D(0, 0, 50), 5, 5, 5) { Name = "escondido", IsVisible = false };
        AddFeature(escondido);

        """;

    private const string Part = """
        public sealed record Calco : Part
        {
            protected override IFeature Build() =>
                new BoxFeature(new Point3D(2, 0, 0), 30, 10, 5) { Name = "Calco" };
        }

        """;

    private static (SceneTestFolder Folder, SceneProject Project) CreateScene()
    {
        var folder = new SceneTestFolder("Montagem");
        var project = folder.CreateScene();
        folder.Write("Cena.cs", Scene);
        folder.Write("Pecas/Calco.cs", Part);
        return (folder, project);
    }

    private static SolidCraftExportService CreateService(ISolidCraftCli? cli) =>
        new(new RoslynSceneEvaluator(), new OpenCascadeGeometryKernel(), cli);

    [Fact]
    public async Task PecasIguaisSaoUmComponente_EspelhadaESolidoSoltoTemOSeu_EscondidoFica()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        string output = Path.Combine(folder.Parent, "solidcraft");

        var report = await CreateService(new FakeCli(installed: false)).ExportAsync(project, output, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        report.Plan.Components.Select(c => c.Name).Should().Equal("base_1", "Calco", "calco_espelhado");
        report.Plan.Occurrences.Select(o => (o.OccurrenceName, o.SceneName)).Should().Equal(
            ("base_1:1", "base_1"), ("Calco:1", "calco_reto"), ("Calco:2", "calco_girado"), ("calco_espelhado:1", "calco_espelhado"));

        foreach (var component in report.Plan.Components)
        {
            string path = Path.Combine(output, component.StepFile);
            File.ReadAllText(path).Should().StartWith("ISO-10303-21;", because: $"{path} é um STEP");
        }

        // Peça no referencial dela: a mesma caixa de x 2 a 32, venha de qual instância vier.
        using (var calco = OcctNet.Wrapper.OcctShape.ImportStep(Path.Combine(output, "pecas", "Calco.step")))
        {
            var box = calco.BoundingBox;
            box.MinX.Should().BeApproximately(2, 1e-4);
            box.MaxX.Should().BeApproximately(32, 1e-4);
        }

        File.ReadAllText(Path.Combine(output, SolidCraftExportReport.OccurrencesFile)).Should()
            .Contain("Calco:2\tcalco_girado\tCalco\tpecas/Calco.step");
        report.DesignPath.Should().BeNull();
        report.DesignNote.Should().Contain("solidcraft-cli não encontrado").And.Contain("--script-relative");
    }

    [Fact]
    public async Task Script_InsereCadaComponenteUmaVez_EMoveAsOutrasOcorrenciasPelaMatrizAbsoluta()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        string output = Path.Combine(folder.Parent, "solidcraft");

        await CreateService(new FakeCli(installed: false)).ExportAsync(project, output, new TessellationSettings());

        using var script = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, SolidCraftExportReport.ScriptFile)));
        var commands = script.RootElement.GetProperty("commands").EnumerateArray()
            .Select(c => (Id: c.GetProperty("command").GetString(), Params: c.GetProperty("params"))).ToList();

        commands.Select(c => c.Id).Should().Equal(
            "file.insert_step", "file.insert_step", "occurrence.copy", "occurrence.move", "file.insert_step");

        var calco = commands[1].Params;
        calco.GetProperty("path").GetString().Should().Be("pecas/Calco.step");
        calco.GetProperty("name").GetString().Should().Be("Calco");
        calco.GetProperty("flatten").GetBoolean().Should().BeTrue();
        Numbers(calco.GetProperty("matrix")).Should().Equal(1, 0, 0, 0, 0, 1, 0, 50, 0, 0, 1, 0);

        commands[2].Params.GetProperty("component").GetString().Should().Be("Calco");
        var move = commands[3].Params;
        move.GetProperty("occurrence").GetString().Should().Be("Calco:2");
        move.GetProperty("space").GetString().Should().Be("world");
        // 90° em Z: o x local vai para +Y e o y local para -X.
        Numbers(move.GetProperty("to_matrix")).Should().Equal(0, -1, 0, 100, 1, 0, 0, 0, 0, 0, 1, 0);

        // Espelhada: o SolidCraft recusa matriz com espelho, então o STEP já vem no mundo.
        Numbers(commands[4].Params.GetProperty("matrix")).Should().Equal(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0);
    }

    [Fact]
    public async Task ProjetoQueJaExiste_EMantido_SemChamarOSolidCraft()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        string output = Path.Combine(folder.Parent, "solidcraft");
        Directory.CreateDirectory(output);
        string design = Path.Combine(output, project.Name + ".sc");
        File.WriteAllText(design, "editado no SolidCraft");
        var cli = new FakeCli(installed: true);

        var report = await CreateService(cli).ExportAsync(project, output, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        cli.Runs.Should().BeEmpty();
        File.ReadAllText(design).Should().Be("editado no SolidCraft");
        report.DesignNote.Should().Contain("já existe e foi mantido");

        await CreateService(cli).ExportAsync(project, output, new TessellationSettings(), overwriteDesign: true);
        cli.Runs.Should().ContainSingle().Which.Should().Be((Path.Combine(output, SolidCraftExportReport.ScriptFile), design));
    }

    [Fact]
    public async Task FalhaDoSolidCraft_ReprovaComASaidaDele()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService(new FakeCli(installed: true, exitCode: 1, stderr: "error: step 3 (occurrence.move): boom"))
            .ExportAsync(project, Path.Combine(folder.Parent, "solidcraft"), new TessellationSettings());

        report.Success.Should().BeFalse();
        report.DesignFailed.Should().BeTrue();
        report.Format().Should().Contain("step 3 (occurrence.move): boom");
    }

    [Fact]
    public async Task ErroNaCena_NaoGravaNada()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        folder.Write("Cena.cs", "Add(new PecaQueNaoExiste());");
        string output = Path.Combine(folder.Parent, "solidcraft");

        var report = await CreateService(new FakeCli(installed: true)).ExportAsync(project, output, new TessellationSettings());

        report.Success.Should().BeFalse();
        report.Errors.Should().NotBeEmpty();
        Directory.Exists(output).Should().BeFalse();
    }

    /// <summary>
    /// O contrato de verdade com o SolidCraft (nomes das ocorrências, matriz linha a linha, <c>flatten</c>): roda
    /// o <c>solidcraft-cli</c> instalado e mede onde cada peça ficou. Sem ele instalado, não há o que conferir.
    /// </summary>
    [Fact]
    public async Task ComOSolidCraftInstalado_CadaPecaFicaOndeEstaNaCena()
    {
        var cli = new SolidCraftCli();
        if (cli.Locate() == null) return;

        var (folder, project) = CreateScene();
        using var _ = folder;
        string output = Path.Combine(folder.Parent, "solidcraft");

        var report = await CreateService(cli).ExportAsync(project, output, new TessellationSettings());
        report.Success.Should().BeTrue(because: report.Format());
        report.DesignPath.Should().NotBeNull();

        string measureScript = Path.Combine(output, "medir.json");
        File.WriteAllText(measureScript, """{"commands":[{"command":"inspect.measure","params":{}}]}""");
        var psi = new System.Diagnostics.ProcessStartInfo(cli.Locate()!) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "run", measureScript, "--in", report.DesignPath!, "--results" }) psi.ArgumentList.Add(a);
        using var process = System.Diagnostics.Process.Start(psi)!;
        string json = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        process.ExitCode.Should().Be(0, await process.StandardError.ReadToEndAsync());

        using var doc = JsonDocument.Parse(json);
        var boxes = doc.RootElement[0].GetProperty("bodies").EnumerateArray().ToDictionary(
            b => b.GetProperty("name").GetString()!,
            b => (Min: Numbers(b.GetProperty("bbox").GetProperty("min")), Max: Numbers(b.GetProperty("bbox").GetProperty("max"))));

        boxes.Should().HaveCount(4);
        Close(boxes["Calco"], [2, 50, 0], [32, 60, 5]);
        Close(boxes["Calco (Calco:2)"], [90, 2, 0], [100, 32, 5]);
        Close(boxes["calco_espelhado"], [-132, 0, 0], [-102, 10, 5]);
        Close(boxes["base_1"], [0, 0, 0], [60, 40, 10]);
    }

    private static void Close((double[] Min, double[] Max) box, double[] min, double[] max)
    {
        for (int i = 0; i < 3; i++)
        {
            box.Min[i].Should().BeApproximately(min[i], 1e-4);
            box.Max[i].Should().BeApproximately(max[i], 1e-4);
        }
    }

    private static double[] Numbers(JsonElement array) => array.EnumerateArray().Select(e => e.GetDouble()).ToArray();

    private sealed class FakeCli(bool installed, int exitCode = 0, string stderr = "") : ISolidCraftCli
    {
        public List<(string Script, string Design)> Runs { get; } = [];

        public string? Locate() => installed ? "/fake/solidcraft-cli" : null;

        public Task<SolidCraftCliResult> RunScriptAsync(string scriptPath, string designPath, CancellationToken cancellationToken = default)
        {
            Runs.Add((scriptPath, designPath));
            if (exitCode == 0) File.WriteAllText(designPath, "sc");
            return Task.FromResult(new SolidCraftCliResult(exitCode, string.Empty, stderr));
        }
    }
}
