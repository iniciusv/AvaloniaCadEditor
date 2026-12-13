using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AvaloniaCadEditor.Application.Export;
using AvaloniaCadEditor.Application.Scenes;
using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.Mesh;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Domain.ValueObjects;
using AvaloniaCadEditor.Infrastructure.IO;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.Infrastructure.Scripting;
using FluentAssertions;
using Xunit;

namespace AvaloniaCadEditor.Tests.Scenes;

/// <summary>
/// O serviço atrás de <c>list</c> e <c>export</c>: avalia a cena de verdade, constrói no OCCT e grava STL.
/// A peça <c>Calco</c> vai de x 2 a 32 no referencial dela, para o espelho e a rotação aparecerem nas caixas.
/// </summary>
public class SceneObjectExportTests
{
    private const string Scene = """
        var base_1 = new BoxFeature(new Point3D(0, 0, 0), 60, 40, 10) { Name = "base_1" };
        AddFeature(base_1);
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
        var folder = new SceneTestFolder("Exportar");
        var project = folder.CreateScene();
        folder.Write("Cena.cs", Scene);
        folder.Write("Pecas/Calco.cs", Part);
        return (folder, project);
    }

    private static SceneObjectExportService CreateService() =>
        new(new RoslynSceneEvaluator(), new OpenCascadeGeometryKernel(), new StlService());

    [Fact]
    public async Task List_TrazPecasESolidos_SemFerramentas_ComOrigemNoCodigo()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService().ListAsync(project, measure: false, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        report.Objects.Select(o => o.Object.Name).Should().Equal("base_1", "calco_girado", "calco_espelhado", "escondido");
        var girado = report.Objects.Single(o => o.Object.Name == "calco_girado").Object;
        girado.Kind.Should().Be(SceneObject.PartKind);
        girado.PartType.Should().Be("Calco");
        girado.File.Should().Be("Cena.cs");
        girado.Line.Should().Be(3);
        report.Objects.Single(o => o.Object.Name == "escondido").Object.Visible.Should().BeFalse();
        report.Objects.Should().OnlyContain(o => o.Bounds == null, "sem --medir nada é construído");
    }

    [Fact]
    public async Task List_ComMedir_DaOTamanhoNoReferencialDaPeca()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService().ListAsync(project, measure: true, new TessellationSettings());

        var girado = report.Objects.Single(o => o.Object.Name == "calco_girado");
        girado.Bounds!.SizeX.Should().BeApproximately(30, 1e-3);
        girado.Bounds.SizeY.Should().BeApproximately(10, 1e-3);
        girado.Triangles.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Export_Local_PecaGiradaSaiComoFoiDesenhada_EEspelhadaNaoTrocaDeMao()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        string output = Path.Combine(folder.Parent, "stl");

        var report = await CreateService().ExportAsync(
            project, new[] { "calco_girado", "calco_espelhado", "base_1" }, output, SceneObjectFrame.Local, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        var girado = report.Items.Single(i => i.Name == "calco_girado");
        girado.Bounds.Should().Be(new SceneObjectBounds(2, 0, 0, 32, 10, 5));
        girado.OpenEdges.Should().Be(0);
        girado.NonManifoldEdges.Should().Be(0);

        // Espelhada em X no referencial dela: x de -32 a -2, não a peça "direita" de 2 a 32.
        report.Items.Single(i => i.Name == "calco_espelhado").Bounds.Should().Be(new SceneObjectBounds(-32, 0, 0, -2, 10, 5));

        // Sólido solto não tem referencial próprio: sai no mundo.
        report.Items.Single(i => i.Name == "base_1").Bounds.Should().Be(new SceneObjectBounds(0, 0, 0, 60, 40, 10));

        foreach (var item in report.Items)
        {
            item.Path.Should().Be(Path.Combine(output, item.Name + ".stl"));
            ReadBinaryStlTriangleCount(item.Path!).Should().Be(item.Triangles);
        }
    }

    [Fact]
    public async Task Export_Mundo_PecaSaiComoEstaNaMontagem()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService().ExportAsync(
            project, new[] { "calco_girado", "calco_espelhado" }, Path.Combine(folder.Parent, "stl"), SceneObjectFrame.World, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        var girado = report.Items.Single(i => i.Name == "calco_girado").Bounds!;
        girado.SizeX.Should().BeApproximately(10, 1e-3);
        girado.SizeY.Should().BeApproximately(30, 1e-3);
        report.Items.Single(i => i.Name == "calco_espelhado").Bounds.Should().Be(new SceneObjectBounds(-132, 0, 0, -102, 10, 5));
    }

    [Fact]
    public async Task Export_SemNomes_LevaSoOsVisiveis()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService().ExportAsync(
            project, null, Path.Combine(folder.Parent, "stl"), SceneObjectFrame.Local, new TessellationSettings());

        report.Success.Should().BeTrue(because: report.Format());
        report.Items.Select(i => i.Name).Should().Equal("base_1", "calco_girado", "calco_espelhado");
    }

    [Fact]
    public async Task Export_NomeInexistente_ReprovaComSugestoes_MasGravaOsOutros()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;

        var report = await CreateService().ExportAsync(
            project, new[] { "calco", "BASE_1" }, Path.Combine(folder.Parent, "stl"), SceneObjectFrame.Local, new TessellationSettings());

        report.Success.Should().BeFalse();
        report.NameProblems.Should().ContainSingle()
            .Which.Suggestions.Should().BeEquivalentTo("calco_girado", "calco_espelhado");
        report.Items.Should().ContainSingle(i => i.Name == "base_1" && i.Success, "sem o nome exato, vale sem diferença de maiúsculas");
        report.Format().Should().Contain("Nenhum objeto chamado 'calco'").And.Contain("FALHOU: 1 erro(s), 1 arquivo(s) gravado(s).");
    }

    [Fact]
    public async Task Export_CenaComErro_NaoGravaNada()
    {
        var (folder, project) = CreateScene();
        using var _ = folder;
        folder.Write("Pecas/Calco.cs", "public sealed record Calco : Part { }");
        string output = Path.Combine(folder.Parent, "stl");

        var report = await CreateService().ExportAsync(project, new[] { "base_1" }, output, SceneObjectFrame.Local, new TessellationSettings());

        report.Success.Should().BeFalse();
        report.Errors.Should().NotBeEmpty();
        report.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Export_Fino_TemMaisTriangulosNosPerfisCirculares()
    {
        using var folder = new SceneTestFolder("Fino");
        var project = folder.CreateScene();
        folder.Write("Cena.cs", """
            var pino = new CylinderFeature(new Point3D(0, 0, 0), Vector3D.UnitZ, 5, 10) { Name = "pino" };
            AddFeature(pino);

