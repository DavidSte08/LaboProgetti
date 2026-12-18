using System.Collections.Generic;
using Godot;

// Gestore della partita: script del nodo radice "Main" della scena principale (architettura).
// Gestisce gli stati Menu → InGame ⇄ Paused → Ended, avvia e termina la partita,
// conta il tempo nella modalità A tempo e collega arma, ScoreManager, HUD e menu.
// Ha Process Mode "Always" per ricevere ESC anche in pausa; il nodo Mondo invece si ferma.
public partial class GameManager : Node3D
{
    private static readonly Dictionary<WeaponType, WeaponData> Weapons = new()
    {
        { WeaponType.Pistola, GD.Load<WeaponData>("res://weapons/pistola.tres") },
        { WeaponType.FucileAssalto, GD.Load<WeaponData>("res://weapons/fucile.tres") }
    };

    public GameState State { get; private set; } = GameState.Menu;
    [Export] public float CountdownTime = 3f;   // conto alla rovescia prima di ogni partita (0 = nessuno)
    private float _countdown;
    public GameSession Session => _session;

    private Hud _hud;
    private Player _player;
    private Weapon _weapon;
    private ScoreManager _score;
    private MainMenu _mainMenu;
    private PauseMenu _pauseMenu;
    private EndScreen _endScreen;
    private GameSession _session;
    private GameMode _mode = GameMode.Classica;
    private WeaponType _weaponType = WeaponType.Pistola;
    private double _lastShotTime = -1, _lastInterval;
    private readonly List<Target> _targets = new();
    private readonly RandomNumberGenerator _rng = new();
    private const float BaseSensitivity = 0.002f;
    private bool _targetsStarted;
    private AudioStreamPlayer _beepPlayer, _goPlayer, _endPlayer, _roomPlayer, _clickPlayer;
    private int _lastBeep;

    public override void _Ready()
    {
        _hud = GetNode<Hud>("Hud");
        _player = GetNode<Player>("Mondo/Player");
        _weapon = _player.Weapon;
        _score = GetNode<ScoreManager>("ScoreManager");
        _mainMenu = GetNode<MainMenu>("Menus/MainMenu");
        _pauseMenu = GetNode<PauseMenu>("Menus/PauseMenu");
        _endScreen = GetNode<EndScreen>("Menus/EndScreen");
        foreach (Target t in GetTree().GetNodesInGroup("targets")) _targets.Add(t);

        // Arma → HUD
        _weapon.AmmoChanged += (ammo, size, reserve) => _hud.UpdateAmmo(ammo, size, reserve);
        // Niente scritte di avviso: caricatore vuoto e ricarica bloccata si capiscono dal suono (Weapon).
        _weapon.ReloadProgress += progress => _hud.ShowReload(progress);
        _weapon.ReloadFinished += () => { _hud.HideReload(); _player.AddSwayBoost(); };
        _weapon.ShotResolved += OnShotResolved;
        _score.ScoreChanged += OnScoreChanged;

        // Menu → GameManager
        _mainMenu.StartRequested += (mode, weapon) => StartGame(mode, weapon);
        _pauseMenu.ResumeRequested += ResumeGame;
        _pauseMenu.MenuRequested += ReturnToMenu;
        _endScreen.RestartRequested += () => StartGame(_mode, _weaponType);
        _endScreen.MenuRequested += ReturnToMenu;
        _mainMenu.SensitivityChanged += m => _player.MouseSensitivity = BaseSensitivity * m;
        _player.MouseSensitivity = BaseSensitivity * Records.Sensitivity;

        CreateSounds();
        ReturnToMenu();   // all'avvio si vede il menu principale (REQ-007_1)
    }

