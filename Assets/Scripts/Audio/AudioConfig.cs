using System;
using UnityEngine;
using UnityEngine.Audio;

// Configuración global del audio. Tiene que estar en Assets/Resources/AudioConfig.asset:
// el AudioManager la carga sola al arrancar el juego.
// Se crea (junto al mixer y los SoundData) con Tools > DeckedGun > Audio > Configurar audio.
[CreateAssetMenu(fileName = "AudioConfig", menuName = "Audio/Audio Config")]
public class AudioConfig : ScriptableObject
{
    public const string ResourcePath = "AudioConfig";

    [Tooltip("Mixer con los grupos Music, SFX y UI y los parámetros expuestos MasterVolume, MusicVolume, SFXVolume y UIVolume")]
    public AudioMixer mixer;

    [Tooltip("Cuántos efectos pueden sonar a la vez en total")]
    [Min(4)] public int poolSize = 24;

    [Header("Música")]
    public AudioClip combatMusic;   // Durante la oleada
    public AudioClip restMusic;     // Antes de la primera oleada y entre oleadas
    public AudioClip menuMusic;     // En escenas sin oleadas (menú principal, cuando exista)

    [Tooltip("Volumen base de la música, para equilibrarla con los efectos. El jugador la ajusta aparte con su slider")]
    [Range(0f, 1f)] public float musicVolume = 0.6f;

    [Tooltip("Segundos que tarda en pasar de una pista a otra")]
    [Min(0f)] public float musicFadeTime = 1.5f;

    [Header("Sonidos")]
    public GameSounds sounds = new GameSounds();
}

// Sonidos del juego. Las cartas de arma y los prefabs de enemigo pueden tener los suyos propios;
// si los dejan vacíos, se usan estos.
[Serializable]
public class GameSounds
{
    [Header("Armas")]
    public SoundData pistolShot;     // Todas las armas menos la escopeta
    public SoundData shotgunShot;
    public SoundData weaponSwitch;
    public SoundData cardDepleted;   // Una carta se queda sin munición y desaparece
    public SoundData reloadStart;    // Empieza la recarga (sacar el cargador / abrir el arma)
    public SoundData reloadShell;    // Cada bala que se mete en las armas que recargan de 1 en 1
    public SoundData reloadEnd;      // Termina la recarga (meter el cargador y montar el arma)

    [Header("Enemigos (por defecto)")]
    public SoundData enemyHurt;
    public SoundData enemyDeath;
    public SoundData enemyAttack;

    [Header("Jugador")]
    public SoundData playerHurt;
    public SoundData playerDeath;
    public SoundData playerHeal;
    public SoundData playerJump;
    public SoundData playerLand;
    public SoundData playerFootstep;

    [Header("Oleadas")]
    public SoundData waveStart;
    public SoundData waveComplete;

    [Header("Tienda")]
    public SoundData shopOpen;
    public SoundData shopClose;
    public SoundData purchaseSuccess;
    public SoundData purchaseFail;
    public SoundData coinsGained;

    [Header("Interfaz")]
    public SoundData buttonHover;
    public SoundData buttonClick;

    // Disparo por defecto según el tipo de arma
    public SoundData GetShot(WeaponType type)
    {
        return type == WeaponType.Shotgun ? shotgunShot : pistolShot;
    }
}
