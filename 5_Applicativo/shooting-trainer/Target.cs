using Godot;

// Bersaglio a scomparsa con tre zone concentriche (REQ-003).
// L'origine del nodo è la cerniera alla base: il bersaglio si alza e si sdraia ruotando su di essa.
// Il disco è rivolto verso +Z locale, cioè verso il giocatore, e il suo centro è a PanelHeight sopra la cerniera.
public partial class Target : StaticBody3D
{
    [Export] public int Id;                       // identificativo del bersaglio
    [Export] public float RadiusCenter = 0.12f;   // zona centrale: 10 punti
    [Export] public float RadiusMiddle = 0.24f;   // anello intermedio: 5 punti
    [Export] public float RadiusOuter = 0.36f;    // anello esterno: 2 punti
    public const float PanelHeight = 1.45f;       // altezza del centro del pannello sopra la cerniera

    // Converte il punto d'impatto (coordinate globali) in coordinate 2D
    // sul piano del bersaglio, con l'origine nel centro (usato per la mappa dei colpi).
    public Vector2 ToLocal2D(Vector3 hitPoint)
    {
        Vector3 local = ToLocal(hitPoint);
        return new Vector2(local.X, local.Y - PanelHeight);
    }

    // Determina la zona colpita in base alla distanza dal centro.
    public HitZone GetZone(Vector3 hitPoint)
    {
        float distance = ToLocal2D(hitPoint).Length();

        if (distance <= RadiusCenter) return HitZone.Center;
        if (distance <= RadiusMiddle) return HitZone.Middle;
        if (distance <= RadiusOuter) return HitZone.Outer;
        return HitZone.Miss;
    }

    // Bersaglio attivo (REQ-003_5): solo questo è alzato e assegna punti; gli altri sono abbassati sotto il pavimento.
    // In piedi (attivo) o sdraiato all'indietro con la faccia verso il soffitto (REQ-003_5).
    // Solo un bersaglio in piedi assegna punti.
    public bool IsActive { get; private set; } = true;
    private const float LyingAngle = -90f;   // rotazione attorno alla cerniera quando è sdraiato (gradi)
    private const float MoveTime = 0.3f;     // durata del movimento in secondi
    private Tween _moveTween;
    private AudioStreamPlayer3D _motorPlayer;   // clack del meccanismo quando si alza o si abbassa
    private static AudioStream _soundUp, _soundDown;

    // animate = false: posizione immediata (all'avvio)
    public void SetActive(bool active, bool animate = true)
    {
        IsActive = active;
        float angle = Mathf.DegToRad(active ? 0f : LyingAngle);
        _moveTween?.Kill();
        var basePlate = GetNode<Node3D>("Base");   // la base ruota al contrario, così resta piatta a terra
        if (!animate)
        {
            Rotation = new Vector3(angle, Rotation.Y, Rotation.Z);
            basePlate.Rotation = new Vector3(-angle, 0, 0);
            return;
        }
        PlayMotor(active);
        _moveTween = CreateTween().SetParallel();
        _moveTween.TweenProperty(this, "rotation:x", angle, MoveTime)
                  .SetTrans(active ? Tween.TransitionType.Back : Tween.TransitionType.Quad)
                  .SetEase(active ? Tween.EaseType.Out : Tween.EaseType.In);
        _moveTween.TweenProperty(basePlate, "rotation:x", -angle, MoveTime)
                  .SetTrans(active ? Tween.TransitionType.Back : Tween.TransitionType.Quad)
                  .SetEase(active ? Tween.EaseType.Out : Tween.EaseType.In);
    }

    private void PlayMotor(bool up)
    {
        if (_motorPlayer == null)
        {
            _soundUp ??= GD.Load<AudioStream>("res://sounds/bersaglio_su.wav");
            _soundDown ??= GD.Load<AudioStream>("res://sounds/bersaglio_giu.wav");
            _motorPlayer = new AudioStreamPlayer3D { VolumeDb = -10f, UnitSize = 6f, MaxDistance = 40f };
            AddChild(_motorPlayer);
            _motorPlayer.Position = new Vector3(0, 0.05f, 0);   // alla cerniera
        }
        _motorPlayer.Stream = up ? _soundUp : _soundDown;
        _motorPlayer.PitchScale = (float)GD.RandRange(0.93, 1.07);
        _motorPlayer.Play();
    }

    // Moltiplicatore dei punti in base alla distanza (5 m ×1 … 25 m ×3, REQ-003).
    [Export] public float DistanceMultiplier = 1f;

    // Punti di un colpo: punti della zona × moltiplicatore, arrotondati per eccesso.
    public int GetPoints(HitZone zone) => Mathf.CeilToInt((int)zone * DistanceMultiplier);

    // Foro del proiettile nel punto colpito, per vedere dove si è sparato.
    private const int MaxHoles = 60;
    private static CylinderMesh _holeMesh;

    public void AddBulletHole(Vector3 hitPoint)
    {
        _holeMesh ??= new CylinderMesh
        {
            TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.001f, RadialSegments = 12, Rings = 1,
            Material = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.07f, 0.06f), Roughness = 1f }
        };

        Vector2 p = ToLocal2D(hitPoint);
        var hole = new MeshInstance3D { Mesh = _holeMesh, Name = "Foro" };
        // appena davanti ai dischi, oppure sul cartone se il colpo è fuori dalla zona esterna
        hole.Position = new Vector3(p.X, p.Y + PanelHeight, p.Length() <= RadiusOuter ? 0.013f : -0.008f);
        hole.Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);      // disco rivolto verso +Z
        hole.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        AddChild(hole);
        _holes.Enqueue(hole);
        if (_holes.Count > MaxHoles) _holes.Dequeue().QueueFree();
    }

    // Mostra i punti ottenuti sopra il bersaglio ("+10", "+5", "+2"), che salgono e svaniscono.
    public void ShowPoints(HitZone zone, int points)
    {
        if (zone == HitZone.Miss) return;
        var color = zone switch
        {
            HitZone.Center => new Color(0.95f, 0.3f, 0.25f),
            HitZone.Middle => new Color(0.4f, 0.65f, 1f),
            _ => new Color(0.95f, 0.95f, 0.95f)
        };
        var label = new Label3D
        {
            Text = $"+{points}",
            Modulate = color,
            OutlineModulate = new Color(0, 0, 0, 0.8f),
            OutlineSize = 8,
            FontSize = 48,
            PixelSize = 0.0007f,
            FixedSize = true,                                   // stessa grandezza a 5 e a 25 m
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true
        };
        // La scritta va nel nodo padre, così non scende insieme al bersaglio che si abbassa.
        GetParent().AddChild(label);
        label.GlobalPosition = ToGlobal(new Vector3(0.3f, PanelHeight + 0.5f, 0.05f));
        var tween = label.CreateTween().SetParallel();
        tween.TweenProperty(label, "position", label.Position + new Vector3(0, 0.25f, 0), 0.8f);
        tween.TweenProperty(label, "modulate:a", 0f, 0.8f).SetDelay(0.3f);
        tween.TweenProperty(label, "outline_modulate:a", 0f, 0.8f).SetDelay(0.3f);
        tween.Chain().TweenCallback(Callable.From(label.QueueFree));
    }

    // Rimuove i fori (all'inizio di una nuova partita).
    public void ClearBulletHoles()
    {
        while (_holes.Count > 0) _holes.Dequeue().QueueFree();
    }

    private readonly System.Collections.Generic.Queue<MeshInstance3D> _holes = new();
}
