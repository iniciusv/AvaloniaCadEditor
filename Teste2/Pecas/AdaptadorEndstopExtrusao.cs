/// <summary>
/// Versão do <see cref="AdaptadorEndstop"/> que é só uma chapa em L de cabeça para baixo, parafusada direto numa face da
/// <see cref="Extrusao2020"/>: o <see cref="EndstopMecanico"/> fica de frente, paralelo à face, centrado no
/// canal da extrusão, com os componentes para fora e a alavanca para cima.
/// - Chapa: Espessura para fora da extrusão (X = 0 encosta na face), 35 de largura × Altura, em L de cabeça
///   para baixo: uma barra de cima com a largura toda e 12 de altura, que leva o endstop, e uma perna à
///   direita (Y = 18 a 35) que desce até o pé e leva a fixação. Y = 15 (meio) fica no canal da extrusão.
/// - Endstop: no alto da chapa. Dois furos M3 a 20 mm (o passo da placa do endstop), em Y = meio ± 10,
///   4 abaixo do topo (Z = Altura - 4): a borda de cima da placa do endstop fica rente ao topo da chapa.
///   Espaçadores de 8 mm na frente; a porca fica num sextavado na face de trás,
///   presa pela própria extrusão depois de montada. O parafuso entra pela frente do endstop (M3×16).
/// - Fixação: um furo M3 na perna, em Y = 25 (meio + 10, alinhado com o furo b do endstop, 10 da borda
///   direita) e Z = 12, com rebaixo para a cabeça na face da frente. Fica fora do canal da extrusão.
/// O corpo tem chanfro de 1 mm em todas as arestas; furos e alojamentos ficam com as arestas vivas.
/// Origem local (0, 0, 0) no canto inferior de trás da chapa; X = para fora da extrusão, Y = largura,
/// Z = altura (ao longo da extrusão vertical).
/// </summary>
public sealed record AdaptadorEndstopExtrusao(
    double Altura = 43,
    double Espessura = 6) : Part
{
    protected override IFeature Build()
    {
        const double largura = 35;
        const double espacador = 8;
        const double meio = 15;
        var altura_furos = Altura - 4;

        // L de cabeça para baixo: barra de cima (12 de altura, largura toda) e perna à direita (Y = 18 a 35) até o pé.
        var barra = new BoxFeature(new Point3D(0, 0, Altura - 12), Espessura, largura, 12) { Name = "barra" };
        var perna = new BoxFeature(new Point3D(0, 18, 0), Espessura, 17, Altura) { Name = "perna" };
        var chapa = BooleanFeature.CreateUnion("chapa", barra, perna);
        // Chanfro antes dos furos: as bocas e o fundo dos alojamentos ficam vivos.
        var chapa_chanfrada = new FilletFeature("chapa_chanfrada", chapa, 1)
        {
            Mode = FilletMode.Bevel,
            ApplyToAllEdges = true
        };

        // Espaçadores Ø8 na face da frente, sob os furos da placa do endstop.
        var espacador_a = new CylinderFeature(new Point3D(Espessura, meio - 10, altura_furos), Vector3D.UnitX, 4, espacador) { Name = "espacador_a" };
        var espacador_b = new CylinderFeature(new Point3D(Espessura, meio + 10, altura_furos), Vector3D.UnitX, 4, espacador) { Name = "espacador_b" };
        var chapa_com_espacadores = BooleanFeature.CreateUnion("chapa_com_espacadores", chapa_chanfrada, espacador_a, espacador_b);

        // Parafusos do endstop: porca no sextavado de trás, atravessam chapa e espaçador.
        var fixacao_endstop_a = new FuroSextavadoM3(new Point3D(0, meio - 10, altura_furos), Vector3D.UnitX, Espessura + espacador).Instance("fixacao_endstop_a");
        var fixacao_endstop_b = new FuroSextavadoM3(new Point3D(0, meio + 10, altura_furos), Vector3D.UnitX, Espessura + espacador).Instance("fixacao_endstop_b");

        // Parafuso de fixação na perna, 10 à direita do meio.
        var fixacao_extrusao_b = new FuroRebaixado(new Point3D(Espessura, meio + 10, 12), new Vector3D(-1, 0, 0), Espessura, 3.4, 6.5, 3).Instance("fixacao_extrusao_b");

        return BooleanFeature.CreateDifference("adaptador_endstop_extrusao", chapa_com_espacadores,
            fixacao_endstop_a, fixacao_endstop_b, fixacao_extrusao_b);
    }
}
