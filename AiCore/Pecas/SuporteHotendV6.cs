/// <summary>
/// Suporte frontal impresso do Hotend V6, preso à <see cref="ConexaoBlocoSuporteHotend"/> por rabo de andorinha.
/// A face de trás da parede (Y = 0 na coordenada local) encosta na conexão; o suporte cresce para −Y, e só as
/// garras do rabo passam para +Y.
/// - Na frente, aloja o colar cilíndrico superior do Hotend V6 (Ø16 × 10) a DistanciaYHotend da face de trás.
/// - Conexão rápida: a conexão inteira é o macho do rabo de andorinha e este suporte é a fêmea. Uma parede
///   (Largura × EspessuraParede, a largura toda do corpo) sobe da traseira do corpo até AlturaParede, abaixo das cabeças dos
///   parafusos do bloco; atrás dela, de y = 0 a ProfundidadeRabo, um bloco de garras também da largura toda, com o rasgo_rabo: o
///   trapézio da conexão (LarguraRabo na face y = 0, laterais fechando AnguloRabo graus) mais FolgaRabo por
///   lado, aberto embaixo e em cima. O suporte entra POR CIMA: desce pela conexão até as garras assentarem
///   na aba de apoio dela, que fica logo abaixo de z = 0. Cada garra vai do rasgo até a lateral do corpo.
///   furo_trava (x = 0, z = ZParafusoTrava) atravessa a parede, com a porca no meio da espessura dela e o
///   canal aberto no topo: o M3 entra pela frente da parede, rosqueia nessa porca e segue para a conexão.
/// - Furos verticais do motor (x = ±DistanciaFurosMotorX / 2, na linha do hotend), com porca embaixo.
/// - Três furos M3 em Y na meia altura, passantes: furo_central (x = 0) e furo_frontal_esq/dir
///   (x = ±DistanciaFuroFrontalX), cada um com a porca num canal da parede frontal, aberto em cima.
/// Corpo e parede são chanfrados (bevel) antes dos furos; as bocas ficam vivas.
/// </summary>
public sealed record SuporteHotendV6(
    double Altura = 10,
    double Largura = 50,
    double DistanciaYHotend = 13.0,
    double DiametroColar = 16.2,
    double EspessuraParedeFrontal = 7.0,
    double DiametroFuroM3 = 3.2,
    double DistanciaFurosMotorX = 43.0,
    double DiametroFuroMotor = 3.2,
    double DistanciaFuroFrontalX = 16.0,
    double RaioChanfro = 1.0,
    double LarguraPorca = 5.83,
    double EspessuraPorca = 3.0,
    double AfastamentoPorcaFrontal = 3.0,
    double LarguraRabo = 35.5,          // largura da conexão na face do suporte (a larga do rabo), sem folga
    double ProfundidadeRabo = 10.0,     // espessura da conexão
    double AnguloRabo = 15.0,
    double FolgaRabo = 0.2,             // por lado
    double ZParafusoTrava = 15.0,
    double EspessuraParede = 6.0,
    double AlturaParede = 21.0) : Part
{
    public double ComprimentoTotal => DistanciaYHotend + DiametroColar / 2.0 + EspessuraParedeFrontal;

    /// <summary>Largura da parede e do bloco de garras: a largura toda do corpo.</summary>
    public double LarguraGarras => Largura;

    protected override IFeature Build()
    {
        var comprimentoTotal = ComprimentoTotal;
        var zCentro = Altura / 2.0;

        // Corpo e parede de trás com as garras, chanfrados separados e unidos. A parede e o bloco das garras são
        // UMA caixa só (da frente da parede, y = −EspessuraParede, até o fim das garras, y = ProfundidadeRabo),
        // chanfrada de uma vez: dois sólidos chanfrados à parte deixariam um sulco de chanfro na emenda. A caixa vai
        // de z = 0, rente à base do corpo, e cobre a aresta de trás dele.
        var corpo_base = new BoxFeature(new Point3D(-Largura / 2.0, -comprimentoTotal, 0), Largura, comprimentoTotal, Altura) { Name = "corpo_base" };
        var corpo_chanfrado = new FilletFeature("corpo_chanfrado", corpo_base, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };
        var larguraGarras = LarguraGarras;
        var parede_garras = new BoxFeature(new Point3D(-larguraGarras / 2.0, -EspessuraParede, 0), larguraGarras, EspessuraParede + ProfundidadeRabo, AlturaParede) { Name = "parede_garras" };
        var parede_garras_chanfrada = new FilletFeature("parede_garras_chanfrada", parede_garras, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };
        var corpo = BooleanFeature.CreateUnion("corpo", corpo_chanfrado, parede_garras_chanfrada);

        // Rasgo fêmea: o trapézio da conexão com FolgaRabo por lado, da face da parede (y = 0) até passar 1 mm
        // do fim das garras, e 1 mm além da base e do topo (aberto nas duas pontas).
        var tangenteRabo = System.Math.Tan(AnguloRabo * System.Math.PI / 180.0);
        var meiaLarga = LarguraRabo / 2.0 + FolgaRabo;
        var meiaEstreita = LarguraRabo / 2.0 - ProfundidadeRabo * tangenteRabo + FolgaRabo;
        var perfil_rasgo = new[]
        {
            new Point3D(-meiaLarga, 0, 0),
            new Point3D(meiaLarga, 0, 0),
            new Point3D(meiaEstreita, ProfundidadeRabo, 0),
            new Point3D(meiaEstreita, ProfundidadeRabo + 1, 0),
            new Point3D(-meiaEstreita, ProfundidadeRabo + 1, 0),
            new Point3D(-meiaEstreita, ProfundidadeRabo, 0)
        };
        var plano_rasgo = new WorkPlane(origin: new Point3D(0, 0, -1), normal: Vector3D.UnitZ, xAxis: Vector3D.UnitX);
        var rasgo_rabo = new PrismFeature(perfil_rasgo, AlturaParede + 2, plano_rasgo) { Name = "rasgo_rabo", IsTransientTool = true };

        // 1. Alojamento do colar do Hotend V6.
        var alojamento_colar_hotend = new CylinderFeature(new Point3D(0, -DistanciaYHotend, -1), Vector3D.UnitZ, DiametroColar / 2.0, Altura + 2) { Name = "alojamento_colar_hotend", IsTransientTool = true };

        // 2. Furos verticais do motor, na linha X do hotend, com porca na base (aberta para baixo, vértice em Y).
        var furo_motor_esq = new FuroPorca(new Point3D(-DistanciaFurosMotorX / 2.0, -DistanciaYHotend, -1), Vector3D.UnitZ, 0,
            Insercao: InsercaoPorca.Axial, FolgaAntes: 0, FolgaDepois: Altura + 2 - (EspessuraPorca + 1), EspessuraAlojamento: EspessuraPorca + 1,
            DiametroFuro: DiametroFuroMotor, LarguraPorca: LarguraPorca).Instance("furo_motor_esq");
        var furo_motor_dir = new FuroPorca(new Point3D(DistanciaFurosMotorX / 2.0, -DistanciaYHotend, -1), Vector3D.UnitZ, 0,
            Insercao: InsercaoPorca.Axial, FolgaAntes: 0, FolgaDepois: Altura + 2 - (EspessuraPorca + 1), EspessuraAlojamento: EspessuraPorca + 1,
            DiametroFuro: DiametroFuroMotor, LarguraPorca: LarguraPorca).Instance("furo_motor_dir");

        // 3. Furo central em Y, passante, com a porca na parede frontal (AfastamentoPorcaFrontal da face) e canal até o topo.
        var furo_central = new FuroPorca(new Point3D(0, -comprimentoTotal - 1, zCentro), Vector3D.UnitY, 1 + AfastamentoPorcaFrontal,
            Insercao: InsercaoPorca.Lateral, EixoHexagono: Vector3D.UnitZ, ComprimentoCanal: Altura - zCentro + 1,
            FolgaAntes: 1 + AfastamentoPorcaFrontal, FolgaDepois: comprimentoTotal + 2 - (1 + AfastamentoPorcaFrontal) - EspessuraPorca,
            EspessuraAlojamento: EspessuraPorca, DiametroFuro: DiametroFuroM3, LarguraPorca: LarguraPorca).Instance("furo_central");

        // 4. Furos frontais em Y, simétricos, iguais ao central: porca na parede frontal com canal até o topo.
        var furo_frontal_dir = new FuroPorca(new Point3D(DistanciaFuroFrontalX, -comprimentoTotal - 1, zCentro), Vector3D.UnitY, 1 + AfastamentoPorcaFrontal,
            Insercao: InsercaoPorca.Lateral, EixoHexagono: Vector3D.UnitZ, ComprimentoCanal: Altura - zCentro + 1,
            FolgaAntes: 1 + AfastamentoPorcaFrontal, FolgaDepois: comprimentoTotal + 2 - (1 + AfastamentoPorcaFrontal) - EspessuraPorca,
            EspessuraAlojamento: EspessuraPorca, DiametroFuro: DiametroFuroM3, LarguraPorca: LarguraPorca).Instance("furo_frontal_dir");
        var furo_frontal_esq = new FuroPorca(new Point3D(-DistanciaFuroFrontalX, -comprimentoTotal - 1, zCentro), Vector3D.UnitY, 1 + AfastamentoPorcaFrontal,
            Insercao: InsercaoPorca.Lateral, EixoHexagono: Vector3D.UnitZ, ComprimentoCanal: Altura - zCentro + 1,
            FolgaAntes: 1 + AfastamentoPorcaFrontal, FolgaDepois: comprimentoTotal + 2 - (1 + AfastamentoPorcaFrontal) - EspessuraPorca,
            EspessuraAlojamento: EspessuraPorca, DiametroFuro: DiametroFuroM3, LarguraPorca: LarguraPorca).Instance("furo_frontal_esq");

        // 5. Trava: furo M3 em Y, da frente da parede (1 mm fora) até 2 mm dentro do rasgo, com a porca no meio
        //    da espessura da parede e o canal aberto no topo dela.
        var paredeAntesPorcaTrava = (EspessuraParede - EspessuraPorca) / 2.0;
        var furo_trava = new FuroPorca(new Point3D(0, -EspessuraParede - 1, ZParafusoTrava), Vector3D.UnitY, 1 + paredeAntesPorcaTrava,
            Insercao: InsercaoPorca.Lateral, EixoHexagono: Vector3D.UnitZ, ComprimentoCanal: AlturaParede - ZParafusoTrava + 1,
            FolgaAntes: 1 + paredeAntesPorcaTrava, FolgaDepois: paredeAntesPorcaTrava + 2,
            EspessuraAlojamento: EspessuraPorca, DiametroFuro: DiametroFuroM3, LarguraPorca: LarguraPorca).Instance("furo_trava");

        return BooleanFeature.CreateDifference("suporte_hotend_v6", corpo,
            alojamento_colar_hotend, furo_motor_esq, furo_motor_dir, furo_central, furo_frontal_esq, furo_frontal_dir,
            rasgo_rabo, furo_trava);
    }
}
