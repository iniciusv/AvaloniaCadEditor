/// <summary>
/// Placa vertical que liga o <see cref="BlocoFixacaoMgn9"/> (em cima) ao <see cref="SuporteHotendV6"/>
/// (embaixo, Desnivel mm abaixo do bloco). Encosta com a face y = 0 na face traseira do bloco; a face
/// y = −Espessura fica virada para o suporte, que encosta nela.
/// Mesmo referencial do suporte: x = 0 no plano de simetria, y = 0 na face do bloco (a peça cresce
/// em −Y, para o lado do hotend), z = 0 na base do suporte.
/// - A peça inteira (z = 0 a Altura) é o MACHO do rabo de andorinha: o corte em XY é um trapézio, com
///   Largura na face do suporte (y = −Espessura) e as laterais fechando AnguloRabo graus (em relação a Y)
///   até a face do bloco, onde fica com LarguraFaceBloco. As garras do suporte abraçam as laterais.
/// - aba_apoio: o suporte entra POR CIMA, desce pelo rabo e assenta as garras nesta aba, embaixo da peça
///   (z = −EspessuraApoio a 0, largura LarguraApoio, espessura toda): ela é o batente, e o peso do hotend
///   mantém o suporte assentado. LarguraApoio = largura das garras do suporte (a largura toda dele).
/// - furo_bloco_central/esq/dir: os mesmos 3 furos M3 do bloco (x = 0 e ±DistanciaFurosLateraisX, na
///   meia-altura dele), passantes em Y. O parafuso entra pela face do lado do suporte e rosqueia nas
///   porcas traseiras do bloco; a cabeça (cilíndrica, Ø5,5 × 3) fica embutida num rebaixo, para a parede
///   do suporte passar por ela na descida.
/// - furo_trava: parafuso M3 × 16 que trava o suporte. Entra pela frente da parede do suporte e rosqueia
///   numa porca no alojamento aberto na face do bloco (y = 0), abaixo do bloco. O aperto puxa a face de
///   trás do suporte contra a face desta peça.
/// A peça é impressa deitada, com a face do bloco (y = 0) na mesa: as laterais abrem AnguloRabo graus da
/// vertical (sem suporte).
/// O CORPO BRUTO recebe o chanfro (bevel) de RaioChanfro mm antes dos furos, como na
/// <see cref="ChapaFurosBelt"/>: as bocas dos furos ficam vivas.
/// </summary>
public sealed record ConexaoBlocoSuporteHotend(
    double Largura = 35.5,              // na face do suporte (a larga do rabo)
    double Espessura = 10.0,
    double Desnivel = 20.0,             // da base do bloco à base do suporte
    double AlturaBloco = 10.0,
    double AnguloRabo = 15.0,           // de cada lateral, em relação a Y
    double EspessuraApoio = 3.0,        // altura da aba de apoio, abaixo de z = 0
    double FolgaRabo = 0.2,             // do rasgo do suporte, por lado
    double LarguraApoio = 50.0,         // da aba = das garras do suporte
    double DistanciaFurosLateraisX = 10.0,
    double DiametroFuroM3 = 3.2,
    double ZParafusoTrava = 15.0,
    double LarguraPorca = 5.83,
    double EspessuraPorca = 3.0,
    double RaioChanfro = 1.0) : Part
{
    public double Altura => Desnivel + AlturaBloco;

    /// <summary>Largura na face do bloco (y = 0), a estreita do rabo.</summary>
    public double LarguraFaceBloco => Largura - 2.0 * Espessura * System.Math.Tan(AnguloRabo * System.Math.PI / 180.0);

    /// <summary>Altura (z local) do ponto mais baixo das cabeças dos parafusos do bloco (Ø5,5) na face do suporte: a parede do suporte tem de parar abaixo dela.</summary>
    public double ZCabecasParafusosBloco => Desnivel + AlturaBloco / 2.0 - 2.75;

    protected override IFeature Build()
    {
        // Corpo: trapézio em XY extrudado em Z, de 1 mm dentro da aba até o topo do bloco.
        var perfil_corpo = new[]
        {
            new Point3D(-Largura / 2.0, -Espessura, 0),
            new Point3D(Largura / 2.0, -Espessura, 0),
            new Point3D(LarguraFaceBloco / 2.0, 0, 0),
            new Point3D(-LarguraFaceBloco / 2.0, 0, 0)
        };
        var plano_corpo = new WorkPlane(origin: new Point3D(0, 0, -1), normal: Vector3D.UnitZ, xAxis: Vector3D.UnitX);
        var corpo = new PrismFeature(perfil_corpo, Altura + 1, plano_corpo) { Name = "corpo" };
        var aba_apoio = new BoxFeature(new Point3D(-LarguraApoio / 2.0, -Espessura, -EspessuraApoio), LarguraApoio, Espessura, EspessuraApoio) { Name = "aba_apoio" };
        IFeature corpoFinal;
        if (RaioChanfro > 0.001)
        {
            var corpo_chanfrado = new FilletFeature(name: "corpo_chanfrado", baseFeature: corpo, radius: RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };
            var aba_apoio_chanfrada = new FilletFeature(name: "aba_apoio_chanfrada", baseFeature: aba_apoio, radius: RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };
            var corpo_com_aba_chanfrado = BooleanFeature.CreateUnion("corpo_com_aba_chanfrado", corpo_chanfrado, aba_apoio_chanfrada);
            corpoFinal = corpo_com_aba_chanfrado;
        }
        else
        {
            var corpo_com_aba = BooleanFeature.CreateUnion("corpo_com_aba", corpo, aba_apoio);
            corpoFinal = corpo_com_aba;
        }

        var xEsq = -DistanciaFurosLateraisX;
        var xDir = DistanciaFurosLateraisX;

        // Furos do bloco: passantes, na meia-altura do bloco, com rebaixo para a cabeça na face do suporte.
        var zFurosBloco = Desnivel + AlturaBloco / 2.0;
        var furo_bloco_central = (FuroRebaixado.M3 with { Face = new Point3D(0, -Espessura, zFurosBloco), Direcao = Vector3D.UnitY, Profundidade = Espessura }).Instance("furo_bloco_central");
        var furo_bloco_esq = (FuroRebaixado.M3 with { Face = new Point3D(xEsq, -Espessura, zFurosBloco), Direcao = Vector3D.UnitY, Profundidade = Espessura }).Instance("furo_bloco_esq");
        var furo_bloco_dir = (FuroRebaixado.M3 with { Face = new Point3D(xDir, -Espessura, zFurosBloco), Direcao = Vector3D.UnitY, Profundidade = Espessura }).Instance("furo_bloco_dir");

        // Trava: furo M3 em Y com a porca num alojamento de EspessuraPorca aberto na face do bloco.
        var furo_trava = new FuroPorca(new Point3D(0, 1, ZParafusoTrava), new Vector3D(0, -1, 0), 0,
            Insercao: InsercaoPorca.Axial, FolgaAntes: 0, FolgaDepois: Espessura + 2 - (EspessuraPorca + 1), EspessuraAlojamento: EspessuraPorca + 1,
            DiametroFuro: DiametroFuroM3, LarguraPorca: LarguraPorca).Instance("furo_trava");

        var conexao_bloco_suporte_hotend = BooleanFeature.CreateDifference("conexao_bloco_suporte_hotend", corpoFinal,
            furo_bloco_central, furo_bloco_esq, furo_bloco_dir, furo_trava);

        return conexao_bloco_suporte_hotend;
    }
}
