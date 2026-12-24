/// <summary>
/// Suporte impresso do probe, parte do rabo de andorinha: entra na mesma <see cref="ConexaoBlocoSuporteHotend"/> do
/// <see cref="SuporteHotendV6"/> (os dois se revezam nela: para usar o probe, sai o suporte do hotend e entra este) e
/// leva, parafusada na frente da parede, a <see cref="ChapaEndstopProbe"/> com o endstop. Impresso em pé (Z para cima),
/// como as outras peças do rabo.
/// Mesmo referencial do suporte do hotend: x = 0 no plano de simetria, y = 0 na face que encosta na conexão (o
/// suporte cresce para −Y, e só as garras passam para +Y), z = 0 na base das garras.
/// - Conexão rápida, igual à do hotend: a conexão é o macho e este suporte é a fêmea. Uma parede (Largura ×
///   EspessuraParede) e, atrás dela, de y = 0 a ProfundidadeRabo, um bloco de garras da largura toda, com o
///   rasgo_rabo (o trapézio da conexão, LarguraRabo na face y = 0, laterais fechando AnguloRabo graus, mais
///   FolgaRabo por lado), aberto embaixo e em cima. Parede e garras sobem até AlturaParede, o topo da conexão: as
///   cabeças dos parafusos do bloco ficam embutidas nela e a parede passa por cima. O suporte entra POR CIMA e
///   assenta as garras na aba de apoio da conexão, logo abaixo de z = 0.
/// - Três furos passantes de DiametroInserto em Y, para insertos M3 de calor postos pela frente da parede: o do
///   meio (x = 0, z = ZParafusoTrava) e os dois de baixo (x = ±XFurosChapa, z = ZFurosChapa). Os três prendem a
///   chapa; o do meio também é a trava: o parafuso dele atravessa o inserto e rosqueia na porca da conexão
///   (M3 × 18; um M3 × 20 passaria da conexão e bateria no carrinho). Os de baixo levam M3 × 8, que para dentro
///   da parede (atrás deles está a conexão).
/// O corpo é chanfrado (bevel) antes dos furos; as bocas ficam vivas.
/// </summary>
public sealed record SuporteProbe(
    double Largura = 50,                // parede e garras
    double LarguraRabo = 35.5,          // largura da conexão na face do suporte (a larga do rabo), sem folga
    double ProfundidadeRabo = 10.0,     // espessura da conexão
    double AnguloRabo = 15.0,
    double FolgaRabo = 0.2,             // por lado
    double AlturaParede = 30,           // = altura da conexão
    double EspessuraParede = 6.0,
    double ZParafusoTrava = 15.0,
    double XFurosChapa = 16,
    double ZFurosChapa = 7,
    double DiametroInserto = 4,
    double RaioChanfro = 1.0) : Part
{
    protected override IFeature Build()
    {
        // Parede e garras numa caixa só (da frente da parede ao fim das garras), chanfrada de uma vez.
        var parede_garras = new BoxFeature(new Point3D(-Largura / 2.0, -EspessuraParede, 0), Largura, EspessuraParede + ProfundidadeRabo, AlturaParede) { Name = "parede_garras" };
        var corpo = new FilletFeature("corpo", parede_garras, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };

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

        // Furos para inserto, passantes: da frente da parede (1 mm fora) até 1 mm dentro do rasgo.
        var furo_inserto_meio = new CylinderFeature(new Point3D(0, -EspessuraParede - 1, ZParafusoTrava), Vector3D.UnitY, DiametroInserto / 2.0, EspessuraParede + 2) { Name = "furo_inserto_meio", IsTransientTool = true };
        var furo_inserto_esq = new CylinderFeature(new Point3D(-XFurosChapa, -EspessuraParede - 1, ZFurosChapa), Vector3D.UnitY, DiametroInserto / 2.0, EspessuraParede + 2) { Name = "furo_inserto_esq", IsTransientTool = true };
        var furo_inserto_dir = new CylinderFeature(new Point3D(XFurosChapa, -EspessuraParede - 1, ZFurosChapa), Vector3D.UnitY, DiametroInserto / 2.0, EspessuraParede + 2) { Name = "furo_inserto_dir", IsTransientTool = true };

        return BooleanFeature.CreateDifference("suporte_probe", corpo, rasgo_rabo, furo_inserto_meio, furo_inserto_esq, furo_inserto_dir);
    }
}