    // Suoni di gioco che non appartengono a un oggetto: funzionano anche in pausa e nei menu.
    private void CreateSounds()
    {
        AudioStreamPlayer Make(string file, float db)
        {
            var p = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://sounds/" + file), VolumeDb = db, ProcessMode = ProcessModeEnum.Always };
            AddChild(p);
            return p;
        }
        _beepPlayer = Make("bip.wav", -20f);
        _goPlayer = Make("via.wav", -18f);
        _endPlayer = Make("fine_partita.wav", -18f);
        _clickPlayer = Make("click.wav", -16f);

        // Rumore di fondo della sala (ventilazione e luci), molto basso e senza fine.
        _roomPlayer = Make("sala.wav", -31f);
        if (_roomPlayer.Stream is AudioStreamWav room)
        {
            room.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            room.LoopBegin = 0;
            room.LoopEnd = (int)(room.GetLength() * room.MixRate);
        }
        _roomPlayer.Play();

        // Click su tutti i pulsanti dei menu.
        foreach (var node in GetNode("Menus").FindChildren("*", "BaseButton", true, false))
            ((BaseButton)node).Pressed += () => _clickPlayer.Play();
    }

    // Avvia una partita con la modalità e l'arma scelte (UC-01, REQ-006, REQ-011).
    public void StartGame(GameMode mode, WeaponType weaponType)
    {
        _mode = mode;
        _weaponType = weaponType;
        WeaponData data = Weapons[weaponType];

        _session = new GameSession(mode, weaponType)
        {
            MaxShots = mode.Magazines() * data.MagazineSize,   // 0 = illimitati (A tempo)
            TimeLeft = mode == GameMode.ATempo ? GameModeExtensions.TimeLimit : 0f
        };
        _score.Reset(_session);
        foreach (Target target in GetTree().GetNodesInGroup("targets")) target.ClearBulletHoles();
        Impacts.Clear(this);
        Bossoli.Pulisci(this);

        // Munizioni di riserva: i caricatori oltre a quello inserito (Classica 2, Precisione 0, A tempo illimitate).
        int reserve = mode.Magazines() > 0 ? (mode.Magazines() - 1) * data.MagazineSize : -1;

        _hud.HideReload();
        _hud.ReloadHint = mode.AllowsReload();
        _hud.SetMode(mode);
        _hud.SetWeapon(weaponType);
        if (mode == GameMode.ATempo) _hud.UpdateTimer(_session.TimeLeft);

        _weapon.CanReload = mode.AllowsReload();
        _weapon.Equip(data, reserve);

        _player.ResetPosition();
        ResetTargets(animate: _targetsStarted);
        _countdown = CountdownTime;
        _lastBeep = int.MaxValue;
        _targetsStarted = true;
        SetState(GameState.InGame);
    }

    // Fine partita: tempo scaduto o colpi esauriti (REQ-005_4, REQ-006). Mostra la schermata finale (UC-09).
    public void EndGame()
    {
        if (State != GameState.InGame) return;
        _session.State = GameState.Ended;
        SetState(GameState.Ended);
        _endPlayer.Play();
        _endScreen.ShowResults(_session.Score, _score.GetAccuracy(), _session.Shots, _session.Mode, _session.Weapon);

        // Record: in tutte le modalità conta il punteggio.
        float result = _session.Score;
        float oldBest = Records.GetBest(_session.Mode, _session.Weapon);
        bool isNew = Records.Submit(_session.Mode, _session.Weapon, result);
        _endScreen.ShowRecord(isNew, Records.Format(_session.Mode, oldBest));
        _mainMenu.UpdateRecord();
    }

    // ESC durante la partita: il mondo si ferma e compare il menu di pausa (UC-10, REQ-008_2).
    public void PauseGame()
    {
        if (State != GameState.InGame) return;
        SetState(GameState.Paused);
    }

    public void ResumeGame()
    {
        if (State != GameState.Paused) return;
        SetState(GameState.InGame);
    }

    // Torna al menu principale (UC-11).
    public void ReturnToMenu() => SetState(GameState.Menu);

    // Un unico punto che decide cosa è visibile e attivo in ogni stato.
    private void SetState(GameState state)
    {
        State = state;
        if (_session != null && state != GameState.Menu) _session.State = state;

        bool playing = state == GameState.InGame;
        GetTree().Paused = state == GameState.Paused;
        Input.MouseMode = playing ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;

        _player.SetInputEnabled(playing);
        _weapon.IsActive = playing && _countdown <= 0f;   // durante il conto alla rovescia non si spara

        _hud.Visible = state == GameState.InGame || state == GameState.Paused;
        _mainMenu.Visible = state == GameState.Menu;
        _endScreen.Visible = state == GameState.Ended;
        if (state == GameState.Paused) _pauseMenu.Open(); else _pauseMenu.Close();
    }

