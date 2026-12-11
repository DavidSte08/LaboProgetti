using Godot;

// Menu principale: scelta di modalità e arma (mockup 1, REQ-006, REQ-007_1, REQ-011_1).
public partial class MainMenu : Control
{
    [Signal] public delegate void StartRequestedEventHandler(GameMode mode, WeaponType weapon);
    [Signal] public delegate void SensitivityChangedEventHandler(float multiplier);

    private Label _recordLabel, _sensValue;

    public GameMode SelectedMode { get; private set; } = GameMode.Classica;
    public WeaponType SelectedWeapon { get; private set; } = WeaponType.Pistola;

    public override void _Ready()
    {
        GetNode<Button>("Center/Layout/Modes/Classica").Pressed += () => OnModeSelected(GameMode.Classica);
        GetNode<Button>("Center/Layout/Modes/ATempo").Pressed += () => OnModeSelected(GameMode.ATempo);
        GetNode<Button>("Center/Layout/Modes/Precisione").Pressed += () => OnModeSelected(GameMode.Precisione);
        GetNode<Button>("Center/Layout/Weapons/Pistola").Pressed += () => OnWeaponSelected(WeaponType.Pistola);
        GetNode<Button>("Center/Layout/Weapons/FucileAssalto").Pressed += () => OnWeaponSelected(WeaponType.FucileAssalto);
        GetNode<Button>("Center/Layout/StartButton").Pressed += OnStartPressed;
        GetNode<Button>("Center/Layout/QuitButton").Pressed += OnQuitPressed;
        BuildExtras();
    }

    // Record della combinazione scelta e slider della sensibilità del mouse, creati da codice
    // e inseriti sopra il pulsante AVVIA.
    private void BuildExtras()
    {
        var layout = GetNode<VBoxContainer>("Center/Layout");
        int index = GetNode<Button>("Center/Layout/StartButton").GetIndex();

        _recordLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "MutedLabel" };
        layout.AddChild(_recordLabel);
        layout.MoveChild(_recordLabel, index);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(new Label { Text = "SENSIBILITÀ MOUSE", ThemeTypeVariation = "MutedLabel" });
        var slider = new HSlider { MinValue = 0.25, MaxValue = 3, Step = 0.05, Value = Records.Sensitivity, CustomMinimumSize = new Vector2(320, 24) };
        _sensValue = new Label { CustomMinimumSize = new Vector2(60, 0) };
        row.AddChild(slider);
        row.AddChild(_sensValue);
        layout.AddChild(row);
        layout.MoveChild(row, index + 1);

        slider.ValueChanged += v =>
        {
            Records.Sensitivity = (float)v;
            _sensValue.Text = $"×{v:0.00}".Replace('.', ',');
            EmitSignal(SignalName.SensitivityChanged, (float)v);
        };
        _sensValue.Text = $"×{Records.Sensitivity:0.00}".Replace('.', ',');
        UpdateRecord();
    }

    // Mostra il record della modalità e dell'arma selezionate.
    public void UpdateRecord()
    {
        if (_recordLabel == null) return;
        float best = Records.GetBest(SelectedMode, SelectedWeapon);
        _recordLabel.Text = best < 0 ? "Nessun record per questa combinazione"
                                     : $"Record {SelectedMode.DisplayName()} · {SelectedWeapon.DisplayName()}: {Records.Format(SelectedMode, best)}";
    }

    public void OnModeSelected(GameMode mode) { SelectedMode = mode; UpdateRecord(); }

    public void OnWeaponSelected(WeaponType weapon) { SelectedWeapon = weapon; UpdateRecord(); }

    // Avvia la partita con modalità e arma scelte (UC-01): il GameManager riceve il segnale.
    public void OnStartPressed() => EmitSignal(SignalName.StartRequested, (int)SelectedMode, (int)SelectedWeapon);

    // Chiude l'applicazione (REQ-008_3, UC-12).
    public void OnQuitPressed() => GetTree().Quit();
}
