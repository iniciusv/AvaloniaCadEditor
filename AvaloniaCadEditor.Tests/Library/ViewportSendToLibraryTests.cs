using System;
using AvaloniaCadEditor.Application.Services;
using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.ValueObjects;
using AvaloniaCadEditor.Infrastructure.OpenCascade;
using AvaloniaCadEditor.UI.ViewModels;
using FluentAssertions;
using Moq;
using Xunit;

namespace AvaloniaCadEditor.Tests.Library;

/// <summary>
/// "Enviar para a biblioteca" pelo botão direito na viewport: o menu oferece a peça sob o cursor
/// (<see cref="CadViewModel.PartTypeUnder"/>) e manda pelo mesmo evento da árvore.
/// </summary>
public class ViewportSendToLibraryTests
{
    private sealed record PecaDeTeste : Part
    {
        protected override IFeature Build() => throw new NotSupportedException();
    }

    /// <summary>Bloco de peça 20 × 20 × 10 em x = 100 e uma tampa solta por cima dele (z de 20 a 25).</summary>
    private static CadViewModel Scene()
    {
        var corpo = new BoxFeature(Point3D.Origin, 20, 20, 10) { Name = "corpo" };
        var bloco = new PartInstance<PecaDeTeste>(new PecaDeTeste(), corpo, Placement.At(100, 0, 0)) { Name = "bloco_1" };
        var tampa = new BoxFeature(new Point3D(95, -5, 20), 30, 30, 5) { Name = "tampa" };

        var vm = TestUtils.CreateCadViewModel(
            new Mock<AvaloniaCadEditor.Domain.Interfaces.IGeometryEngine>().Object,
            new Mock<IOSnapService>().Object,
            null,
            new OpenCascadeGeometryKernel());
        vm.Sketch.AddFeature(bloco);
        vm.Sketch.AddFeature(tampa);
        return vm;
    }

    private static Ray RayFrom(float z, float directionZ) =>
        new(new System.Numerics.Vector3(105, 5, z), new System.Numerics.Vector3(0, 0, directionZ));

    [Fact]
    public void PecaSobOCursor_DaOTipoDela()
    {
        var vm = Scene();

        vm.PartTypeUnder(RayFrom(-100, 1)).Should().Be(nameof(PecaDeTeste), "de baixo, o raio acha o bloco antes da tampa");
    }

    [Fact]
    public void SolidoSoltoSobOCursor_NaoOfereceEnviar()
    {
        var vm = Scene();

        vm.PartTypeUnder(RayFrom(100, -1)).Should().BeNull("de cima, o raio acha a tampa, que não é peça");
        vm.PartTypeUnder(new Ray(new System.Numerics.Vector3(500, 500, 100), new System.Numerics.Vector3(0, 0, -1))).Should().BeNull();
    }

    [Fact]
    public void EnviarPelaViewport_UsaOMesmoEventoDaArvore()
    {
        var vm = Scene();
        string? sent = null;
        vm.ModelTree.SendPartToLibraryRequested += type => sent = type;

        vm.ModelTree.RequestSendToLibrary(vm.PartTypeUnder(RayFrom(-100, 1))!);

        sent.Should().Be(nameof(PecaDeTeste));
    }
}
