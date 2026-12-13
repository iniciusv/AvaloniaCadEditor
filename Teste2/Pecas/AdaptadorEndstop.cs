/// <summary>
/// Suporte em L invertido que prende o <see cref="EndstopMecanico"/> em cima de um
/// <see cref="BracoFixacaoM3"/>, com a alavanca do endstop para cima (+Z).
/// - Base: deitada sobre o topo do braço (Z = 0 a 5). Um furo M3 em (10, 10) recebe o parafuso
///   vertical do braço (fixacao_extrusao, o que no outro braço vai para a porca T da extrusão): ele
///   entra por baixo do braço e a porca fica num sextavado na face de cima da base.
/// - Placa: em pé na borda X = Profundidade. Dois furos M3 a 20 mm (o passo da placa do endstop),
///   em Y = 4 e Y = Comprimento - 4, 4 abaixo do topo (Z = Altura - 4), espaçadores de 3 mm na frente
///   para as soldas e sextavado para a porca atrás. O endstop fica na frente dos espaçadores,
///   componentes para +X; o conector dele desce na frente da placa, fora do braço, abaixo do topo da base.
///   Altura mínima ≈ 13: abaixo disso o sextavado das porcas entra na base.
/// Com um parafuso só, a peça pode girar em volta dele até o aperto da porca segurar.
/// O corpo tem chanfro de 1 mm em todas as arestas; furos e alojamentos ficam com as arestas vivas.
/// Origem local (0, 0, 0) no canto inferior da base; X = profundidade (da base para a placa),
/// Y = comprimento (ao longo do braço), Z = altura.
/// Na cena, girado 90° em Z: X local vira o Y do mundo e Y local vira o -X.
/// </summary>
public sealed record AdaptadorEndstop(
    double Comprimento = 28,
    double Profundidade = 20,
    double Altura = 16) : Part
{
    protected override IFeature Build()
    {
        var base_l = new BoxFeature(Point3D.Origin, Profundidade, Comprimento, 5) { Name = "base_l" };
        var placa = new BoxFeature(new Point3D(Profundidade - 5, 0, 0), 5, Comprimento, Altura) { Name = "placa" };
        var corpo = BooleanFeature.CreateUnion("corpo", base_l, placa);
        // Chanfro antes dos furos: as bocas e o fundo dos alojamentos ficam vivos.
        var corpo_chanfrado = new FilletFeature("corpo_chanfrado", corpo, 1)
        {
            Mode = FilletMode.Bevel,
            ApplyToAllEdges = true
        };

        // Espaçadores Ø7 × 3 na face da frente da placa, sob os furos da placa do endstop.
        var espacador_a = new CylinderFeature(new Point3D(Profundidade, 4, Altura - 4), Vector3D.UnitX, 3.5, 3) { Name = "espacador_a" };
        var espacador_b = new CylinderFeature(new Point3D(Profundidade, Comprimento - 4, Altura - 4), Vector3D.UnitX, 3.5, 3) { Name = "espacador_b" };
        var corpo_com_espacadores = BooleanFeature.CreateUnion("corpo_com_espacadores", corpo_chanfrado, espacador_a, espacador_b);

        // Parafuso vertical do braço: sobe pela base, porca no sextavado da face de cima.
        var fixacao_braco = new FuroSextavadoM3(new Point3D(10, 10, 5), new Vector3D(0, 0, -1), 5).Instance("fixacao_braco");

        // Parafusos do endstop: porca no sextavado de trás, atravessam placa e espaçador.
        var fixacao_endstop_a = new FuroSextavadoM3(new Point3D(Profundidade - 5, 4, Altura - 4), Vector3D.UnitX, 8).Instance("fixacao_endstop_a");
        var fixacao_endstop_b = new FuroSextavadoM3(new Point3D(Profundidade - 5, Comprimento - 4, Altura - 4), Vector3D.UnitX, 8).Instance("fixacao_endstop_b");

        return BooleanFeature.CreateDifference("adaptador_endstop", corpo_com_espacadores,
            fixacao_braco, fixacao_endstop_a, fixacao_endstop_b);
    }
}
