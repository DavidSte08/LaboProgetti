using Godot;

// Disegna l'arma "sopra" la scena, così non entra mai nel bancone, nelle ringhiere o nei muri.
// Funziona come due fogli trasparenti sovrapposti:
//  - la camera del giocatore disegna il poligono ma non l'arma (l'arma è sul livello di visibilità 2);
//  - una seconda camera, nella stessa posizione, disegna solo l'arma su un'immagine trasparente
//    (SubViewport) che viene messa sopra la scena e sotto l'HUD.
// Le due camere guardano lo stesso mondo 3D: l'arma prende le stesse luci (anche il lampo dello sparo).
public partial class VistaArma : CanvasLayer
{
    public const uint LivelloArma = 2;          // valore del livello di visibilità 2 (bit 1)

    private Camera3D _cameraGiocatore;
    private Camera3D _cameraArma;
    private bool _ambienteCopiato;

    public static VistaArma Crea(Camera3D cameraGiocatore)
    {
        var vista = new VistaArma { Layer = 0, Name = "VistaArma" };   // sopra il 3D, sotto l'HUD (1) e i menu (10)
        vista._cameraGiocatore = cameraGiocatore;
        return vista;
    }

    public override void _Ready()
    {
        ProcessPriority = 100;                   // dopo il Player: la camera è già ruotata per questo frame

        var contenitore = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        contenitore.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(contenitore);

        var immagine = new SubViewport
        {
            TransparentBg = true,
            HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        contenitore.AddChild(immagine);

        _cameraArma = new Camera3D { CullMask = LivelloArma, Current = true };
        immagine.AddChild(_cameraArma);

        // La camera del giocatore non vede più l'arma.
        _cameraGiocatore.CullMask &= ~LivelloArma;
    }

    public override void _Process(double delta)
    {
        if (!_ambienteCopiato) { CopiaAmbiente(); AccendiLuciPerArma(); }
        _cameraArma.GlobalTransform = _cameraGiocatore.GlobalTransform;
        _cameraArma.Fov = _cameraGiocatore.Fov;
        _cameraArma.Near = _cameraGiocatore.Near;
        _cameraArma.Far = 10f;
    }

    // Anche le luci hanno un livello di visibilità e la camera dell'arma vede solo il livello 2:
    // senza questo l'arma sarebbe illuminata solo dalla luce ambientale (quasi nera).
    private void AccendiLuciPerArma()
    {
        foreach (var nodo in GetTree().Root.FindChildren("*", "Light3D", true, false))
            ((Light3D)nodo).Layers |= LivelloArma;
    }

    // Stessa luce ambientale e stessi colori della scena, ma sfondo trasparente e niente nebbia/bagliore.
    private void CopiaAmbiente()
    {
        var mondo = _cameraGiocatore.GetWorld3D();
        if (mondo?.Environment == null) return;
        var ambiente = (Environment)mondo.Environment.Duplicate();
        ambiente.BackgroundMode = Environment.BGMode.ClearColor;
        ambiente.FogEnabled = false;
        ambiente.GlowEnabled = false;
        _cameraArma.Environment = ambiente;
        _ambienteCopiato = true;
    }
}
