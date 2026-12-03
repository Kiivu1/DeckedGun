using System;
using UnityEngine;
using UnityEngine.Audio;

// Volúmenes que elige el jugador, uno por categoría, guardados en PlayerPrefs.
// El menú de ajustes solo tiene que usar GetVolume para colocar cada slider y SetVolume al moverlo:
//     slider.value = GameAudioSettings.GetVolume(AudioCategory.Music);
//     slider.onValueChanged.AddListener(v => GameAudioSettings.SetVolume(AudioCategory.Music, v));
// (Se llama GameAudioSettings porque UnityEngine.AudioSettings ya existe.)
public static class GameAudioSettings
{
    private const string PrefsPrefix = "Audio.Volume.";
    private const float MinVolume = 0.0001f; // Equivale a -80 dB, que es silencio en el mixer

    private static AudioMixer mixer;

    // Se lanza al cambiar un volumen (por si alguna UI quiere actualizarse)
    public static event Action<AudioCategory, float> OnVolumeChanged;

    // Nombre del parámetro expuesto en el mixer: MasterVolume, MusicVolume, SFXVolume, UIVolume
    public static string GetParameterName(AudioCategory category) => category + "Volume";

    // Volumen guardado, de 0 a 1 (1 si nunca se ha cambiado)
    public static float GetVolume(AudioCategory category)
    {
        return PlayerPrefs.GetFloat(PrefsPrefix + category, 1f);
    }

    // Cambia y guarda el volumen de una categoría (de 0 a 1). Se aplica al momento
    public static void SetVolume(AudioCategory category, float volume)
    {
        volume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefsPrefix + category, volume);
        Apply(category, volume);
        OnVolumeChanged?.Invoke(category, volume);
    }

    // Escribe los PlayerPrefs en disco. Llamarlo al cerrar el menú de ajustes
    // (no en cada movimiento del slider). Al salir del juego se llama solo
    public static void Save() => PlayerPrefs.Save();

    // El mixer trabaja en decibelios, no de 0 a 1: 1 → 0 dB, 0.5 → -6 dB, 0 → -80 dB
    public static float ToDecibels(float volume) => Mathf.Log10(Mathf.Max(volume, MinVolume)) * 20f;

    // Lo llama AudioManager en su Start. No sirve en Awake: Unity ignora SetFloat del mixer hasta el primer frame
    internal static void Initialize(AudioMixer audioMixer)
    {
        mixer = audioMixer;
        ApplyAll();
    }

    public static void ApplyAll()
    {
        foreach (AudioCategory category in Enum.GetValues(typeof(AudioCategory)))
        {
            Apply(category, GetVolume(category));
        }
    }

    private static void Apply(AudioCategory category, float volume)
    {
        if (mixer == null) return;

        if (!mixer.SetFloat(GetParameterName(category), ToDecibels(volume)))
        {
            Debug.LogWarning($"GameAudioSettings: el mixer {mixer.name} no tiene el parámetro expuesto '{GetParameterName(category)}'");
        }
    }
}
