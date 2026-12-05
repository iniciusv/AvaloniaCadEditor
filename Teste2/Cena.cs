Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 90)));
var extrusao2020_copia1 = Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 180)).Then(Placement.Translate(new Vector3D(60, 180, 60))), name: "extrusao2020_copia1");
Add(new BlocoFixacaoPontaM3(), at: Placement.At(0, 0, 0));
Add(new BlocoFixacaoLosangoM3(), at: Placement.At(20, -20, 10), name: "bloco_fixacao_losango");
Add(new BracoFixacaoM3(), at: Placement.At(40, -20, 20), name: "braco_fixacao");
