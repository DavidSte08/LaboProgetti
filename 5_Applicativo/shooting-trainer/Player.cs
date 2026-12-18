using Godot;

// Giocatore in prima persona: movimento, visuale e comandi dell'arma (REQ-001, REQ-002).
public partial class Player : CharacterBody3D
{
    [Export] public float MoveSpeed = 5f;              // metri al secondo
    [Export] public float Acceleration = 12f;          // quanto velocemente raggiunge MoveSpeed
    [Export] public float MouseSensitivity = 0.002f;   // radianti per pixel
    [Export] public float Gravity = 9.8f;
    [Export] public float BobAmount = 0.03f;           // oscillazione della camera camminando
    [Export] public float BobSpeed = 9f;

    public Weapon Weapon { get; private set; }
    public float PitchDegrees => Mathf.RadToDeg(_pitch);   // angolo verticale (overlay di debug, TC-002)

    private Camera3D _camera;
    private float _pitch;
    private float _bobTime;
    private int _lastStep;                       // mezzo ciclo dell'oscillazione = un passo
    private AudioStreamPlayer _stepPlayer;
    private AudioStream[] _stepSounds;
    private float _cameraHeight;
    private bool _inputEnabled = true;
    private Vector3 _startPosition;

    // Rinculo della visuale (REQ-012), in gradi: X = verso l'alto, Y = laterale.
    private Vector2 _recoilTarget;     // dove deve arrivare la visuale per effetto dei colpi
    private Vector2 _recoilCurrent;    // spostamento applicato ora (segue il target in modo morbido)
    private float _recoilRecovery = 10f;
    private double _sinceKick = 10;
    private double _recoilDelay = 0.12;       // il rientro inizia poco dopo l'ultimo colpo (dipende dall'arma)

    // Respiro (REQ-012_5): il mirino oscilla lentamente; con il tasto destro si trattiene il fiato.
    [Export] public float BreathSway = 0.3f;         // ampiezza dell'oscillazione da fermi, in gradi
    [Export] public float HoldSway = 0.2f;           // con il fiato trattenuto: frazione che resta (mai immobile)
    [Export] public float MoveSway = 2.5f;           // moltiplicatore mentre si cammina
    [Export] public float OutOfBreathSway = 2.5f;    // moltiplicatore senza fiato
    [Export] public float BreathPeriod = 4f;         // secondi per un respiro completo
    [Export] public float BreathHoldTime = 3f;       // secondi in cui si può trattenere il fiato
    [Export] public float BreathRecoverTime = 2.5f;  // secondi per recuperare tutto il fiato
    public float Breath { get; private set; } = 1f;  // fiato disponibile, da 0 a 1
    public bool IsHoldingBreath { get; private set; }
    public bool IsOutOfBreath { get; private set; }  // fiato finito: il mirino trema di più finché non si recupera
    private float _breathTime;
    private AudioStreamPlayer _breathPlayer;
    private AudioStream _breathIn, _breathOut, _breathGasp;
    private float _swayAmount = 1f;                  // 0 = fermo (fiato trattenuto), 1 = normale, 2,5 = senza fiato
    private Vector2 _sway;                           // oscillazione attuale in gradi (X = su/giù, Y = laterale)
    private float _swayBoost;                        // oscillazione in più subito dopo una ricarica (secondi rimasti)

    // Dopo una ricarica il mirino oscilla un po' di più per mezzo secondo (chiamato dal GameManager).
    public void AddSwayBoost(float seconds = 0.6f) => _swayBoost = seconds;