            """);
        var normal = new TessellationSettings();

        var grosso = await CreateService().ExportAsync(project, new[] { "pino" }, Path.Combine(folder.Parent, "a"), SceneObjectFrame.Local, normal);
        var fino = await CreateService().ExportAsync(project, new[] { "pino" }, Path.Combine(folder.Parent, "b"), SceneObjectFrame.Local,
            SceneObjectExportService.Fine(normal));

        fino.Items.Single().Triangles.Should().BeGreaterThan(grosso.Items.Single().Triangles);
        fino.Items.Single().OpenEdges.Should().Be(0);
    }

    [Fact]
    public void Fine_NuncaPioraOQueOUsuarioCalibrou()
    {
        var calibrado = new TessellationSettings { LinearDeflection = 0.005, AngularDeflection = 0.05, ProfileSegments = 256 };

        var fino = SceneObjectExportService.Fine(calibrado);

        fino.LinearDeflection.Should().Be(0.005);
        fino.AngularDeflection.Should().Be(0.05);
        fino.ProfileSegments.Should().Be(256);
    }

    private static int ReadBinaryStlTriangleCount(string path)
    {
        var bytes = File.ReadAllBytes(path);
        int count = BitConverter.ToInt32(bytes, 80);
        bytes.Length.Should().Be(84 + count * 50, "STL binário: cabeçalho de 84 bytes e 50 por triângulo");
        return count;
    }
}

public class SceneObjectCatalogTests
{
    private static SceneObject Obj(string name, string? partType = null) =>
        new(name, partType == null ? SceneObject.SolidKind : SceneObject.PartKind, partType, "BoxFeature", true, null, 0);

    [Fact]
    public void Resolve_NomeExatoGanhaDoSemMaiusculas()
    {
        var objects = new[] { Obj("Base"), Obj("base") };

        var (found, problems) = SceneObjectCatalog.Resolve(objects, new[] { "base" });

        problems.Should().BeEmpty();
        found.Should().ContainSingle().Which.Name.Should().Be("base");
    }

    [Fact]
    public void Resolve_SoSemMaiusculasEMaisDeUm_EAmbiguo()
    {
        var objects = new[] { Obj("Base"), Obj("base") };

        var (found, problems) = SceneObjectCatalog.Resolve(objects, new[] { "BASE" });

        found.Should().BeEmpty();
        problems.Should().ContainSingle().Which.Suggestions.Should().Equal("Base", "base");
    }

    [Fact]
    public void Resolve_Inexistente_SugereOsQueContemOTermoNoNomeOuNoTipo()
    {
        var objects = new[] { Obj("suporte_a"), Obj("Extrusao2020_1", "Extrusao2020"), Obj("mesa") };

        var (_, problems) = SceneObjectCatalog.Resolve(objects, new[] { "extrusao" });

        problems.Should().ContainSingle().Which.Suggestions.Should().Equal("Extrusao2020_1");
    }

    [Fact]
    public void Resolve_NomeRepetidoNoPedido_ResolveUmaVez()
    {
        var objects = new[] { Obj("mesa") };

        var (found, problems) = SceneObjectCatalog.Resolve(objects, new[] { "mesa", "mesa" });

        problems.Should().BeEmpty();
        found.Should().ContainSingle();
    }
}

public class MeshClosureCheckTests
{
    private static TriangleMesh Box(double x) =>
        new OpenCascadeGeometryKernel().BuildFeatureMesh(new BoxFeature(new Point3D(x, 0, 0), 10, 10, 10) { Name = "caixa" });

    [Fact]
    public void CaixaDoKernel_EFechada()
    {
        MeshClosureCheck.Check(Box(0)).IsClosed.Should().BeTrue();
    }

    [Fact]
    public void SemUmTriangulo_TemTresArestasAbertas()
    {
        var box = Box(0);
        var mesh = new TriangleMesh(box.Positions, box.Normals, box.Indices.Skip(3).ToArray());

        MeshClosureCheck.Check(mesh).Should().Be(new MeshClosure(Open: 3, NonManifold: 0));
    }

    [Fact]
    public void DuasCaixasQueSeTocamNumaAresta_SaoNaoManifold()
    {
        var a = Box(0);
        var b = new OpenCascadeGeometryKernel().BuildFeatureMesh(new BoxFeature(new Point3D(10, 10, 0), 10, 10, 10) { Name = "outra" });

        var closure = MeshClosureCheck.Check(TriangleMesh.Combine(new[] { a, b }, includeFeatureNormals: false));

        closure.Open.Should().Be(0);
        closure.NonManifold.Should().BeGreaterThan(0);
    }
}
