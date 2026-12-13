/// <summary>
/// Vazio de fixação M3 com alojamento SEXTAVADO para a porca: furo passante Ø3,4 + bolsão hexagonal
/// coaxial (6 entre faces = porca M3 de 5,5 com folga, 3 de fundo por padrão para a porca de 2,4), para ser
/// SUBTRAÍDO de outra peça (no Build dela:
/// <c>var fixacao_a = new FuroSextavadoM3(...).Instance("fixacao_a");</c> e a instância entra no CreateDifference).
/// É o <see cref="FuroRebaixado"/> com o rebaixo cilíndrico trocado por um sextavado.
/// Coordenadas: as da peça hospedeira — construída já no lugar e instanciada sem Placement.
///  - Face: centro do furo SOBRE a face por onde a porca entra (o bolsão avança 1 mm para fora dela).
///  - Direcao: para dentro do material.
///  - Profundidade: espessura atravessada pelo furo, a partir da Face (ele sai 1 mm além).
///  - ProfundidadeSextavado: fundo do bolsão hexagonal a partir da Face (padrão 3, o da porca M3).
/// Um vértice do sextavado aponta para +Z quando o furo é horizontal: o teto do bolsão fica em
/// ponta e imprime sem suporte.
/// </summary>
public sealed record FuroSextavadoM3(
    Point3D Face = default,
    Vector3D? Direcao = null,
    double Profundidade = 10,
    double ProfundidadeSextavado = 3) : Part
{
    /// <summary>Vazio: a biblioteca oferece "Furar a peça aberta" (Face e Direcao vêm do clique).</summary>
    public override bool IsCutter => true;

    protected override IFeature Build()
    {
        const double sobra = 1;
        var direcao = (Direcao ?? new Vector3D(0, 0, -1)).Normalize();

        // Eixo do vértice do sextavado: +Z projetado no plano da boca (ou +X, se o furo for vertical).
        var referencia = System.Math.Abs(direcao.DotProduct(Vector3D.UnitZ)) < 0.9 ? Vector3D.UnitZ : Vector3D.UnitX;
        var eixo_vertice = (referencia - direcao * referencia.DotProduct(direcao)).Normalize();

        // 6 entre faces: apótema 3, vértice a 3,464 do centro.
        var plano_sextavado = new WorkPlane(origin: Face - direcao * sobra, normal: direcao, xAxis: eixo_vertice);
        var vertices_sextavado = new[]
        {
            new Point3D(3.464, 0, 0),
            new Point3D(1.732, 3, 0),
            new Point3D(-1.732, 3, 0),
            new Point3D(-3.464, 0, 0),
            new Point3D(-1.732, -3, 0),
            new Point3D(1.732, -3, 0)
        };
        var sextavado = new PrismFeature(vertices_sextavado, height: ProfundidadeSextavado + sobra, plane: plano_sextavado, name: "sextavado");

        // O furo começa na própria Face, já dentro do bolsão, para as duas tampas não ficarem coplanares.
        var furo = new CylinderFeature(Face, direcao, 1.7, Profundidade + sobra) { Name = "furo" };
        var furo_sextavado = BooleanFeature.CreateUnion("furo_sextavado", sextavado, furo);
        return furo_sextavado;
    }
}
