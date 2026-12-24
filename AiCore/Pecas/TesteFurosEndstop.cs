/// <summary>
/// Peça de teste do passo dos furos do endstop do probe: uma plaquinha com só os dois furos, iguais aos da
/// <see cref="ChapaEndstopProbe"/> (M3 passante, Ø3,4), para encostar na placa do <see cref="EndstopMecanicoXH"/> e
/// conferir o espaçamento antes de imprimir a chapa.
/// Referencial: x = 0 no meio entre os furos, z = 0 na base (impressa deitada, nessa face).
/// </summary>
public sealed record TesteFurosEndstop(
    double DistanciaFuros = 12,
    double DiametroFuro = 3.4,
    double Largura = 22,
    double Profundidade = 8,
    double Espessura = 2.4,
    double RaioChanfro = 0.6) : Part
{
    protected override IFeature Build()
    {
        var placa = new BoxFeature(new Point3D(-Largura / 2.0, -Profundidade / 2.0, 0), Largura, Profundidade, Espessura) { Name = "placa" };
        var placa_chanfrada = new FilletFeature("placa_chanfrada", placa, RaioChanfro) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };
        var furo_esq = new CylinderFeature(new Point3D(-DistanciaFuros / 2.0, 0, -1), Vector3D.UnitZ, DiametroFuro / 2.0, Espessura + 2) { Name = "furo_esq" };
        var furo_dir = new CylinderFeature(new Point3D(DistanciaFuros / 2.0, 0, -1), Vector3D.UnitZ, DiametroFuro / 2.0, Espessura + 2) { Name = "furo_dir" };
        return BooleanFeature.CreateDifference("teste_furos_endstop", placa_chanfrada, furo_esq, furo_dir);
    }
}
