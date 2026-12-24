/// <summary>
/// Endstop mecânico de placa quadrada (20,2 × 20,2) com microswitch e conector XH2.54 de 3 pinos, usado no probe.
/// Medidas da foto do anúncio:
/// - placa 20,2 de largura × 20,2 de altura; 26,2 de altura total até a ponta da alavanca solta;
/// - dois furos de Ø3 a 12 entre centros (a foto dizia 15; medido na peça: 12), na borda de baixo (a do conector),
///   a DistanciaFurosBorda (2,6) dela;
/// - microswitch (12,8 × 5,8 × 6,5) na borda de cima, centrado, com a alavanca saindo por cima dele;
/// - conector XH de 3 pinos logo acima da linha dos furos (posição aproximada, só para ver o volume).
/// A altura do microswitch e o ângulo da alavanca foram estimados pela foto (a alavanca sobe até os 26,2): confira
/// AlturaClique na peça real.
/// Origem local (0, 0, 0) no meio entre os dois furos, na face de trás da placa (lado das soldas);
/// X = espessura (componentes para +X), Y = largura, Z = altura (alavanca para +Z). Mesmo referencial do
/// <see cref="EndstopMecanico"/>.
/// </summary>
public sealed record EndstopMecanicoXH(
    double EspessuraPlaca = 1.6,
    double LarguraPlaca = 20.2,
    double AlturaPlaca = 20.2,
    double DistanciaFuros = 12,
    double DistanciaFurosBorda = 2.6,   // dos furos à borda de baixo da placa
    double DiametroFuro = 3,
    double AlturaTotal = 26.2,          // da borda de baixo da placa à ponta da alavanca solta
    double AlturaMicroswitch = 5.8,
    double ComprimentoAlavanca = 16,
    double ClareiraClique = 0.5) : Part
{
    /// <summary>Topo do microswitch (rente à borda de cima da placa), em Z local.</summary>
    public double ZTopoMicroswitch => AlturaPlaca - DistanciaFurosBorda;

    /// <summary>Altura (Z local) da alavanca quando o microswitch clica: um pouco acima do topo dele.</summary>
    public double AlturaClique => ZTopoMicroswitch + ClareiraClique;

    protected override IFeature Build()
    {
        var zBorda = -DistanciaFurosBorda;
        var placa = new BoxFeature(new Point3D(0, -LarguraPlaca / 2.0, zBorda), EspessuraPlaca, LarguraPlaca, AlturaPlaca) { Name = "placa" };

        // Microswitch rente à borda de cima e alavanca inclinada a partir do canto dele, até a ponta a AlturaTotal.
        var zTopo = ZTopoMicroswitch;
        var microswitch = new BoxFeature(new Point3D(EspessuraPlaca, -6.4, zTopo - AlturaMicroswitch), 6.5, 12.8, AlturaMicroswitch) { Name = "microswitch" };
        var subidaAlavanca = AlturaTotal + zBorda - zTopo - 0.5;
        var anguloAlavanca = System.Math.Asin(subidaAlavanca / ComprimentoAlavanca) * 180.0 / System.Math.PI;
        var alavanca_reta = new BoxFeature(new Point3D(EspessuraPlaca + 1, -6, zTopo), 4, ComprimentoAlavanca, 0.5) { Name = "alavanca_reta" };
        var alavanca = alavanca_reta.Transformed(Placement.RotationAbout(new Point3D(EspessuraPlaca + 1, -6, zTopo), Vector3D.UnitX, anguloAlavanca), name: "alavanca");

        // Conector XH2.54 de 3 pinos, logo acima da linha dos furos (com o passo de 12, não cabe entre eles).
        var conector = new BoxFeature(new Point3D(EspessuraPlaca, -5, DiametroFuro / 2.0 + 0.5), 7, 10, 6) { Name = "conector" };

        var endstop_inteiro = BooleanFeature.CreateUnion("endstop_inteiro", placa, microswitch, alavanca, conector);

        var furo_a = new CylinderFeature(new Point3D(-1, -DistanciaFuros / 2.0, 0), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_a" };
        var furo_b = new CylinderFeature(new Point3D(-1, DistanciaFuros / 2.0, 0), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_b" };
        return BooleanFeature.CreateDifference("endstop_mecanico_xh", endstop_inteiro, furo_a, furo_b);
    }
}