    // Ogni colpo va allo ScoreManager; raggiunti i colpi massimi la partita finisce.
    private void OnShotResolved(int zone, Vector2 localHitPoint, int targetId, int points)
    {
        double now = Time.GetTicksUsec() / 1_000_000.0;
        if (_lastShotTime >= 0) _lastInterval = now - _lastShotTime;
        _lastShotTime = now;

        _score.RegisterShot(new ShotResult((HitZone)zone, localHitPoint, targetId, points));


        if (_session.MaxShots > 0 && _session.ShotsFired >= _session.MaxShots)
            EndGame();
    }

    // Bersagli a scomparsa (REQ-003_5): ogni bersaglio ha un suo timer; resta in piedi per un tempo casuale
    // (UpTime) e poi resta sdraiato per un tempo casuale (DownTime). Al massimo MaxUp in piedi insieme, almeno uno sempre.
    private static readonly Vector2 UpTime = new(2f, 4f);
    private static readonly Vector2 DownTime = new(1f, 3f);
    private const int MaxUp = 2;
    public bool FreezeTargets;   // solo per gli script di prova: blocca i timer dei bersagli
    private readonly Dictionary<Target, float> _targetTimers = new();

    // In modalità Precisione resta in piedi solo il bersaglio più lontano, gli altri restano sdraiati.
    private bool OnlyFarTarget => _session != null && _session.Mode == GameMode.Precisione;

    private Target FarthestTarget()
    {
        Target far = _targets[0];
        foreach (var t in _targets) if (t.DistanceMultiplier > far.DistanceMultiplier) far = t;
        return far;
    }

    private void ResetTargets(bool animate)
    {
        _targetTimers.Clear();
        if (OnlyFarTarget)
        {
            Target far = FarthestTarget();
            foreach (var t in _targets) t.SetActive(t == far, animate);
            return;
        }
        Target first = _targets[_rng.RandiRange(0, _targets.Count - 1)];
        foreach (var t in _targets)
        {
            bool up = t == first;
            t.SetActive(up, animate);
            _targetTimers[t] = up ? _rng.RandfRange(UpTime.X, UpTime.Y) : _rng.RandfRange(0.5f, 2.5f);
        }
    }

    private void UpdateTargets(float delta)
    {
        if (OnlyFarTarget) return;
        foreach (var t in _targets)
        {
            _targetTimers[t] -= delta;
            if (_targetTimers[t] > 0f) continue;

            int up = CountUp();
            if (t.IsActive)
            {
                // È l'unico in piedi: prima se ne alza un altro (quello che aspetta da più tempo), poi lui si sdraia.
                if (up == 1) RaiseNextTarget();
                t.SetActive(false);
                _targetTimers[t] = _rng.RandfRange(DownTime.X, DownTime.Y);
            }
            else if (up < MaxUp)
            {
                t.SetActive(true);
                _targetTimers[t] = _rng.RandfRange(UpTime.X, UpTime.Y);
            }
            else _targetTimers[t] = _rng.RandfRange(0.4f, 1f);   // già due in piedi: riprova tra poco
        }
    }

    private int CountUp()
    {
        int n = 0;
        foreach (var t in _targets) if (t.IsActive) n++;
        return n;
    }

    private void RaiseNextTarget()
    {
        Target next = null;
        foreach (var t in _targets)
            if (!t.IsActive && (next == null || _targetTimers[t] < _targetTimers[next])) next = t;
        if (next == null) return;
        next.SetActive(true);
        _targetTimers[next] = _rng.RandfRange(UpTime.X, UpTime.Y);
    }

