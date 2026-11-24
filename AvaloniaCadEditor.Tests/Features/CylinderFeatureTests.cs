using AvaloniaCadEditor.Domain.Features;
using AvaloniaCadEditor.Domain.ValueObjects;
using FluentAssertions;

namespace AvaloniaCadEditor.Tests.Features;

public class CylinderFeatureTests
{
    [Fact]
    public void FromWorkPlane_NoPlanoXZ_LevaOCentroPelosEixosDoPlano()
    {
        // XZ: X local = X do mundo, Y local = Z do mundo, normal = -Y. Antes, o ponto local era somado à
        // origem como se o plano fosse o XY, e o cilindro saía em (10, 5, 0).
        var plane = new WorkPlane(new Point3D(1, 2, 3), new Vector3D(0, -1, 0), new Vector3D(1, 0, 0));

        var cylinder = CylinderFeature.FromWorkPlane(plane, new Point3D(10, 5, 0), radius: 4, height: 20);

        cylinder.GlobalBaseCenter.X.Should().BeApproximately(11, 1e-9);
        cylinder.GlobalBaseCenter.Y.Should().BeApproximately(2, 1e-9);
        cylinder.GlobalBaseCenter.Z.Should().BeApproximately(8, 1e-9);
        cylinder.GlobalDirection.Y.Should().BeApproximately(-1, 1e-9);
    }

    [Fact]
    public void FromWorkPlane_ZLocal_AndaPelaNormal()
    {
        var plane = new WorkPlane(Point3D.Origin, new Vector3D(1, 0, 0), new Vector3D(0, 1, 0));

        var cylinder = CylinderFeature.FromWorkPlane(plane, new Point3D(0, 0, 7), radius: 1, height: 1);

        cylinder.GlobalBaseCenter.X.Should().BeApproximately(7, 1e-9);
        cylinder.GlobalBaseCenter.Y.Should().BeApproximately(0, 1e-9);
        cylinder.GlobalBaseCenter.Z.Should().BeApproximately(0, 1e-9);
    }

    [Fact]
    public void FromWorkPlane_NoPlanoXY_SomaAOrigem()
    {
        var plane = new WorkPlane(new Vector3D(0, 0, 1), new Point3D(1, 2, 3));

        var cylinder = CylinderFeature.FromWorkPlane(plane, new Point3D(10, 5, 0), radius: 4, height: 20);

        cylinder.GlobalBaseCenter.Should().Be(new Point3D(11, 7, 3));
    }
}
