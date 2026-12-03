using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// Punto único para reproducir efectos de sonido. No hay que ponerlo en ninguna escena:
// se crea solo al arrancar el juego, carga Resources/AudioConfig y sobrevive a los cambios
// de escena (por eso el sonido de muerte del jugador no se corta al recargar).
//
// Uso desde cualquier script:
//     AudioManager.Play(AudioManager.Sounds.playerJump);              // 2D (se oye igual en todas partes)
//     AudioManager.PlayAt(AudioManager.Sounds.enemyDeath, posicion);  // 3D (desde un punto del mundo)
//
// Los sonidos salen de un grupo fijo de AudioSources que se reutilizan, así no se crea un objeto
// por cada disparo y un sonido sigue sonando aunque se destruya quien lo lanzó (un enemigo al morir).
public class AudioManager : MonoBehaviour
{
    private static AudioManager instance;
    private static readonly GameSounds emptySounds = new GameSounds();

    private AudioConfig config;
    private MusicManager music;
    private AudioMixerGroup musicGroup;
    private AudioMixerGroup sfxGroup;
    private AudioMixerGroup uiGroup;

    // Pool de fuentes de sonido y qué está sonando en cada una
    private AudioSource[] pool;
    private SoundData[] poolData;
    private float[] poolStartTime;

    private readonly Dictionary<SoundData, float> lastPlayTime = new Dictionary<SoundData, float>();
    private readonly HashSet<SoundData> warnedWithoutClips = new HashSet<SoundData>();

    private WaveManager currentWaves;

    // Sonidos del AudioConfig. Nunca es null: si no hay config, devuelve uno vacío (no suena nada)
    public static GameSounds Sounds =>
        instance != null && instance.config != null ? instance.config.sounds : emptySounds;

