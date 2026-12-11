using Godot;

// Caratteristiche fisse di un'arma (struttura dati, REQ-011).
// Ogni arma è un file .tres nella cartella weapons.
[GlobalClass]
public partial class WeaponData : Resource
{
    [Export] public WeaponType Type = WeaponType.Pistola;
    [Export] public int MagazineSize = 15;          // colpi per caricatore
    [Export] public float FireInterval = 0.2f;      // secondi minimi tra due colpi
    [Export] public bool Automatic = false;         // true: spara tenendo premuto
    [Export] public float ReloadTime = 1.5f;        // durata della ricarica in secondi
    [Export] public float Recoil = 0.05f;           // spostamento del modello a ogni colpo
    // Rinculo della visuale (REQ-012): gradi verso l'alto per colpo, spostamento laterale massimo, velocità di rientro.
    [Export] public float RecoilPitch = 1.5f;
    [Export] public float RecoilYaw = 0.3f;
    [Export] public float RecoilRecovery = 25f;
    [Export] public float RecoilDelay = 0.05f;   // pausa dopo il colpo prima che la visuale rientri (secondi)
    // Dispersione (REQ-012): gradi aggiunti a ogni colpo, massimo e velocità di ritorno (gradi al secondo).
    // Spray pattern (REQ-012_2): spostamento della visuale a ogni colpo di una raffica, sempre uguale
    // (X = gradi verso l'alto, Y = gradi verso destra). Vuoto = rinculo con RecoilPitch e RecoilYaw casuale.
    [Export] public Vector2[] SprayPattern = System.Array.Empty<Vector2>();
    [Export] public float SprayJitter = 0.08f;   // piccola variazione casuale per colpo, in gradi
    [Export] public float SpreadPerShot = 0.5f;
    [Export] public float SpreadMax = 1.2f;
    [Export] public float SpreadRecovery = 4f;
    [Export] public PackedScene Model;              // modello 3D in mano al giocatore
    [Export] public AudioStream ShotSound;
    [Export] public AudioStream ReloadSound;
    [Export] public AudioStream EmptySound;   // click a vuoto di questa arma (se vuoto si usa quello di Weapon)

    public string Name => Type.DisplayName();
}
