using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

public enum MusicTrack
{
    None,
    Menu,
    Rest,
    Combat
}

// Música de fondo con fundido entre pistas. Usa dos AudioSource: mientras uno baja, el otro sube.
// Lo crea el AudioManager (va en su mismo objeto). Desde otro script: AudioManager.Music.Play(MusicTrack.Combat)
public class MusicManager : MonoBehaviour
{
    private readonly AudioSource[] sources = new AudioSource[2];
    private int activeSource;
    private AudioConfig config;
    private Coroutine fadeRoutine;

    public MusicTrack CurrentTrack { get; private set; } = MusicTrack.None;

    private float BaseVolume => config != null ? config.musicVolume : 0.6f;
    private float DefaultFadeTime => config != null ? config.musicFadeTime : 1.5f;

    internal void Initialize(AudioConfig audioConfig, AudioMixerGroup musicGroup)
    {
        config = audioConfig;

        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 0; // Máxima prioridad: la música nunca se corta por falta de voces
            source.volume = 0f;
            source.outputAudioMixerGroup = musicGroup;
            sources[i] = source;
        }
    }

    // Cambia a la pista indicada (no hace nada si ya está sonando)
    public void Play(MusicTrack track)
    {
        if (track == CurrentTrack) return;

        CurrentTrack = track;
        PlayClip(GetClip(track));
    }

    // Para la música con un fundido
    public void Stop()
    {
        CurrentTrack = MusicTrack.None;
        PlayClip(null);
    }

    // Cambia a cualquier clip con un fundido. Con null, la música se apaga
    public void PlayClip(AudioClip clip, float fadeTime = -1f)
    {
        if (fadeTime < 0f) fadeTime = DefaultFadeTime;

        AudioSource current = sources[activeSource];

        // Si es la misma pista (por ejemplo, la misma música para descanso y combate), sigue sin cortes
        if (clip != null && current.clip == clip && current.isPlaying) return;
        if (clip == null && !current.isPlaying) return;

        activeSource = 1 - activeSource;
        AudioSource next = sources[activeSource];
        next.Stop();
        next.clip = clip;
        next.volume = 0f;
        if (clip != null) next.Play();

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(Crossfade(current, next, fadeTime));
    }

    AudioClip GetClip(MusicTrack track)
    {
        if (config == null) return null;

        switch (track)
        {
            case MusicTrack.Menu: return config.menuMusic;
            case MusicTrack.Rest: return config.restMusic;
            case MusicTrack.Combat: return config.combatMusic;
            default: return null;
        }
    }

    // Usa tiempo sin escalar: la tienda pone timeScale a 0 y el fundido se quedaría congelado
    IEnumerator Crossfade(AudioSource from, AudioSource to, float duration)
    {
        float fromStart = from.volume;
        float target = to.clip != null ? BaseVolume : 0f;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            from.volume = Mathf.Lerp(fromStart, 0f, k);
            to.volume = Mathf.Lerp(0f, target, k);
            yield return null;
        }

        from.Stop();
        from.volume = 0f;
        to.volume = target;
        fadeRoutine = null;
    }
}
