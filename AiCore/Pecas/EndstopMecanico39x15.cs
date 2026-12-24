/// <summary>
/// Endstop mecânico de placa comprida (39 × 15, a vermelha "estilo RAMPS"), com o microswitch deitado na placa e a
/// alavanca saindo pela borda comprida de cima. Usado no endstop do eixo X.
/// Medidas da foto do anúncio (39 × 15) e do usuário (18,5 entre os furos); o resto foi estimado pela foto:
/// - dois furos de Ø3 ao longo da borda de cima, um de cada lado do microswitch, a DistanciaFuros entre centros e
///   DistanciaFurosBorda abaixo da borda; o meio entre eles fica a PosicaoFurosY da ponta do conector;
/// - outros dois furos na ponta do conector (só para ver; o adaptador não usa);
/// - microswitch (13 × 6,5 na placa, 5,8 de altura) centrado entre os furos, 0,6 para dentro da borda de cima;
///   alavanca de 14 articulada na ponta do lado oposto ao conector, com a ponta solta a 4 da borda;
/// - conector de 3 pinos na ponta da esquerda.
/// Origem local (0, 0, 0) no meio entre os dois furos, na face de trás da placa (lado das soldas);
/// X = espessura (componentes para +X), Y = comprimento (conector em −Y), Z = largura (borda da alavanca em +Z).
/// Mesmo referencial do <see cref="EndstopMecanico"/>: a alavanca é empurrada para −Z.
/// </summary>
public sealed record EndstopMecanico39x15(
    double EspessuraPlaca = 1.6,
    double Comprimento = 39,
    double Largura = 15,
    double DistanciaFuros = 18.5,
    double DistanciaFurosBorda = 2.9,   // dos furos à borda de cima (a da alavanca)
    double PosicaoFurosY = 25.6,        // da ponta do conector ao meio entre os furos
    double DiametroFuro = 3,
    double RecuoMicroswitch = 0.6,      // do topo do microswitch para dentro da borda de cima
    double AlturaMicroswitch = 5.8,
    double ComprimentoAlavanca = 14,
    double AlavancaSolta = 4,           // da borda de cima à ponta da alavanca solta
    double CliqueAcimaMicroswitch = 1.5) : Part
{
    /// <summary>Ponta do conector e a outra ponta, em Y local.</summary>
    public double YInicio => -PosicaoFurosY;
    public double YFim => Comprimento - PosicaoFurosY;

    /// <summary>Borda de cima da placa (a da alavanca), em Z local.</summary>
    public double ZBorda => DistanciaFurosBorda;

    /// <summary>Topo do microswitch, em Z local.</summary>
    public double ZTopoMicroswitch => ZBorda - RecuoMicroswitch;

    /// <summary>Posição (Z local) da alavanca quando o microswitch clica: um pouco além da borda da placa.</summary>
    public double AlturaClique => ZTopoMicroswitch + CliqueAcimaMicroswitch;

    protected override IFeature Build()
    {
        var zBaixo = ZBorda - Largura;
        var placa = new BoxFeature(new Point3D(0, YInicio, zBaixo), EspessuraPlaca, Comprimento, Largura) { Name = "placa" };

        // Microswitch deitado na placa, centrado entre os furos, e a alavanca por cima dele, articulada na ponta +Y e
        // subindo para −Y até AlavancaSolta além da borda.
        var zTopo = ZTopoMicroswitch;
        var microswitch = new BoxFeature(new Point3D(EspessuraPlaca, -6.5, zTopo - 6.5), AlturaMicroswitch, 13, 6.5) { Name = "microswitch" };
        var pivo = new Point3D(EspessuraPlaca + 0.9, 6, zTopo);
        var subida = ZBorda + AlavancaSolta - zTopo - 0.5;
        var anguloAlavanca = System.Math.Asin(subida / ComprimentoAlavanca) * 180.0 / System.Math.PI;
        var alavanca_reta = new BoxFeature(new Point3D(pivo.X, pivo.Y - ComprimentoAlavanca, zTopo), 4, ComprimentoAlavanca, 0.5) { Name = "alavanca_reta" };
        var alavanca = alavanca_reta.Transformed(Placement.RotationAbout(pivo, Vector3D.UnitX, -anguloAlavanca), name: "alavanca");

        // Conector de 3 pinos perto da ponta −Y, logo depois dos dois furos dessa ponta.
        var conector = new BoxFeature(new Point3D(EspessuraPlaca, YInicio + 4, zBaixo + 1), 6.4, 6, 13) { Name = "conector" };

        var endstop_inteiro = BooleanFeature.CreateUnion("endstop_inteiro", placa, microswitch, alavanca, conector);

        var furo_a = new CylinderFeature(new Point3D(-1, -DistanciaFuros / 2.0, 0), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_a" };
        var furo_b = new CylinderFeature(new Point3D(-1, DistanciaFuros / 2.0, 0), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_b" };
        var furo_conector_cima = new CylinderFeature(new Point3D(-1, YInicio + 2.3, 0), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_conector_cima" };
        var furo_conector_baixo = new CylinderFeature(new Point3D(-1, YInicio + 2.3, -10.2), Vector3D.UnitX, DiametroFuro / 2.0, EspessuraPlaca + 2) { Name = "furo_conector_baixo" };
        return BooleanFeature.CreateDifference("endstop_mecanico_39x15", endstop_inteiro, furo_a, furo_b, furo_conector_cima, furo_conector_baixo);
    }
}
