Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 90)));
var extrusao2020_copia1 = Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 180)).Then(Placement.Translate(new Vector3D(60, 180, 60))), name: "extrusao2020_copia1");
Add(new BlocoFixacaoPontaM3(), at: Placement.At(0, 0, 0));
Add(new BlocoFixacaoLosangoM3(), at: Placement.At(20, -20, 10), name: "bloco_fixacao_losango");
Add(new BracoFixacaoM3(), at: Placement.At(40, -20, 20), name: "braco_fixacao");
// Segundo bloco losango e braço, 50 mm acima dos primeiros.
Add(new BlocoFixacaoLosangoM3(), at: Placement.At(20, -20, 60), name: "bloco_fixacao_losango_cima");
Add(new BracoFixacaoM3(), at: Placement.At(40, -20, 70), name: "braco_fixacao_cima");
// Endstop com a alavanca para cima, girado 90° em Z, em cima do braço de cima: o suporte em L invertido
// apoia no topo do braço (z = 90) e o parafuso vertical do braço (x 70, y -10) prende a base.
var adaptador_endstop = Add(new AdaptadorEndstop(), at: Placement.At(80, -20, 90, rotationZDegrees: 90), name: "adaptador_endstop");
var endstop = Add(new EndstopMecanico(), at: Placement.At(66, 3, 102, rotationZDegrees: 90), name: "endstop");
// Versão parafusada direto na extrusão vertical: uma chapa em L invertido na face x = 20, com o meio do endstop no canal (y = -10),
// acima do braço de cima. Segundo endstop de frente, paralelo à face: origem no meio dos furos (y = -10),
// atrás dos espaçadores (x = 20 + 6 + 8), 4 abaixo do topo da chapa (110 + 43 - 4).
var adaptador_endstop_extrusao = Add(new AdaptadorEndstopExtrusao(), at: Placement.At(20, -25, 110), name: "adaptador_endstop_extrusao");
var endstop_extrusao = Add(new EndstopMecanico(), at: Placement.At(34, -10, 149), name: "endstop_extrusao");
