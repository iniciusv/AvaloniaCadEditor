/// <summary>
/// Chapa impressa que emenda a extrusão do topo (extrusao_2020_topo_y_b) na vertical traseira de baixo dela
/// (extrusao_2020_trilho_z_b_traseira): 45 × 20 × 5 mm, encostada na face externa das duas, que ficam no
/// mesmo plano. Os primeiros 20 mm cobrem a ponta da extrusão do topo e o resto a ponta de cima da vertical.
/// Desenhada deitada, como se imprime: a face que encosta nos perfis fica para baixo (z = 0) e os furos
/// correm em Z. A cena a gira para montar.
/// Três furos passantes para M3 no meio da largura (eixo do rasgo dos perfis), presos com porca T: um a
/// 10 mm da ponta do topo (na extrusão do topo) e dois na vertical, a 30 e a 40 mm dessa ponta (10 mm entre
/// eles, o comprimento de uma porca T). A chapa passa 5 mm do último furo.
/// Cada furo tem um rebaixo de 2 mm na face de fora (z = 5) para a cabeça do parafuso.
/// Bevel de 1 mm nas arestas do corpo, cortado antes dos furos: as bocas ficam vivas.
/// Origem local (0, 0, 0) no canto da face de apoio, na ponta que vai na extrusão do topo (x = 0) e na borda
/// de trás (y = 0); X = comprimento, Y = largura, Z = espessura.
/// </summary>
public sealed record ChapaEmendaTopoTraseira : Part
{
    protected override IFeature Build()
    {
        const double comprimento = 45;
        const double largura = 20;
        const double espessura = 5;
        const double profundidadeRebaixo = 2;

        var corpo = new BoxFeature(Point3D.Origin, comprimento, largura, espessura) { Name = "corpo" };
        var corpo_chanfrado = new FilletFeature("corpo_chanfrado", corpo, 1)
        {
            Mode = FilletMode.Bevel,
            ApplyToAllEdges = true
        };

        // Os furos entram pela face de fora (onde fica a cabeça), descendo até a face de apoio.
        var m3 = FuroRebaixado.M3;
        var paraBaixo = new Vector3D(0, 0, -1);
        var furo_topo = new FuroRebaixado(new Point3D(10, largura / 2, espessura), paraBaixo, espessura, m3.DiametroFuro, m3.DiametroRebaixo, profundidadeRebaixo).Instance("furo_topo");
        var furo_vertical_cima = new FuroRebaixado(new Point3D(30, largura / 2, espessura), paraBaixo, espessura, m3.DiametroFuro, m3.DiametroRebaixo, profundidadeRebaixo).Instance("furo_vertical_cima");
        var furo_vertical_baixo = new FuroRebaixado(new Point3D(40, largura / 2, espessura), paraBaixo, espessura, m3.DiametroFuro, m3.DiametroRebaixo, profundidadeRebaixo).Instance("furo_vertical_baixo");

        return BooleanFeature.CreateDifference("chapa_emenda_topo_traseira", corpo_chanfrado, furo_topo, furo_vertical_cima, furo_vertical_baixo);
    }
}
