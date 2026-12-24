/// <summary>
/// Bloco de fixação com 4 furos passantes para M3 ao longo de X, em losango na face YZ: um em cima e um
/// embaixo, no meio da largura, e dois lado a lado (fixacao_a_oposta e fixacao_b_oposta) na meia altura, 10 mm
/// entre centros. Os dois da meia altura têm o furo vazando a peça, mas o bolsão sextavado da porca só existe na
/// face X = 0 e tem <c>ProfundidadeSextavado</c> (15 mm) de fundo.
/// Segue o padrão do <see cref="BlocoFixacaoPontaM3"/>: cada furo tem alojamento nas duas bocas (cabeça
/// de um lado, porca ou cabeça do outro). O de cima e o de baixo têm rebaixo cilíndrico Ø6,5 × 3;
/// as fixações laterais têm alojamento sextavado fundo para a porca (<see cref="FuroSextavadoM3"/>).
/// O corpo tem chanfro de 1 mm em todas as arestas; furos e alojamentos ficam com as arestas vivas.
/// Origem local (0, 0, 0) no canto inferior; X = espessura (sentido dos furos), Y = largura, Z = altura.
/// </summary>
public sealed record BlocoFixacaoLosangoM3(
    double Espessura = 20,
    double Largura = 20,
    double Altura = 40,
    double ProfundidadeSextavado = 15) : Part
{
    protected override IFeature Build()
    {
        var corpo = new BoxFeature(Point3D.Origin, Espessura, Largura, Altura) { Name = "corpo" };
        // Chanfro antes dos furos, como no BlocoFixacaoPontaM3: as bocas e o fundo dos alojamentos ficam vivos.
        var corpo_chanfrado = new FilletFeature("corpo_chanfrado", corpo, 1)
        {
            Mode = FilletMode.Bevel,
            ApplyToAllEdges = true
        };

        var paraTras = new Vector3D(-1, 0, 0);

        // Furos de cima e de baixo: rebaixo cilíndrico nas duas bocas.
        var furo_cima = new FuroRebaixado(new Point3D(Espessura, 10, 35), paraTras, Espessura, 3.4, 6.5, 3).Instance("furo_cima");
        var furo_baixo = new FuroRebaixado(new Point3D(Espessura, 10, 5), paraTras, Espessura, 3.4, 6.5, 3).Instance("furo_baixo");
        // O mesmo furo entrando pela face oposta: dá o rebaixo da outra boca.
        var furo_cima_oposto = new FuroRebaixado(new Point3D(0, 10, 35), Vector3D.UnitX, Espessura, 3.4, 6.5, 3).Instance("furo_cima_oposto");
        var furo_baixo_oposto = new FuroRebaixado(new Point3D(0, 10, 5), Vector3D.UnitX, Espessura, 3.4, 6.5, 3).Instance("furo_baixo_oposto");

        // Fixações lado a lado na meia altura: furo vazando a peça, bolsão sextavado de 15 mm só pela face X = 0.
        var fixacao_a_oposta = new FuroSextavadoM3(new Point3D(0, 5, 20), Vector3D.UnitX, Espessura, ProfundidadeSextavado).Instance("fixacao_a_oposta");
        var fixacao_b_oposta = new FuroSextavadoM3(new Point3D(0, 15, 20), Vector3D.UnitX, Espessura, ProfundidadeSextavado).Instance("fixacao_b_oposta");

        return BooleanFeature.CreateDifference("bloco_fixacao_losango_m3", corpo_chanfrado,
            furo_cima, furo_baixo, furo_cima_oposto, furo_baixo_oposto,
            fixacao_a_oposta, fixacao_b_oposta);
    }
}
