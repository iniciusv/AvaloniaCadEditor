/// <summary>
/// Chapa do probe: parafusada na frente da parede do <see cref="SuporteProbe"/>, leva o <see cref="EndstopMecanicoXH"/>
/// de cabeça para baixo. Impressa deitada, com a face de trás (y = 0) na mesa: é uma chapa de Espessura com os
/// espaçadores do endstop para cima.
/// Referencial: o do suporte, recuado para a frente da parede: x = 0 no plano de simetria, y = 0 na face de trás
/// (que encosta na parede do suporte; a chapa cresce para −Y), z = 0 na base do suporte.
/// - Forma em T: em cima, uma faixa de LarguraTopo da base ao topo da parede (z = 0 a AlturaTopo), com os três furos
///   M3 da fixação (furos simples de DiametroFuroFixacao, sem rebaixo), nos insertos da parede: o do meio (x = 0,
///   z = ZParafusoTrava, M3 × 18, que também trava o suporte na conexão) e os dois de baixo (x = ±XFurosChapa,
///   z = ZFurosChapa, M3 × 8); embaixo, o braço de LarguraBraco, que desce até o endstop.
/// - Endstop: na frente do braço (componentes para −Y), com a alavanca para baixo. Dois furos M3 a
///   DistanciaFurosEndstop (o passo da placa do endstop), em x = ±DistanciaFurosEndstop / 2 e z = ZFurosEndstop,
///   com espaçadores de EspacadorEndstop na frente e a porca num sextavado na face de trás. Parafuso M3 × 16.
/// - Altura: o ponto de clique (a alavanca encostada no microswitch, AlavancaAcionada acima da origem do endstop)
///   fica DistanciaClique abaixo de ZTopo. ZTopo é onde o topo do hotend fica no suporte do hotend (o topo do corpo
///   dele) e DistanciaClique é a altura do hotend: o probe clica exatamente onde fica a ponta do bico.
/// O corpo é chanfrado (bevel) antes dos furos; as bocas ficam vivas.
/// </summary>
public sealed record ChapaEndstopProbe(
    double Espessura = 6,
    double LarguraTopo = 42,
    double AlturaTopo = 30,             // = altura da parede do suporte
    double LarguraBraco = 30,
    double XFurosChapa = 16,
    double ZFurosChapa = 7,
    double ZParafusoTrava = 15,
    double ZTopo = 10,                  // topo do hotend no suporte do hotend (o topo do corpo dele)
    double DistanciaClique = 80,        // de ZTopo ao ponto de clique: a altura do hotend
    double AlavancaAcionada = 15.5,     // da origem do endstop à alavanca encostada no microswitch (EndstopMecanicoXH.AlturaClique)
    double DistanciaFurosEndstop = 12,  // EndstopMecanicoXH.DistanciaFuros
    double EspacadorEndstop = 8,
    double DiametroEspacador = 6,       // cabe na margem de 2,6 da placa do endstop até a borda
    double DiametroFuroFixacao = 3.4,   // furos M3 da fixação no suporte, sem rebaixo
    double RaioChanfro = 1.0) : Part
{
    /// <summary>Altura (z local) do ponto de clique do endstop.</summary>
    public double ZClique => ZTopo - DistanciaClique;

    /// <summary>Altura (z local) dos furos do endstop: a origem dele, com a alavanca para baixo.</summary>
    public double ZFurosEndstop => ZClique + AlavancaAcionada;

    /// <summary>Origem do <see cref="EndstopMecanico"/> (meio entre os furos, na face de trás da placa), na ponta dos espaçadores.</summary>
    public Point3D OrigemEndstop => new(0, -Espessura - EspacadorEndstop, ZFurosEndstop);

    protected override IFeature Build()
    {
        // T: faixa de cima e braço, unidos e chanfrados de uma vez (sem sulco de chanfro na emenda). O braço desce até
        // o espaçador de baixo (meio diâmetro + 0,5 abaixo dos furos) e entra 1 mm na faixa.
        var faixa_topo = new BoxFeature(new Point3D(-LarguraTopo / 2.0, -Espessura, 0), LarguraTopo, Espessura, AlturaTopo) { Name = "faixa_topo" };
        var zFimBraco = ZFurosEndstop - DiametroEspacador / 2.0 - 0.5;
        var braco = new BoxFeature(new Point3D(-LarguraBraco / 2.0, -Espessura, zFimBraco), LarguraBraco, Espessura, -zFimBraco + 1) { Name = "braco" };
        var chapa = BooleanFeature.CreateUnion("chapa", faixa_topo, braco);
        var chapa_chanfrada = new FilletFeature("chapa_chanfrada", chapa, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };

        // Espaçadores na frente do braço, sob os furos da placa do endstop (entram 0,5 mm na chapa).
        var xFuroEndstop = DistanciaFurosEndstop / 2.0;
        var espacador_esq = new CylinderFeature(new Point3D(-xFuroEndstop, -Espessura - EspacadorEndstop, ZFurosEndstop), Vector3D.UnitY, DiametroEspacador / 2.0, EspacadorEndstop + 0.5) { Name = "espacador_esq" };
        var espacador_dir = new CylinderFeature(new Point3D(xFuroEndstop, -Espessura - EspacadorEndstop, ZFurosEndstop), Vector3D.UnitY, DiametroEspacador / 2.0, EspacadorEndstop + 0.5) { Name = "espacador_dir" };
        var corpo = BooleanFeature.CreateUnion("corpo", chapa_chanfrada, espacador_esq, espacador_dir);

        // Fixação no suporte: furos M3 simples (Ø3,4) atravessando a chapa, sem rebaixo; a cabeça apoia na frente.
        var fixacao_suporte_esq = FuroPassanteM3("fixacao_suporte_esq", -XFurosChapa, ZFurosChapa);
        var fixacao_suporte_dir = FuroPassanteM3("fixacao_suporte_dir", XFurosChapa, ZFurosChapa);
        var fixacao_suporte_meio = FuroPassanteM3("fixacao_suporte_meio", 0, ZParafusoTrava);

        // Parafusos do endstop: porca no sextavado da face de trás, atravessam chapa e espaçador.
        var fixacao_endstop_esq = new FuroSextavadoM3(new Point3D(-xFuroEndstop, 0, ZFurosEndstop), new Vector3D(0, -1, 0), Espessura + EspacadorEndstop).Instance("fixacao_endstop_esq");
        var fixacao_endstop_dir = new FuroSextavadoM3(new Point3D(xFuroEndstop, 0, ZFurosEndstop), new Vector3D(0, -1, 0), Espessura + EspacadorEndstop).Instance("fixacao_endstop_dir");

        return BooleanFeature.CreateDifference("chapa_endstop_probe", corpo,
            fixacao_suporte_meio, fixacao_suporte_esq, fixacao_suporte_dir, fixacao_endstop_esq, fixacao_endstop_dir);
    }

    /// <summary>Furo M3 passante (Ø3,4) em y, de 1 mm à frente da chapa a 1 mm atrás dela.</summary>
    private CylinderFeature FuroPassanteM3(string nome, double x, double z) =>
        new(new Point3D(x, -Espessura - 1, z), Vector3D.UnitY, DiametroFuroFixacao / 2.0, Espessura + 2) { Name = nome };
}
