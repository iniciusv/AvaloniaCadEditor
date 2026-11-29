/// <summary>
/// Suporte impresso (ABS) na ponta da extrusão 2020 sob o trilho Y, onde a correia Y volta: um bloco
/// preso na lateral da extrusão e uma parede em pé na ponta, com um rasgo vertical para o
/// <see cref="SuporteRolamentosCorreiaY"/>.
/// <para>
/// Origem (0, 0, 0) na aresta de baixo da face externa da extrusão, na ponta dela: x = 0 na face externa,
/// y = 0 na face da ponta (a extrusão fica em y &lt;= 0), z = 0 na base da extrusão. A peça sai para −X
/// (lado A); com Espelhado, para +X (lado B).
/// </para>
/// - bloco: Largura × 25 (Y) × 20 (Z), ao lado da extrusão, preso por 2 M3 com rebaixo no canal lateral;
///   o rebaixo ocupa o que sobra da Largura além de ComprimentoSemRebaixo.
/// - parede: 6 mm de espessura, rente à ponta, de AlturaParede acima do bloco.
/// - rasgo: na parede, a PosicaoRasgo da face da extrusão, do furo em ZPrimeiroFuro ao furo em ZUltimoFuro.
/// </summary>
public sealed record SuporteRetornoCorreiaY(
    double AlturaParede = 35,        // acima do bloco
    double ZPrimeiroFuro = 42,       // centro do furo de baixo do rasgo, da base da peça
    double ZUltimoFuro = 50,         // centro do furo de cima do rasgo, da base da peça
    double PosicaoRasgo = 18.5,        // da face da extrusão ao centro do rasgo
    double Largura = 25.0,
    double DiametroFuro = 3.4,         // M3 (rasgo e furos do bloco)
    double DiametroRebaixo = 6.5,      // cabeça do M3 com folga
    double ComprimentoSemRebaixo = 16.0, // trecho do furo do bloco só com DiametroFuro, junto à extrusão
    bool Espelhado = false) : Part
{
    /// <summary>Espessura da parede (Y). A cena usa para posicionar o suporte dos rolamentos.</summary>
    public double EspessuraParede => 6.0;

    protected override IFeature Build()
    {
        // A peça vai para −X no lado A e para +X no lado B.
        var x0 = Espelhado ? 0.0 : -Largura;
        var xRasgo = Espelhado ? PosicaoRasgo : -PosicaoRasgo;
        var xFora = Espelhado ? Largura : -Largura;
        var paraExtrusao = new Vector3D(Espelhado ? -1 : 1, 0, 0);
        var raio = DiametroFuro / 2.0;

        var bloco = new BoxFeature(new Point3D(x0, -25.0, 0), Largura, 25.0, 20.0) { Name = "bloco" };
        var parede = new BoxFeature(new Point3D(x0, -EspessuraParede, 20.0), Largura, EspessuraParede, AlturaParede) { Name = "parede" };
        var corpo_bruto = BooleanFeature.CreateUnion("corpo_bruto", bloco, parede);
        var corpo = new FilletFeature("corpo", corpo_bruto, 1.0) { Mode = FilletMode.Bevel, ApplyToAllEdges = true };

        // Furos do bloco: entram pela face de fora, no meio da altura do canal da extrusão.
        var furo_bloco_1 = new FuroRebaixado(new Point3D(xFora, -6.25, 10.0), paraExtrusao, Largura, DiametroFuro, DiametroRebaixo, Largura - ComprimentoSemRebaixo).Instance("furo_bloco_1");
        var furo_bloco_2 = new FuroRebaixado(new Point3D(xFora, -18.75, 10.0), paraExtrusao, Largura, DiametroFuro, DiametroRebaixo, Largura - ComprimentoSemRebaixo).Instance("furo_bloco_2");

        // Rasgo: os dois furos das pontas e a faixa entre eles, atravessando a parede.
        var furo_rasgo_inferior = new CylinderFeature(new Point3D(xRasgo, -EspessuraParede - 1.0, ZPrimeiroFuro), Vector3D.UnitY, raio, EspessuraParede + 2.0) { Name = "furo_rasgo_inferior", IsTransientTool = true };
        var furo_rasgo_superior = new CylinderFeature(new Point3D(xRasgo, -EspessuraParede - 1.0, ZUltimoFuro), Vector3D.UnitY, raio, EspessuraParede + 2.0) { Name = "furo_rasgo_superior", IsTransientTool = true };
        var faixa_rasgo = new BoxFeature(new Point3D(xRasgo - raio, -EspessuraParede - 1.0, ZPrimeiroFuro), DiametroFuro, EspessuraParede + 2.0, ZUltimoFuro - ZPrimeiroFuro) { Name = "faixa_rasgo", IsTransientTool = true };

        return BooleanFeature.CreateDifference("suporte_retorno_correia_y", corpo,
            furo_bloco_1, furo_bloco_2,
            faixa_rasgo, furo_rasgo_superior, furo_rasgo_inferior);
    }
}
