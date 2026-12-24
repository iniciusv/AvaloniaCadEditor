/// <summary>
/// Endstop mecânico comum de impressora 3D (placa 27 × 13 com microswitch e conector de 3 pinos),
/// para conferir o encaixe do <see cref="AdaptadorEndstop"/>. Medidas do desenho do fabricante:
/// - placa: 27 de largura nas orelhas, 13 de altura; corpo central de 13 de largura;
/// - furos de fixação a 20 entre centros, 3,5 abaixo da borda de cima, nas orelhas arredondadas (R 3,5);
/// - microswitch 12,7 × 6,3 na borda de cima, com a alavanca saindo para cima;
/// - conector de 10 de largura, 7 abaixo da borda de baixo.
/// Origem local (0, 0, 0) no meio entre os dois furos, na face de trás da placa (lado das soldas);
/// X = espessura (componentes para +X), Y = largura, Z = altura (alavanca para +Z).
/// A borda de cima da placa fica em Z = 3,5 e a de baixo em Z = -9,5.
/// </summary>
public sealed record EndstopMecanico(double EspessuraPlaca = 1.6) : Part
{
    protected override IFeature Build()
    {
        // Placa: faixa das orelhas, as duas orelhas arredondadas e o corpo central.
        var faixa_orelhas = new BoxFeature(new Point3D(0, -10, -3.5), EspessuraPlaca, 20, 7) { Name = "faixa_orelhas" };
        var orelha_a = new CylinderFeature(new Point3D(0, -10, 0), Vector3D.UnitX, 3.5, EspessuraPlaca) { Name = "orelha_a" };
        var orelha_b = new CylinderFeature(new Point3D(0, 10, 0), Vector3D.UnitX, 3.5, EspessuraPlaca) { Name = "orelha_b" };
        var corpo_placa = new BoxFeature(new Point3D(0, -6.5, -9.5), EspessuraPlaca, 13, 13) { Name = "corpo_placa" };

        // Microswitch na borda de cima e alavanca levemente inclinada por cima dele.
        var microswitch = new BoxFeature(new Point3D(EspessuraPlaca, -6.35, -1.3), 6, 12.7, 6.3) { Name = "microswitch" };
        var alavanca_reta = new BoxFeature(new Point3D(EspessuraPlaca + 1, -6, 5), 4, 16, 0.5) { Name = "alavanca_reta" };
        var alavanca = alavanca_reta.Transformed(Placement.RotationAbout(new Point3D(EspessuraPlaca + 1, -6, 5), Vector3D.UnitX, 8), name: "alavanca");

        // Conector de 3 pinos saindo 7 abaixo da borda de baixo.
        var conector = new BoxFeature(new Point3D(EspessuraPlaca, -5, -16.5), 6, 10, 9) { Name = "conector" };

        var endstop_inteiro = BooleanFeature.CreateUnion("endstop_inteiro", faixa_orelhas,
            orelha_a, orelha_b, corpo_placa, microswitch, alavanca, conector);

        var furo_a = new CylinderFeature(new Point3D(-1, -10, 0), Vector3D.UnitX, 1.6, EspessuraPlaca + 2) { Name = "furo_a" };
        var furo_b = new CylinderFeature(new Point3D(-1, 10, 0), Vector3D.UnitX, 1.6, EspessuraPlaca + 2) { Name = "furo_b" };
        return BooleanFeature.CreateDifference("endstop_mecanico", endstop_inteiro, furo_a, furo_b);
    }
}