    // Livello di oscillazione attuale (1 = fermo con respiro normale), per l'overlay di debug e le prove.
    public float SwayLevel => _swayAmount;

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("Camera3D");
        Weapon = GetNode<Weapon>("Camera3D/Weapon");
        _cameraHeight = _camera.Position.Y;
        _startPosition = GlobalPosition;
        AddChild(VistaArma.Crea(_camera));
        _stepSounds = new[] { GD.Load<AudioStream>("res://sounds/passo1.wav"), GD.Load<AudioStream>("res://sounds/passo2.wav") };
        _stepPlayer = new AudioStreamPlayer { VolumeDb = -21f };
        AddChild(_stepPlayer);
        _breathIn = GD.Load<AudioStream>("res://sounds/respiro_trattieni.wav");
        _breathOut = GD.Load<AudioStream>("res://sounds/respiro_rilascia.wav");
        _breathGasp = GD.Load<AudioStream>("res://sounds/respiro_affanno.wav");
        _breathPlayer = new AudioStreamPlayer { VolumeDb = -20f };
        AddChild(_breathPlayer);   // l'arma viene disegnata sopra la scena (non entra nel bancone)
    }

    // Riporta il giocatore alla posizione di partenza, rivolto verso i bersagli (nuova partita).
    public void ResetPosition()
    {
        GlobalPosition = _startPosition;
        Rotation = Vector3.Zero;
        Velocity = Vector3.Zero;
        _pitch = 0;
        _recoilTarget = _recoilCurrent = Vector2.Zero;
        Breath = 1f; IsHoldingBreath = IsOutOfBreath = false; _swayAmount = 1f; _breathTime = 0f; _swayBoost = 0f;
        _camera.Rotation = Vector3.Zero;
    }

    // Attiva o disattiva movimento, visuale e sparo (chiamato dal GameManager a ogni cambio di stato).
    // Il mouse viene catturato o liberato dal GameManager (REQ-008_1).
    public void SetInputEnabled(bool enabled)
    {
        _inputEnabled = enabled;
        if (!enabled) Weapon.SetTrigger(false);
    }

    public override void _Input(InputEvent ev)
    {
        if (!_inputEnabled) return;

        if (ev is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Look(motion.Relative);
        }
        else if (ev.IsActionPressed("shoot"))
        {
            Weapon.SetTrigger(true);
        }
        else if (ev.IsActionReleased("shoot"))
        {
            Weapon.SetTrigger(false);
        }
        else if (ev.IsActionPressed("reload"))
        {
            Weapon.Reload();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Move(delta);
        UpdateHeadBob(delta);
    }

    // Ruota il corpo in orizzontale e la camera in verticale, limitata a ±90° (REQ-001_3, REQ-001_4).
    public void Look(Vector2 relative)
    {
        float dx = -relative.X * MouseSensitivity;   // radianti, positivo = verso sinistra
        // Anche in orizzontale la compensazione "consuma" prima il rinculo laterale (spray pattern):
        // _recoilTarget.Y positivo = visuale spostata a destra, quindi la compensa un movimento verso sinistra.
        // Si usa lo spostamento che il giocatore vede (_recoilCurrent), non quello verso cui la visuale sta andando.
        if ((dx > 0 && _recoilCurrent.Y > 0) || (dx < 0 && _recoilCurrent.Y < 0))
        {
            float absorbDeg = Mathf.Min(Mathf.RadToDeg(Mathf.Abs(dx)), Mathf.Abs(_recoilCurrent.Y));
            float sign = Mathf.Sign(_recoilCurrent.Y);
            _recoilTarget.Y -= absorbDeg * sign;
            _recoilCurrent.Y -= absorbDeg * sign;
            dx -= Mathf.DegToRad(absorbDeg) * Mathf.Sign(dx);
        }
        RotateY(dx);
        float dy = -relative.Y * MouseSensitivity;

        // Se il giocatore tira il mouse in giù durante il rinculo, prima "consuma" il rinculo:
        // così la compensazione resta e la mira non scende sotto il punto di partenza quando il rinculo rientra.
        if (dy < 0 && _recoilCurrent.X > 0)
        {
            float absorb = Mathf.Min(Mathf.RadToDeg(-dy), _recoilCurrent.X);
            _recoilTarget.X -= absorb;
            _recoilCurrent.X -= absorb;
            dy += Mathf.DegToRad(absorb);
        }

        _pitch = Mathf.Clamp(_pitch + dy, Mathf.DegToRad(-90), Mathf.DegToRad(90));
        ApplyCameraRotation();
    }

    // Calcio del rinculo a ogni colpo (chiamato da Weapon): pitch verso l'alto, yaw laterale, in gradi.
    public void AddRecoil(float pitch, float yaw, float recovery, float delay = 0.12f)
    {
        _recoilDelay = delay;
        _recoilTarget += new Vector2(pitch, yaw);
        _recoilRecovery = recovery;
        _sinceKick = 0;
    }

    public override void _Process(double delta)
    {
        float d = (float)delta;
        // Dopo l'ultimo colpo il rinculo rientra verso 0; la visuale segue il target in pochi centesimi di secondo.
        // Il tempo si aggiunge dopo il controllo: nel frame del colpo il rinculo non rientra mai, anche con pochi fps.
        if (_sinceKick > _recoilDelay)
            _recoilTarget = _recoilTarget.Lerp(Vector2.Zero, 1f - Mathf.Exp(-_recoilRecovery * d));
        _sinceKick += delta;
        _recoilCurrent = _recoilCurrent.Lerp(_recoilTarget, 1f - Mathf.Exp(-30f * d));
        UpdateBreath(d);
        ApplyCameraRotation();
    }

    private void ApplyCameraRotation()
    {
        float pitch = Mathf.Clamp(_pitch + Mathf.DegToRad(_recoilCurrent.X + _sway.X), Mathf.DegToRad(-90), Mathf.DegToRad(90));
        _camera.Rotation = new Vector3(pitch, -Mathf.DegToRad(_recoilCurrent.Y) + Mathf.DegToRad(_sway.Y), 0);   // Y positivo = destra
    }

    // Respiro: oscillazione a forma di "8" lento. Il tasto destro la ferma per qualche secondo;
    // se il fiato finisce, il mirino trema di più finché non è recuperato del tutto.
    // Suoni del respiro: si trattiene (inspira), si lascia (espira), fiato finito (affanno).
    // Contro lo "spam" del tasto destro: un'inspirazione al massimo ogni 1,2 s, l'espirazione solo se
    // il fiato è stato trattenuto almeno 0,4 s, e l'affanno non viene mai interrotto.
    private double _lastInhale = -10, _holdStart;
    private void PlayBreathSound(bool wasHolding, bool wasOut)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        bool gasping = _breathPlayer.Playing && _breathPlayer.Stream == _breathGasp;
        AudioStream sound = null;
        if (IsOutOfBreath && !wasOut) sound = _breathGasp;
        else if (gasping) return;
        else if (IsHoldingBreath && !wasHolding)
        {
            _holdStart = now;
            if (now - _lastInhale < 1.2) return;
            _lastInhale = now;
            sound = _breathIn;
        }
        else if (!IsHoldingBreath && wasHolding && !IsOutOfBreath && now - _holdStart >= 0.4) sound = _breathOut;
        if (sound == null) return;
        _breathPlayer.Stream = sound;
        _breathPlayer.PitchScale = (float)GD.RandRange(0.95, 1.05);
        _breathPlayer.Play();
    }

    private void UpdateBreath(float d)
    {
        bool wantsHold = _inputEnabled && Input.IsActionPressed("hold_breath");
        bool wasHolding = IsHoldingBreath, wasOut = IsOutOfBreath;
        IsHoldingBreath = wantsHold && !IsOutOfBreath && Breath > 0f;

        if (IsHoldingBreath)
        {
            Breath = Mathf.Max(0f, Breath - d / BreathHoldTime);
            if (Breath <= 0f) IsOutOfBreath = true;
        }
        else
        {
            Breath = Mathf.Min(1f, Breath + d / BreathRecoverTime);
            if (IsOutOfBreath && Breath >= 1f) IsOutOfBreath = false;
        }
        PlayBreathSound(wasHolding, wasOut);

        // Quanto oscilla il mirino dipende dalla situazione (REQ-012_5).
        float moving = Mathf.Clamp(new Vector2(Velocity.X, Velocity.Z).Length() / MoveSpeed, 0f, 1f);
        _swayBoost = Mathf.Max(0f, _swayBoost - d);
        float target = (IsHoldingBreath ? HoldSway : 1f)
                     * Mathf.Lerp(1f, MoveSway, moving)
                     * (IsOutOfBreath ? OutOfBreathSway : 1f)
                     * (_swayBoost > 0f ? 1.6f : 1f);
        _swayAmount = Mathf.Lerp(_swayAmount, target, 1f - Mathf.Exp(-6f * d));   // passaggio morbido

        float speed = IsOutOfBreath ? 2f : 1f;   // senza fiato si respira più in fretta
        _breathTime += d * speed * Mathf.Tau / BreathPeriod;
        float a = BreathSway * _swayAmount;
        _sway = new Vector2(Mathf.Sin(_breathTime * 2f) * a * 0.6f, Mathf.Sin(_breathTime) * a);
        // Leggero tremolio delle mani, sempre presente: il mirino non è mai perfettamente fermo.
        float tt = (float)Time.GetTicksMsec() / 1000f;
        _sway += new Vector2(Mathf.Sin(tt * 13.7f) + Mathf.Sin(tt * 7.3f), Mathf.Sin(tt * 11.1f) + Mathf.Sin(tt * 5.9f)) * 0.012f;
    }

    // Angolo verticale della visuale compreso il rinculo (overlay di debug e test).
    public float ViewPitchDegrees => Mathf.RadToDeg(_pitch) + _recoilCurrent.X;

    // Direzione dai tasti W/A/S/D rispetto all'orientamento del giocatore (REQ-001_1, REQ-001_2).
    public void Move(double delta)
    {
        Vector2 input = _inputEnabled
            ? Input.GetVector("move_left", "move_right", "move_forward", "move_back")
            : Vector2.Zero;
        Vector3 direction = (Transform.Basis * new Vector3(input.X, 0, input.Y)).Normalized();

        Vector3 velocity = Velocity;
        Vector3 target = direction * MoveSpeed;
        float t = Mathf.Min(1f, Acceleration * (float)delta);
        velocity.X = Mathf.Lerp(velocity.X, target.X, t);
        velocity.Z = Mathf.Lerp(velocity.Z, target.Z, t);
        velocity.Y = IsOnFloor() ? 0 : velocity.Y - Gravity * (float)delta;

        Velocity = velocity;
        MoveAndSlide();
    }

    // Leggera oscillazione verticale della camera mentre il giocatore cammina.
    private void UpdateHeadBob(double delta)
    {
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        if (speed > 0.5f && IsOnFloor())
        {
            _bobTime += (float)delta * BobSpeed * (speed / MoveSpeed);
            int step = Mathf.FloorToInt(_bobTime / Mathf.Pi + 0.5f);   // un passo a ogni mezzo ciclo (il primo subito)
            if (step != _lastStep)
            {
                _lastStep = step;
                _stepPlayer.Stream = _stepSounds[step & 1];
                _stepPlayer.PitchScale = (float)GD.RandRange(0.9, 1.1);
                _stepPlayer.Play();
            }
        }
        else
            _bobTime = Mathf.Lerp(_bobTime, Mathf.Round(_bobTime / Mathf.Pi) * Mathf.Pi, (float)delta * 10f);

        var pos = _camera.Position;
        pos.Y = _cameraHeight + Mathf.Sin(_bobTime) * BobAmount;
        _camera.Position = pos;
    }
}
