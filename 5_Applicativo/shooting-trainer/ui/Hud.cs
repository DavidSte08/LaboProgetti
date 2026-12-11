using Godot;

// HUD durante la partita (mockup 2 e 5, REQ-005, REQ-011_4).
public partial class Hud : CanvasLayer
{
    private Label _scoreValue, _modeLabel, _modeValue, _weaponLabel, _ammoValue, _ammoSize;
    private Label _debugLabel;
    private Control _modePanel, _debugPanel;
    private GridContainer _ammoBar;
    private Crosshair _crosshair;
    private ProgressBar _breathBar, _reloadTopBar;
    private int _barSize = -1;

    // Falso nella modalità Precisione e a fine partita: non mostra "Premi R per ricaricare".
    public bool ReloadHint = true;

    private static readonly Color AmmoFull = new(0.91f, 0.76f, 0.35f);
    private static readonly Color AmmoEmpty = new(1f, 1f, 1f, 0.15f);
    private static readonly Color Danger = new(0.9f, 0.33f, 0.24f);

    public override void _Ready()
    {
        _scoreValue = GetNode<Label>("Root/ScorePanel/VBox/ScoreValue");
        _modePanel = GetNode<Control>("Root/ModePanel");
        _modeLabel = GetNode<Label>("Root/ModePanel/VBox/ModeLabel");
        _modeValue = GetNode<Label>("Root/ModePanel/VBox/ModeValue");
        _weaponLabel = GetNode<Label>("Root/AmmoPanel/HBox/VBox/WeaponLabel");
        _crosshair = GetNode<Crosshair>("Root/Crosshair");

        // Barra del fiato: si vede solo quando il fiato non è pieno (REQ-012_5).
        _breathBar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleBar(_breathBar, BreathColor);
        GetNode<Control>("Root").AddChild(_breathBar);
        // Sottile, lungo tutto il bordo superiore dello schermo.
        _breathBar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _breathBar.OffsetLeft = 0; _breathBar.OffsetRight = 0;
        _breathBar.OffsetTop = 0; _breathBar.OffsetBottom = 6;

        // Barra di ricarica gialla, subito sotto quella del fiato.
        _reloadTopBar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleBar(_reloadTopBar, AmmoFull);
        GetNode<Control>("Root").AddChild(_reloadTopBar);
        _reloadTopBar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _reloadTopBar.OffsetLeft = 0; _reloadTopBar.OffsetRight = 0;
        _reloadTopBar.OffsetTop = 7; _reloadTopBar.OffsetBottom = 13;
        _ammoValue = GetNode<Label>("Root/AmmoPanel/HBox/VBox/Counter/AmmoValue");
        _ammoSize = GetNode<Label>("Root/AmmoPanel/HBox/VBox/Counter/AmmoSize");
        _ammoBar = GetNode<GridContainer>("Root/AmmoPanel/HBox/AmmoBar");
        _debugPanel = GetNode<Control>("Root/DebugPanel");
        _debugLabel = GetNode<Label>("Root/DebugPanel/DebugLabel");
    }

    // Punteggio corrente (REQ-005_3).
    public void UpdateScore(int score) => _scoreValue.Text = score.ToString();

    // Munizioni nel caricatore, in cifre e in barra (REQ-005_2).
    // reserve: munizioni di riserva (-1 = illimitate, 0 = nessuna) mostrate accanto al nome dell'arma.
    public void UpdateAmmo(int ammo, int size, int reserve = 0)
    {
        _weaponLabel.Text = reserve < 0 ? $"{_weaponName} · RISERVA ∞"
                          : ReloadHint ? $"{_weaponName} · RISERVA {reserve}"
                          : _weaponName;
        if (size != _barSize) BuildAmmoBar(size);
        _ammoValue.Text = ammo.ToString();
        _ammoValue.Modulate = ammo == 0 ? Danger : Colors.White;
        _ammoSize.Text = $"/ {size}";
        for (int i = 0; i < _ammoBar.GetChildCount(); i++)
            _ammoBar.GetChild<ColorRect>(i).Color = i < ammo ? AmmoFull : AmmoEmpty;
    }

