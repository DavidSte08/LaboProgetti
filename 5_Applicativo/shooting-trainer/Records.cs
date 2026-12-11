using Godot;

// Impostazioni e record salvati sul computer del giocatore (user://shootingtrainer.cfg),
// così restano anche dopo aver chiuso il gioco.
public static class Records
{
    private const string FilePath = "user://shootingtrainer.cfg";
    private static ConfigFile _file;

    private static ConfigFile File
    {
        get
        {
            if (_file != null) return _file;
            _file = new ConfigFile();
            _file.Load(FilePath);   // se il file non esiste ancora resta vuoto
            return _file;
        }
    }

    // In Precisione la chiave è nuova perché prima il record era la percentuale.
    private static string Key(GameMode mode, WeaponType weapon) =>
        mode == GameMode.Precisione ? $"{mode}_{weapon}_punti" : $"{mode}_{weapon}";

    // Il record è il punteggio migliore, in tutte le modalità.
    public static float GetBest(GameMode mode, WeaponType weapon) =>
        (float)File.GetValue("record", Key(mode, weapon), -1f);

    // Salva il risultato se è il nuovo record; restituisce true in quel caso.
    public static bool Submit(GameMode mode, WeaponType weapon, float value)
    {
        if (value <= GetBest(mode, weapon)) return false;
        File.SetValue("record", Key(mode, weapon), value);
        File.Save(FilePath);
        return true;
    }

    public static string Format(GameMode mode, float value) =>
        value < 0 ? "–" : $"{value:0}";

    // Sensibilità del mouse scelta nel menu (moltiplicatore, 1 = normale).
    public static float Sensitivity
    {
        get => (float)File.GetValue("impostazioni", "sensibilita", 1f);
        set { File.SetValue("impostazioni", "sensibilita", value); File.Save(FilePath); }
    }
}