    public static MusicManager Music => instance != null ? instance.music : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void CreateInstance()
    {
        if (instance != null) return;

        GameObject managerObject = new GameObject("AudioManager");
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<AudioManager>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        config = Resources.Load<AudioConfig>(AudioConfig.ResourcePath);
        if (config == null)
        {
            Debug.LogWarning("AudioManager: no existe Resources/AudioConfig. El juego no tendrá sonido. " +
                             "Créalo con Tools > DeckedGun > Audio > Configurar audio.");
        }
        else if (config.mixer == null)
        {
            Debug.LogWarning("AudioManager: el AudioConfig no tiene mixer asignado. Sonará, pero los volúmenes por categoría no funcionarán.");
        }

        FindMixerGroups();
        CreatePool(config != null ? config.poolSize : 24);

        music = gameObject.AddComponent<MusicManager>();
        music.Initialize(config, musicGroup);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start()
    {
        GameAudioSettings.Initialize(config != null ? config.mixer : null);
        ConnectToScene();
    }

    void OnDestroy()
    {
        if (instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        DisconnectWaves();
        instance = null;
    }

    void OnApplicationQuit()
    {
        GameAudioSettings.Save();
    }

    // ---------- API pública ----------

    // Sonido 2D: se oye igual esté donde esté el jugador (disparos propios, interfaz, avisos)
    public static void Play(SoundData sound)
    {
        if (instance != null) instance.PlaySound(sound, null);
    }

    // Sonido en una posición del mundo. Es 3D si el SoundData tiene activado "spatial"
    public static void PlayAt(SoundData sound, Vector3 position)
    {
        if (instance != null) instance.PlaySound(sound, position);
    }

    // ---------- Efectos ----------

    void PlaySound(SoundData sound, Vector3? position)
    {
        if (sound == null) return;

        AudioClip clip = sound.PickClip();
        if (clip == null)
        {
            // Avisa una sola vez por SoundData, no en cada disparo
            if (warnedWithoutClips.Add(sound))
                Debug.LogWarning($"AudioManager: '{sound.name}' no tiene clips asignados", sound);
            return;
        }

        float now = Time.unscaledTime;
        if (sound.minInterval > 0f && lastPlayTime.TryGetValue(sound, out float last) && now - last < sound.minInterval)
            return;

        if (CountPlaying(sound) >= sound.maxSimultaneous) return;

        int index = GetFreeSourceIndex();
        AudioSource source = pool[index];

        bool is3D = sound.spatial && position.HasValue;

        source.Stop();
        source.clip = clip;
        source.outputAudioMixerGroup = sound.outputOverride != null ? sound.outputOverride : GetGroup(sound.category);
        source.volume = sound.volume;
        source.pitch = Random.Range(sound.pitchRange.x, sound.pitchRange.y);
        source.spatialBlend = is3D ? 1f : 0f;
        source.minDistance = sound.minDistance;
        source.maxDistance = Mathf.Max(sound.maxDistance, sound.minDistance);
        source.transform.position = is3D ? position.Value : transform.position;
        source.Play();

        poolData[index] = sound;
        poolStartTime[index] = now;
        lastPlayTime[sound] = now;
    }

    int CountPlaying(SoundData sound)
    {
        int count = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (poolData[i] == sound && pool[i].isPlaying) count++;
        }
        return count;
    }

    // Una fuente libre o, si todas están sonando, la que lleva más tiempo
    int GetFreeSourceIndex()
    {
        int oldest = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].isPlaying) return i;
            if (poolStartTime[i] < poolStartTime[oldest]) oldest = i;
        }
        return oldest;
    }

    void CreatePool(int size)
    {
        pool = new AudioSource[size];
        poolData = new SoundData[size];
        poolStartTime = new float[size];

        for (int i = 0; i < size; i++)
        {
            // Cada fuente en su propio hijo, para poder moverla a la posición de un sonido 3D
            GameObject child = new GameObject($"SFX Source {i}");
            child.transform.SetParent(transform, false);

            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            pool[i] = source;
        }
    }

    // ---------- Mixer ----------

    void FindMixerGroups()
    {
        if (config == null || config.mixer == null) return;

        musicGroup = FindGroup("Music");
        sfxGroup = FindGroup("SFX");
        uiGroup = FindGroup("UI");
    }

    AudioMixerGroup FindGroup(string groupName)
    {
        foreach (AudioMixerGroup group in config.mixer.FindMatchingGroups(groupName))
        {
            if (group.name == groupName) return group;
        }

        Debug.LogWarning($"AudioManager: el mixer {config.mixer.name} no tiene un grupo llamado '{groupName}'");
        return null;
    }

    AudioMixerGroup GetGroup(AudioCategory category)
    {
        switch (category)
        {
            case AudioCategory.Music: return musicGroup;
            case AudioCategory.UI: return uiGroup;
            case AudioCategory.SFX: return sfxGroup;
            default: return null; // Master: sale directo, sin grupo
        }
    }

    // ---------- Oleadas y música ----------

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ConnectToScene();
    }

    // Busca el WaveManager de la escena y se suscribe a sus eventos.
    // Si la escena no tiene oleadas (por ejemplo, un menú) pone la música de menú
    void ConnectToScene()
    {
        WaveManager waves = FindAnyObjectByType<WaveManager>();
        if (waves != null && waves == currentWaves) return;

        DisconnectWaves();
        currentWaves = waves;

        if (waves != null)
        {
            waves.OnWaveStarted += HandleWaveStarted;
            waves.OnWaveCompleted += HandleWaveCompleted;
            music.Play(MusicTrack.Rest); // Hasta que empiece la primera oleada
        }
        else
        {
            music.Play(MusicTrack.Menu);
        }
    }

    void DisconnectWaves()
    {
        if (currentWaves == null) return;

        currentWaves.OnWaveStarted -= HandleWaveStarted;
        currentWaves.OnWaveCompleted -= HandleWaveCompleted;
        currentWaves = null;
    }

    void HandleWaveStarted(int wave)
    {
        Play(Sounds.waveStart);
        music.Play(MusicTrack.Combat);
    }

    void HandleWaveCompleted(int wave)
    {
        Play(Sounds.waveComplete);
        music.Play(MusicTrack.Rest);
    }
}
