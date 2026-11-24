using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.Mesh;
using AvaloniaCadEditor.Domain.Settings;
using AvaloniaCadEditor.Domain.ValueObjects;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using FluentAssertions;

namespace AvaloniaCadEditor.Tests.Features;

/// <summary>
/// O kernel não deixa sólido sumir sem motivo (§5.3) e não guarda o mesmo sólido OCCT em duas chaves do cache.
/// </summary>
public class KernelBuildProblemsTests
{
    private static readonly TessellationSettings Settings = new();

    [Fact]
    public void OperandoQueOKernelNaoConstroi_DeixaOMotivoEmBuildProblems()
    {
        var kernel = new OpenCascadeGeometryKernel();
        var corpo = new BoxFeature(Point3D.Origin, 10, 10, 10, "corpo");
        var malha = new ImportedMeshFeature(TriangleMesh.Empty, "malha");
        var corte = BooleanFeature.CreateDifference("corte", corpo, malha);

        var mesh = kernel.BuildFeatureMesh(corte, Settings);

        mesh.VertexCount.Should().BeGreaterThan(0, "a base continua, só a ferramenta fica de fora");
        kernel.BuildProblems.Should().ContainKey(malha.Id)
            .WhoseValue.Should().Contain("malha").And.Contain(nameof(ImportedMeshFeature));
    }

    [Fact]
    public void BooleanaQueDevolveABaseSemMudanca_InvalidadaNaoEstragaOSolidoDaBase()
    {
        var kernel = new OpenCascadeGeometryKernel();
        var corpo = new BoxFeature(Point3D.Origin, 10, 10, 10, "corpo");
        var semFerramenta = BooleanFeature.CreateDifference("sem_ferramenta", corpo,
            new ImportedMeshFeature(TriangleMesh.Empty, "malha"));
        kernel.BuildFeatureMesh(semFerramenta, Settings);

        // Antes, o resultado (o próprio sólido do corpo) ficava também na chave da booleana, e invalidá-la
        // descartava o sólido que o corpo ainda usava.
        kernel.InvalidateShape(semFerramenta.Id);

        var furo = new CylinderFeature(new Point3D(5, 5, -1), new Vector3D(0, 0, 1), 2, 12, "furo");
        var furado = BooleanFeature.CreateDifference("furado", corpo, furo);
        var mesh = kernel.BuildFeatureMesh(furado, Settings);

        mesh.VertexCount.Should().BeGreaterThan(0);
        kernel.BuildProblems.Should().NotContainKey(furado.Id);
    }
}