    // Countdown della modalità A tempo (REQ-005_4).
    public void UpdateTimer(float seconds)
    {
        int s = Mathf.CeilToInt(Mathf.Max(seconds, 0));
        _modeValue.Text = $"{s / 60}:{s % 60:00}";
    }

    // Precisione attuale, mostrata nella modalità Precisione (REQ-006_3).
    public void UpdateAccuracy(float accuracy) => _modeValue.Text = $"{accuracy:0.0} %".Replace('.', ',');

    // Pannello in alto al centro: timer in A tempo, precisione in Precisione, nascosto in Classica.
    public void SetMode(GameMode mode)
    {
        _modeLabel.Text = mode.DisplayName();
        _modePanel.Visible = mode != GameMode.Classica;
        if (mode == GameMode.ATempo) UpdateTimer(60);
        if (mode == GameMode.Precisione) UpdateAccuracy(0);
    }

    // Arma in uso (REQ-011_4).
    // Mirino dinamico: le linee si allargano con la dispersione dell'arma (REQ-012).
    public void SetSpread(float spreadDegrees) => _crosshair.SetSpread(spreadDegrees);

    // Fiato rimasto (0..1); in rosso quando è finito.
    public void SetBreath(float breath, bool outOfBreath)
    {
        _breathBar.Value = breath;
        _breathBar.Visible = breath < 0.999f;
        ((StyleBoxFlat)_breathBar.GetThemeStylebox("fill")).BgColor = outOfBreath ? Danger : BreathColor;
    }

    public void SetWeapon(WeaponType weapon) => _weaponLabel.Text = _weaponName = weapon.DisplayName();
    private string _weaponName = "";
    private static readonly Color BreathColor = new(0.25f, 0.7f, 0.48f);

    // Barre sottili sul bordo superiore: riempimento colorato su fondo scuro trasparente.
    private static void StyleBar(ProgressBar bar, Color fill)
    {
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = fill });
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f) });
    }

    // Ricarica in corso con barra di avanzamento (0..1) (REQ-002_3).
    // Ricarica in corso: solo la barra gialla sul bordo superiore (niente scritte, REQ-005).
    public void ShowReload(float progress)
    {
        _reloadTopBar.Value = progress;
        _reloadTopBar.Visible = progress < 1f;
    }

    public void HideReload() => _reloadTopBar.Visible = false;

    // Conto alla rovescia grande al centro: 3, 2, 1, poi "VIA!" per un attimo.
    private Label _countdownLabel;
    public void ShowCountdown(float secondsLeft)
    {
        if (_countdownLabel == null)
        {
            _countdownLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            _countdownLabel.AddThemeFontSizeOverride("font_size", 120);
            _countdownLabel.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.7f));
            _countdownLabel.AddThemeConstantOverride("outline_size", 12);
            GetNode<Control>("Root").AddChild(_countdownLabel);
            _countdownLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        _countdownLabel.Visible = true;
        if (secondsLeft > 0f) _countdownLabel.Text = Mathf.CeilToInt(secondsLeft).ToString();
        else
        {
            _countdownLabel.Text = "VIA!";
            GetTree().CreateTimer(0.5).Timeout += () => _countdownLabel.Visible = false;
        }
    }

    // Avviso testuale (es. "CARICATORE VUOTO", "RICARICA NON DISPONIBILE").

    // Messaggio informativo (es. fine partita).


    // Overlay di debug (F3) usato nei test (TC-002, TC-015, TC-016).
    public void SetDebugText(string text) => _debugLabel.Text = text;

    public override void _UnhandledInput(InputEvent ev)
    {
        if (ev is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F3)
            _debugPanel.Visible = !_debugPanel.Visible;
    }

    private void BuildAmmoBar(int size)
    {
        foreach (Node child in _ammoBar.GetChildren()) { _ammoBar.RemoveChild(child); child.QueueFree(); }
        _ammoBar.Columns = Mathf.Min(size, 15);
        bool twoRows = size > 15;
        for (int i = 0; i < size; i++)
            _ammoBar.AddChild(new ColorRect { CustomMinimumSize = new Vector2(twoRows ? 6 : 7, twoRows ? 30 : 40), Color = AmmoFull });
        _barSize = size;
    }
}
