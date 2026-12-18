using Godot;
using System.Collections.Generic;

// Bossoli espulsi dall'arma a ogni colpo: piccoli cilindri di ottone con la fisica (RigidBody3D)
// che volano a destra, rimbalzano su pavimento e bancone e spariscono dopo qualche secondo.
// Il tintinnio parte quando il bossolo tocca davvero qualcosa.
public static class Bossoli
{
    private const int Massimo = 30;          // bossoli a terra al massimo (il fucile ne fa 10 al secondo)
    private const float Durata = 5f;         // secondi prima che un bossolo sparisca
    private const uint LivelloBossoli = 8;   // livello di collisione 4: i colpi (livello 1) non li vedono

    private static readonly Queue<RigidBody3D> _attivi = new();
    private static StandardMaterial3D _ottone;
    private static AudioStream _suono;
    private static readonly RandomNumberGenerator _rng = new();

    // Espelle un bossolo dal punto "Espulsione" del modello, verso destra rispetto alla visuale.
    public static void Espelli(Node3D espulsione, Basis vista, bool fucile, CollisionObject3D giocatore)
    {
        var contenitore = Contenitore(espulsione);
        if (contenitore == null) return;

        _ottone ??= new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.62f, 0.27f), Metallic = 0.8f, Roughness = 0.35f };
        _suono ??= GD.Load<AudioStream>("res://sounds/bossolo.wav");

        // 9 mm per la pistola, 7,62×39 per il fucile (più lungo)
        float raggio = fucile ? 0.0055f : 0.0048f, lunghezza = fucile ? 0.039f : 0.019f;

        var corpo = new RigidBody3D
        {
            CollisionLayer = LivelloBossoli,
            CollisionMask = 1,                 // pavimento, bancone, muri
            Mass = 0.01f,
            ContinuousCd = true,               // oggetto piccolo e veloce: non deve attraversare il pavimento
            ContactMonitor = true,
            MaxContactsReported = 1,
            PhysicsMaterialOverride = new PhysicsMaterial { Bounce = 0.35f, Friction = 0.6f }
        };
        corpo.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = raggio, BottomRadius = raggio, Height = lunghezza, RadialSegments = 8, Rings = 1, Material = _ottone },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        corpo.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = raggio, Height = lunghezza } });
        var audio = new AudioStreamPlayer3D { Stream = _suono, VolumeDb = -14f, UnitSize = 3f, MaxDistance = 20f };
        corpo.AddChild(audio);
        contenitore.AddChild(corpo);
        if (giocatore != null) corpo.AddCollisionExceptionWith(giocatore);   // non rimbalza sul giocatore

        // Coricato di traverso (asse del cilindro lungo la direzione di tiro), come esce dalla finestra.
        Vector3 destra = vista.X, su = vista.Y, avanti = -vista.Z;
        corpo.GlobalTransform = new Transform3D(new Basis(destra, avanti, su), espulsione.GlobalPosition);
        corpo.LinearVelocity = destra * _rng.RandfRange(1.6f, 2.4f) + su * _rng.RandfRange(1.0f, 1.6f) - avanti * _rng.RandfRange(0.2f, 0.6f);
        corpo.AngularVelocity = new Vector3(_rng.RandfRange(-25, 25), _rng.RandfRange(-25, 25), _rng.RandfRange(-25, 25));

        int rimbalzi = 0;
        corpo.BodyEntered += _ =>
        {
            if (rimbalzi++ >= 2 || corpo.LinearVelocity.Length() < 0.3f) return;   // primi rimbalzi soltanto
            audio.PitchScale = _rng.RandfRange(0.9f, 1.15f);
            audio.VolumeDb = rimbalzi == 1 ? -14f : -20f;
            audio.Play();
        };

        _attivi.Enqueue(corpo);
        while (_attivi.Count > Massimo)
        {
            var vecchio = _attivi.Dequeue();
            if (GodotObject.IsInstanceValid(vecchio)) vecchio.QueueFree();
        }
        corpo.GetTree().CreateTimer(Durata, false).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(corpo)) corpo.QueueFree();
        };
    }

    // Nuova partita: via tutti i bossoli.
    public static void Pulisci(Node da)
    {
        var contenitore = Contenitore(da);
        if (contenitore == null) return;
        foreach (Node n in contenitore.GetChildren()) n.QueueFree();
        _attivi.Clear();
    }

    // I bossoli stanno sotto il nodo "Impatti" (nel Mondo): in pausa si fermano anche loro.
    private static Node3D Contenitore(Node da)
    {
        var impatti = da.GetTree().GetFirstNodeInGroup("impacts") as Node3D;
        if (impatti == null) return null;
        var c = impatti.GetNodeOrNull<Node3D>("Bossoli");
        if (c == null) { c = new Node3D { Name = "Bossoli" }; impatti.AddChild(c); }
        return c;
    }
}
