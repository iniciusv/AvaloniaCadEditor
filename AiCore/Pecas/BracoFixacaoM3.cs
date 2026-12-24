/// <summary>
/// Braço que liga o <see cref="BlocoFixacaoLosangoM3"/> à extrusão 2020 de cima.
/// - Encaixe no bloco: dois furos M3 ao longo de X, alinhados com fixacao_a e fixacao_b do bloco
///   (y = 5 e y = 15, na meia altura). Cada um tem rebaixo de 30 mm vindo da ponta X = Comprimento,
///   para o parafuso atravessar só os 10 mm finais do braço antes de entrar no bloco (M3×30, porca no
///   sextavado da outra face do bloco).
/// - Fixação na extrusão: um furo vertical M3 no canal dela (x = 30, y = 10), entrando por baixo, entre
///   os dois rebaixos horizontais. A cabeça fica num rebaixo de 4 mm vindo do fundo, que para abaixo dos
///   rebaixos horizontais, e o parafuso prende numa porca T no canal da extrusão.
/// O corpo tem chanfro de 1 mm em todas as arestas; furos e rebaixos ficam com as arestas vivas.
/// Origem local (0, 0, 0) no canto inferior; X = comprimento, Y = largura, Z = altura.
/// </summary>
public sealed record BracoFixacaoM3(
    double Comprimento = 40,
    double Largura = 20,
    double Altura = 20) : Part
{
    protected override IFeature Build()
    {
        var corpo = new BoxFeature(Point3D.Origin, Comprimento, Largura, Altura) { Name = "corpo" };
        // Chanfro antes dos furos: as bocas e o fundo dos rebaixos ficam vivos.
        var corpo_chanfrado = new FilletFeature("corpo_chanfrado", corpo, 1)
        {
            Mode = FilletMode.Bevel,
            ApplyToAllEdges = true
        };

        var paraTras = new Vector3D(-1, 0, 0);

        // Parafusos que entram no bloco: cabeça no fundo do rebaixo de 30 mm, 10 mm de material até o bloco.
        var fixacao_a = new FuroRebaixado(new Point3D(Comprimento, 5, 10), paraTras, Comprimento, 3.4, 6.5, 30).Instance("fixacao_a");
        var fixacao_b = new FuroRebaixado(new Point3D(Comprimento, 15, 10), paraTras, Comprimento, 3.4, 6.5, 30).Instance("fixacao_b");

        // Parafuso para a porca T da extrusão: entra pelo fundo, passa entre os dois rebaixos horizontais.
        var fixacao_extrusao = new FuroRebaixado(new Point3D(30, 10, 0), Vector3D.UnitZ, Altura, 3.4, 6.5, 4).Instance("fixacao_extrusao");

        return BooleanFeature.CreateDifference("braco_fixacao_m3", corpo_chanfrado,
            fixacao_a, fixacao_b, fixacao_extrusao);
    }
}
