using AvaloniaCadEditor.Domain.ValueObjects;

namespace AvaloniaCadEditor.Application.Commands;

public enum AxisConstraint { None, X, Y, Z }

public static class AxisConstraintHelper
{
    public static Point3D Apply(Point3D currentPoint, Point3D basePoint, AxisConstraint constraint)
    {
        return constraint switch
        {
            AxisConstraint.X => new Point3D(currentPoint.X, basePoint.Y, basePoint.Z),
            AxisConstraint.Y => new Point3D(basePoint.X, currentPoint.Y, basePoint.Z),
            AxisConstraint.Z => new Point3D(basePoint.X, basePoint.Y, currentPoint.Z),
            _ => currentPoint
        };
    }

    public static AxisConstraint ToggleConstraint(CadKey key, AxisConstraint currentConstraint)
    {
        var newConstraint = currentConstraint;
        switch (key)
        {
            case CadKey.ArrowRight: newConstraint = AxisConstraint.X; break;
            case CadKey.ArrowLeft: newConstraint = AxisConstraint.Y; break;
            case CadKey.ArrowUp: newConstraint = AxisConstraint.Z; break;
        }

        if (currentConstraint == newConstraint && (key == CadKey.ArrowRight || key == CadKey.ArrowLeft || key == CadKey.ArrowUp))
        {
            return AxisConstraint.None; // Toggle off if the same key is pressed
        }
        
        return newConstraint;
    }

    /// <summary>Direção do eixo travado, nas coordenadas locais do plano de trabalho; null sem trava.</summary>
    public static Vector3D? Direction(AxisConstraint constraint) => constraint switch
    {
        AxisConstraint.X => Vector3D.UnitX,
        AxisConstraint.Y => Vector3D.UnitY,
        AxisConstraint.Z => Vector3D.UnitZ,
        _ => null
    };

    /// <summary>
    /// Ponto da reta <paramref name="basePoint"/> + s·<paramref name="axis"/> mais próximo do raio do mouse.
    /// É o que permite arrastar ao longo de um eixo que sai do plano de trabalho (a normal dele): o
    /// cursor projetado no plano nunca sai do plano, então só o raio diz a que altura ele aponta.
    /// Null quando o raio é paralelo ao eixo (olhando ao longo dele não dá para escolher a posição).
    /// </summary>
    public static Point3D? ClosestPointOnAxis(Point3D basePoint, Vector3D axis, Point3D rayPoint, Vector3D rayDirection)
    {
        if (axis.Length < 1e-12 || rayDirection.Length < 1e-12) return null;
        var a = axis.Normalize();
        var d = rayDirection.Normalize();

        // Mínimo de |(B + s·a) - (P + t·d)|² com a e d unitários.
        double b = a.DotProduct(d);
        double denominator = 1 - b * b;
        if (denominator < 1e-9) return null;

        var w = basePoint - rayPoint;
        double s = (b * w.DotProduct(d) - w.DotProduct(a)) / denominator;
        if (!double.IsFinite(s)) return null;
        return basePoint + a * s;
    }
}
