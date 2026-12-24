/// <summary>
/// Adaptador do endstop X: chapa parafusada embaixo da extrusão Y B, com o <see cref="EndstopMecanico39x15"/> deitado em
/// cima da parte que avança para dentro da máquina, a alavanca para o hotend (−X). Depois do homing do Y, o X anda para
/// +X até o dissipador do hotend empurrar a alavanca.
/// Referencial: X = 0 na face interna da extrusão (a do lado do hotend; a chapa avança para −X), Y = 0 na linha do eixo do
/// hotend com o Y no home, Z = 0 na face de baixo da extrusão (a chapa fica embaixo, em −Z).
/// - Chapa: Espessura, de x = XBordaPlaca (a borda da placa do endstop, do lado da alavanca) até a face externa da
///   extrusão (x = LarguraExtrusao), do comprimento do endstop mais MargemY de cada lado.
/// - Chaveta: um ressalto de LarguraChaveta no canal de baixo da extrusão, ao longo dela, para a chapa ficar alinhada.
/// - Fixação na extrusão: dois furos M3 simples no meio do canal (x = LarguraExtrusao / 2), para parafusos em porcas T;
///   a cabeça fica embaixo da chapa.
/// - Endstop: placa deitada com a face de trás para baixo, sobre dois espaçadores de Espacador (o vão das soldas), a borda
///   da alavanca em x = XBordaPlaca. Os furos da placa ficam só DistanciaFurosBorda da borda, e a borda não pode avançar
///   (o dissipador encosta nela): não cabe porca. O M3 entra por cima da placa e rosqueia no plástico, num furo-guia de
///   DiametroFuroGuia que atravessa espaçador e chapa (M3 × 8).
/// Nada da chapa nem da placa fica antes de XBordaPlaca: só a alavanca passa dali.
/// O corpo é chanfrado (bevel) antes dos furos; as bocas ficam vivas.
/// </summary>
public sealed record AdaptadorEndstopX(
    double XBordaPlaca = -19.35,
    double Espessura = 5,
    double LarguraExtrusao = 20,
    double LarguraChaveta = 5.6,
    double AlturaChaveta = 1.5,
    double YInicioEndstop = -25.6,      // EndstopMecanico39x15.YInicio
    double YFimEndstop = 13.4,          // EndstopMecanico39x15.YFim
    double DistanciaFurosEndstop = 18.5,
    double DistanciaFurosBorda = 2.9,
    double MargemY = 2,
    double Espacador = 3,
    double DiametroEspacador = 5.8,     // 2 × DistanciaFurosBorda: a borda do espaçador fica rente à borda da placa do endstop
    double DiametroFuroGuia = 2.6,
    double DiametroFuroFixacao = 3.4,
    double RaioChanfro = 1.0) : Part
{
    /// <summary>Origem do <see cref="EndstopMecanico39x15"/> (meio entre os furos, na face de trás da placa).</summary>
    public Point3D OrigemEndstop => new(XFurosEndstop, 0, Espacador);

    /// <summary>Linha dos furos do endstop, em X.</summary>
    public double XFurosEndstop => XBordaPlaca + DistanciaFurosBorda;

    protected override IFeature Build()
    {
        var yInicio = YInicioEndstop - MargemY;
        var yFim = YFimEndstop + MargemY;
        var comprimento = yFim - yInicio;

        var chapa = new BoxFeature(new Point3D(XBordaPlaca, yInicio, -Espessura), LarguraExtrusao - XBordaPlaca, comprimento, Espessura) { Name = "chapa" };
        var chapa_chanfrada = new FilletFeature("chapa_chanfrada", chapa, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };

        // Chaveta no canal de baixo da extrusão (entra 0,5 na chapa).
        var chaveta = new BoxFeature(new Point3D(LarguraExtrusao / 2.0 - LarguraChaveta / 2.0, yInicio + RaioChanfro, -0.5), LarguraChaveta, comprimento - 2 * RaioChanfro, AlturaChaveta + 0.5) { Name = "chaveta" };

        // Espaçadores sob os furos da placa do endstop (entram 0,5 na chapa).
        var xFuros = XFurosEndstop;
        var yFuro = DistanciaFurosEndstop / 2.0;
        var espacador_a = new CylinderFeature(new Point3D(xFuros, -yFuro, -0.5), Vector3D.UnitZ, DiametroEspacador / 2.0, Espacador + 0.5) { Name = "espacador_a" };
        var espacador_b = new CylinderFeature(new Point3D(xFuros, yFuro, -0.5), Vector3D.UnitZ, DiametroEspacador / 2.0, Espacador + 0.5) { Name = "espacador_b" };
        var corpo = BooleanFeature.CreateUnion("corpo", chapa_chanfrada, chaveta, espacador_a, espacador_b);

        // Fixação na extrusão: M3 em porca T, no meio do canal, perto das pontas da chapa.
        var xFixacao = LarguraExtrusao / 2.0;
        var furo_fixacao_a = new CylinderFeature(new Point3D(xFixacao, yInicio + 7, -Espessura - 1), Vector3D.UnitZ, DiametroFuroFixacao / 2.0, Espessura + AlturaChaveta + 2) { Name = "furo_fixacao_a" };
        var furo_fixacao_b = new CylinderFeature(new Point3D(xFixacao, yFim - 7, -Espessura - 1), Vector3D.UnitZ, DiametroFuroFixacao / 2.0, Espessura + AlturaChaveta + 2) { Name = "furo_fixacao_b" };

        // Parafusos do endstop: furo-guia para o M3 rosquear no plástico, atravessando espaçador e chapa.
        var furo_guia_endstop_a = new CylinderFeature(new Point3D(xFuros, -yFuro, -Espessura - 1), Vector3D.UnitZ, DiametroFuroGuia / 2.0, Espessura + Espacador + 2) { Name = "furo_guia_endstop_a" };
        var furo_guia_endstop_b = new CylinderFeature(new Point3D(xFuros, yFuro, -Espessura - 1), Vector3D.UnitZ, DiametroFuroGuia / 2.0, Espessura + Espacador + 2) { Name = "furo_guia_endstop_b" };

        return BooleanFeature.CreateDifference("adaptador_endstop_x", corpo,
            furo_fixacao_a, furo_fixacao_b, furo_guia_endstop_a, furo_guia_endstop_b);
    }
}