    // Per l'overlay di debug e gli script di prova: bersagli in piedi.
    public string UpTargets
    {
        get
        {
            var ids = new List<int>();
            foreach (var t in _targets) if (t.IsActive) ids.Add(t.Id);
            return string.Join(",", ids);
        }
    }

    // Punteggio (e precisione nella modalità Precisione) nell'HUD (REQ-005_3).
    private void OnScoreChanged(int score, float accuracy)
    {
        _hud.UpdateScore(score);
        if (_session.Mode == GameMode.Precisione) _hud.UpdateAccuracy(accuracy);
    }

    public override void _Process(double delta)
    {
        // Conto alla rovescia: ci si può guardare intorno, ma non si spara e il tempo non scorre.
        if (State == GameState.InGame && _countdown > 0f)
        {
            _countdown -= (float)delta;
            _hud.ShowCountdown(_countdown);
            int second = Mathf.CeilToInt(_countdown);   // 3, 2, 1: un bip a ogni numero, poi "VIA!"
            if (second != _lastBeep)
            {
                _lastBeep = second;
                if (second > 0) _beepPlayer.Play(); else _goPlayer.Play();
            }
            if (_countdown <= 0f) _weapon.IsActive = true;
            if (_session != null) UpdateDebug();
            return;
        }

        // Timer della modalità A tempo: si ferma in pausa e a fine partita (REQ-005_4, REQ-006_2).
        if (State == GameState.InGame && _session.Mode == GameMode.ATempo)
        {
            _session.TimeLeft = Mathf.Max(0f, _session.TimeLeft - (float)delta);
            _hud.UpdateTimer(_session.TimeLeft);
            if (_session.TimeLeft <= 0f) EndGame();
        }

        if (State == GameState.InGame && !FreezeTargets) UpdateTargets((float)delta);

        _hud.SetSpread(_weapon.Spread);   // mirino dinamico (REQ-012)
        _hud.SetBreath(_player.Breath, _player.IsOutOfBreath);
        if (_session != null) UpdateDebug();
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (ev.IsActionPressed("ui_cancel"))
        {
            if (State == GameState.InGame) PauseGame();
            else if (State == GameState.Paused) ResumeGame();
            GetViewport().SetInputAsHandled();
        }
        else if (ev is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F11)
        {
            ToggleFullscreen();
        }
    }

    // Se la finestra perde il focus durante la partita (Alt+Tab), il gioco va in pausa.
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) PauseGame();
    }

    // F11: passa da schermo intero a finestra e viceversa.
    private static void ToggleFullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }

    // Overlay di debug (F3) usato nei test TC-002, TC-015 e TC-016.
    private void UpdateDebug()
    {
        var s = _weapon.State;
        string shots = _session.MaxShots > 0 ? $"{_session.ShotsFired}/{_session.MaxShots}" : $"{_session.ShotsFired}";
        _hud.SetDebugText(
            $"FPS: {Engine.GetFramesPerSecond()}\n" +
            $"Angolo verticale: {_player.PitchDegrees:0.0}°\n" +
            $"Posizione: {_player.GlobalPosition.X:0.0}; {_player.GlobalPosition.Z:0.0}\n" +
            $"Modalità: {_session.Mode.DisplayName()}  Stato: {State}\n" +
            $"Arma: {s.Data.Name}  {s.Ammo}/{s.Data.MagazineSize}  riserva {(s.Reserve < 0 ? "∞" : s.Reserve.ToString())}{(s.IsReloading ? "  (ricarica)" : "")}\n" +
            $"Colpi sparati: {shots}  A segno: {_session.ShotsHit}  Precisione: {_score.GetAccuracy():0.0} %\n" +
            $"Punteggio: {_session.Score}  Tempo: {_session.TimeLeft:0.0} s  In piedi: {UpTargets}\n" +
            $"Fiato: {_player.Breath * 100:0} %  Oscillazione: ×{_player.SwayLevel:0.0}{(_player.IsHoldingBreath ? " (trattenuto)" : "")}{(_player.IsOutOfBreath ? " (senza fiato)" : "")}\n" +
            $"Intervallo ultimo colpo: {_lastInterval:0.000} s");
    }
}
