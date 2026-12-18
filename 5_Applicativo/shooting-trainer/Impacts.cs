using System.Collections.Generic;
using Godot;

// Segni d'impatto sulle superfici del poligono (muri, pavimento, bancone) (REQ-012).
// Il nodo "Impatti" sta nel Mondo, nel gruppo "impacts": Weapon e GameManager lo trovano da lì.
public partial class Impacts : Node3D
{
    private const int MaxHoles = 100;                         // oltre, sparisce il foro più vecchio
    private readonly Queue<Node3D> _holes = new();
    private static CylinderMesh _holeMesh;
    private static SphereMesh _dustMesh;
    private static Shader _holeShader;

    public static void Add(Node from, Vector3 point, Vector3 normal, bool hole = true, Node collider = null, int shapeIndex = 0) =>
        (from.GetTree().GetFirstNodeInGroup("impacts") as Impacts)?.AddImpactOn(point, normal, hole, collider, shapeIndex);

    public static void Clear(Node from) =>
        (from.GetTree().GetFirstNodeInGroup("impacts") as Impacts)?.ClearAll();

    // Versione semplice (senza ritaglio), usata anche dagli script di prova.
    public void AddImpact(Vector3 point, Vector3 normal, bool hole) => AddImpactOn(point, normal, hole, null, 0);

    // Foro scuro appoggiato alla superficie (orientato con la normale) e piccolo sbuffo di polvere.
    // Sui tubi sottili (ringhiere) il foro piatto sporgerebbe: lì solo la polvere.
    // Se la superficie colpita è un box, lo shader taglia la parte del foro che esce dal bordo.
    public void AddImpactOn(Vector3 point, Vector3 normal, bool hole, Node collider, int shapeIndex)
    {
        if (!hole)
        {
            SpawnDust(point, normal);
            return;
        }

        _holeMesh ??= new CylinderMesh
        {
            TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.001f, RadialSegments = 14, Rings = 1
        };
        _holeShader ??= new Shader { Code = HoleShaderCode };

        var material = new ShaderMaterial { Shader = _holeShader };
        material.SetShaderParameter("ritaglia", false);
        if (collider is CollisionObject3D body && GetBox(body, shapeIndex) is (Transform3D boxTransform, Vector3 half))
        {
            material.SetShaderParameter("ritaglia", true);
            material.SetShaderParameter("box_inverso", new Projection(boxTransform.AffineInverse()));
            material.SetShaderParameter("meta_box", half);
            material.SetShaderParameter("normale_box", (boxTransform.Basis.Inverse() * normal).Normalized());
        }

        var mark = new MeshInstance3D { Mesh = _holeMesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mark);
        mark.GlobalTransform = new Transform3D(BasisFromNormal(normal), point + normal * 0.0035f);   // 3,5 mm: aderente ma sopra strisce e scritte
        _holes.Enqueue(mark);
        if (_holes.Count > MaxHoles) _holes.Dequeue().QueueFree();

        SpawnDust(point, normal);
    }

    // Trasformazione globale e mezze dimensioni della forma colpita, se è un box.
    private static (Transform3D, Vector3)? GetBox(CollisionObject3D body, int shapeIndex)
    {
        uint owner = body.ShapeFindOwner(shapeIndex);
        if (body.ShapeOwnerGetShape(owner, 0) is not BoxShape3D box) return null;
        var shapeNode = body.ShapeOwnerGetOwner(owner) as Node3D;
        Transform3D t = shapeNode?.GlobalTransform ?? body.GlobalTransform;
        return (t, box.Size / 2f);
    }

    // Disegna solo i pixel del foro che stanno sopra la superficie del box colpito:
    // la parte che sporge oltre lo spigolo viene scartata.
    private const string HoleShaderCode = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec4 colore : source_color = vec4(0.06, 0.055, 0.05, 1.0);
uniform bool ritaglia = false;
uniform mat4 box_inverso;
uniform vec3 meta_box;
uniform vec3 normale_box;
varying vec3 pos_mondo;
void vertex() {
    pos_mondo = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    if (ritaglia) {
        vec3 l = (box_inverso * vec4(pos_mondo, 1.0)).xyz;
        // lungo la normale il foro sta 3,5 mm fuori dalla faccia: lì serve più tolleranza
        vec3 tolleranza = vec3(0.0005) + abs(normale_box) * 0.006;
        if (any(greaterThan(abs(l), meta_box + tolleranza))) discard;
    }
    ALBEDO = colore.rgb;
    ROUGHNESS = 1.0;
}";

    public void ClearAll()
    {
        while (_holes.Count > 0) _holes.Dequeue().QueueFree();
    }

    // Base con l'asse Y lungo la normale: il cilindro schiacciato diventa un disco sulla superficie.
    private static Basis BasisFromNormal(Vector3 n)
    {
        Vector3 helper = Mathf.Abs(n.Y) > 0.9f ? Vector3.Forward : Vector3.Up;
        Vector3 x = helper.Cross(n).Normalized();
        Vector3 z = x.Cross(n).Normalized();
        return new Basis(x, n, z);
    }

    private void SpawnDust(Vector3 point, Vector3 normal)
    {
        // Piccole sfere invece di quadrati "billboard": si vedono uguali con tutti i renderer.
        _dustMesh ??= new SphereMesh
        {
            Radius = 0.008f, Height = 0.016f, RadialSegments = 6, Rings = 3,
            Material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true
            }
        };
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.78f, 0.75f, 0.7f, 0.85f));
        ramp.SetColor(1, new Color(0.78f, 0.75f, 0.7f, 0f));
        var grow = new Curve();                                   // la nuvoletta si allarga mentre svanisce
        grow.AddPoint(new Vector2(0, 0.6f));
        grow.AddPoint(new Vector2(1, 1.5f));

        var dust = new CpuParticles3D
        {
            Mesh = _dustMesh,
            Amount = 12,
            Lifetime = 0.6,
            OneShot = true,
            Explosiveness = 1f,
            Direction = normal,
            Spread = 40f,
            InitialVelocityMin = 0.5f,
            InitialVelocityMax = 1.4f,
            Gravity = new Vector3(0, -1.5f, 0),
            DampingMin = 1.5f,
            DampingMax = 2.5f,
            ScaleAmountMin = 0.7f,
            ScaleAmountMax = 1.3f,
            ScaleAmountCurve = grow,
            ColorRamp = ramp,
            LocalCoords = true        // coordinate locali: il box di visibilità segue il punto d'impatto (con false restava sull'origine del mondo e la polvere veniva scartata)
        };
        AddChild(dust);
        dust.GlobalPosition = point + normal * 0.01f;
        dust.Emitting = true;
        GetTree().CreateTimer(1.0).Timeout += dust.QueueFree;
    }
}
