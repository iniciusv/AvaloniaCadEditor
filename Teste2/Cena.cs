Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 90)));
var extrusao2020_copia1 = Add(new Extrusao2020(), at: Placement.At(0, 0, 0).Then(Placement.RotationAbout(new Point3D(20, 0, 0), Vector3D.UnitX, 180)).Then(Placement.Translate(new Vector3D(60, 180, 70))), name: "extrusao2020_copia1");
Add(new BlocoFixacaoPontaM3(), at: Placement.At(0, 0, 0));
var box_812b = new BoxFeature(baseCorner: new Point3D(20, -40, 10), width: 20, length: 20, height: 40)
{
    Name = "box_812b"
};
AddFeature(box_812b);
var cylinder_fa60 = new CylinderFeature(globalBaseCenter: new Point3D(40, -30, 45), globalDirection: new Vector3D(1, 0, 0), radius: 1.7, height: -21)
{
    Name = "cylinder_fa60"
};
AddFeature(cylinder_fa60);
var cylinder_c221 = new CylinderFeature(globalBaseCenter: new Point3D(40, -35, 30), globalDirection: new Vector3D(1, 0, 0), radius: 1.7, height: -21)
{
    Name = "cylinder_c221"
};
AddFeature(cylinder_c221);
var cylinder_1821 = new CylinderFeature(globalBaseCenter: new Point3D(40, -25, 30), globalDirection: new Vector3D(1, 0, 0), radius: 1.7, height: -21)
{
    Name = "cylinder_1821"
};
AddFeature(cylinder_1821);
var cylinder_d2a0 = new CylinderFeature(globalBaseCenter: new Point3D(40, -30, 15), globalDirection: new Vector3D(1, 0, 0), radius: 1.7, height: -21)
{
    Name = "cylinder_d2a0"
};
AddFeature(cylinder_d2a0);
var boolOp_c109 = new BooleanFeature(name: "boolOp_c109", operation: BooleanOperationType.Subtract, baseFeature: box_812b, toolFeatures: new IFeature[] { cylinder_d2a0 });
AddFeature(boolOp_c109);
