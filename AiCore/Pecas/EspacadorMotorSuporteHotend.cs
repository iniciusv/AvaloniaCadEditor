/// <summary>
/// Espaçador entre o <see cref="SuporteHotendV6"/> e o motor da extrusora (HGX-Lite): uma chapa de Espessura
/// sobre o corpo do suporte, que levanta a extrusora para ela passar por cima de uma peça que interfere no encaixe.
/// Referencial: o do suporte, subido para o topo dele: x = 0 no plano de simetria, y = 0 na face de trás da parede
/// do suporte (a chapa fica toda em −Y, na frente da parede), z = 0 no topo do suporte (a base da chapa).
/// - Contorno: a planta do corpo do suporte na frente da parede, de y = −ComprimentoTotal até FolgaParede antes da
///   face da frente da parede (a parede sobe acima do corpo, então a chapa não passa sobre ela).
/// - Furos do motor: os mesmos dois furos verticais do suporte (x = ±DistanciaFurosMotorX / 2, y = −DistanciaYHotend),
///   simples e passantes, de DiametroFuroMotor; as porcas continuam embaixo do suporte, e o parafuso atravessa os dois.
/// - Furo do meio: no lugar do alojamento do colar do hotend, coaxial com ele, de DiametroFuroCentral. Ele chega
///   perto da parede, então abre para trás num rasgo da largura dele: a chapa vira um garfo em U, em vez de deixar
///   uma casca fina que não imprime.
/// O corpo é chanfrado (bevel) antes dos furos; as bocas ficam vivas.
/// </summary>
public sealed record EspacadorMotorSuporteHotend(
    double Espessura = 6,
    double Largura = 50,
    double ComprimentoTotal = 31.1,     // do suporte: da face de trás da parede até a frente do corpo
    double EspessuraParede = 6,         // do suporte
    double FolgaParede = 0.3,
    double DistanciaYHotend = 16,       // do suporte: eixo do hotend
    double DistanciaFurosMotorX = 43,
    double DiametroFuroMotor = 3.2,
    double DiametroFuroCentral = 18,
    double RaioChanfro = 1.0) : Part
{
    protected override IFeature Build()
    {
        var yTras = -EspessuraParede - FolgaParede;
        var chapa = new BoxFeature(new Point3D(-Largura / 2.0, -ComprimentoTotal, 0), Largura, ComprimentoTotal + yTras, Espessura) { Name = "chapa" };
        var chapa_chanfrada = new FilletFeature("chapa_chanfrada", chapa, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };

        // Furo do meio, coaxial com o colar do hotend, e o rasgo dele até a borda de trás.
        var furo_central = new CylinderFeature(new Point3D(0, -DistanciaYHotend, -1), Vector3D.UnitZ, DiametroFuroCentral / 2.0, Espessura + 2) { Name = "furo_central" };
        var rasgo_central = new BoxFeature(new Point3D(-DiametroFuroCentral / 2.0, -DistanciaYHotend, -1), DiametroFuroCentral, DistanciaYHotend + yTras + 1, Espessura + 2) { Name = "rasgo_central" };

        // Furos do motor, simples e passantes.
        var furo_motor_esq = new CylinderFeature(new Point3D(-DistanciaFurosMotorX / 2.0, -DistanciaYHotend, -1), Vector3D.UnitZ, DiametroFuroMotor / 2.0, Espessura + 2) { Name = "furo_motor_esq" };
        var furo_motor_dir = new CylinderFeature(new Point3D(DistanciaFurosMotorX / 2.0, -DistanciaYHotend, -1), Vector3D.UnitZ, DiametroFuroMotor / 2.0, Espessura + 2) { Name = "furo_motor_dir" };

        return BooleanFeature.CreateDifference("espacador_motor_suporte_hotend", chapa_chanfrada,
            furo_central, rasgo_central, furo_motor_esq, furo_motor_dir);
    }
}
