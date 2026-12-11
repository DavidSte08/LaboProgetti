using System.Collections.Generic;
using Godot;

// Segni d'impatto sulle superfici del poligono (muri, pavimento, bancone) (REQ-012).
// Il nodo "Impatti" sta nel Mondo, nel gruppo "impacts": Weapon e GameManager lo trovano da lì.
public partial class Impacts : Node3D
{
    private const int MaxHoles = 100;                         // oltre, sparisce il foro più vecchio
    private readonly Queue<Node3D> _holes = new();
    private static CylinderMesh _holeMesh;
    private static QuadMesh _dustMesh;

    public static void Add(Node from, Vector3 point, Vector3 normal) =>
        (from.GetTree().GetFirstNodeInGroup("impacts") as Impacts)?.AddImpact(point, normal);

    public static void Clear(Node from) =>
        (from.GetTree().GetFirstNodeInGroup("impacts") as Impacts)?.ClearAll();

    // Foro scuro appoggiato alla superficie (orientato con la normale) e piccolo sbuffo di polvere.
    public void AddImpact(Vector3 point, Vector3 normal)
    {
        _holeMesh ??= new CylinderMesh
        {
            TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.002f, RadialSegments = 12, Rings = 1,
            Material = new StandardMaterial3D { AlbedoColor = new Color(0.07f, 0.065f, 0.06f), Roughness = 1f }
        };

        var hole = new MeshInstance3D { Mesh = _holeMesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(hole);
        hole.GlobalTransform = new Transform3D(BasisFromNormal(normal), point + normal * 0.002f);
        _holes.Enqueue(hole);
        if (_holes.Count > MaxHoles) _holes.Dequeue().QueueFree();

        SpawnDust(point, normal);
    }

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
        _dustMesh ??= new QuadMesh
        {
            Size = new Vector2(0.03f, 0.03f),
            Material = new StandardMaterial3D
            {
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                VertexColorUseAsAlbedo = true
            }
        };
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.75f, 0.72f, 0.66f, 0.9f));
        ramp.SetColor(1, new Color(0.75f, 0.72f, 0.66f, 0f));

        var dust = new CpuParticles3D
        {
            Mesh = _dustMesh,
            Amount = 10,
            Lifetime = 0.45,
            OneShot = true,
            Explosiveness = 1f,
            Direction = normal,
            Spread = 35f,
            InitialVelocityMin = 0.6f,
            InitialVelocityMax = 1.6f,
            Gravity = new Vector3(0, -3f, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.4f,
            ColorRamp = ramp,
            LocalCoords = false
        };
        AddChild(dust);
        dust.GlobalPosition = point + normal * 0.01f;
        dust.Emitting = true;
        GetTree().CreateTimer(1.0).Timeout += dust.QueueFree;
    }
}
