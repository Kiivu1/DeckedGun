using UnityEngine;
using UnityEngine.Audio;

// Describe un sonido: qué clips usa, por qué grupo del mixer sale y cómo varía cada vez que suena.
// Se crea con clic derecho > Create > Audio > Sound Data y se reproduce con AudioManager.Play / PlayAt.
[CreateAssetMenu(fileName = "SoundData", menuName = "Audio/Sound Data")]
public class SoundData : ScriptableObject
{
    [Tooltip("Si hay varios, cada vez se elige uno al azar (así no suena siempre igual)")]
    public AudioClip[] clips;

    [Header("Salida")]
    [Tooltip("Grupo del mixer por el que sale y, por tanto, qué slider de volumen le afecta")]
    public AudioCategory category = AudioCategory.SFX;

    [Tooltip("Opcional: un grupo concreto del mixer. Si está vacío se usa el de la categoría")]
    public AudioMixerGroup outputOverride;

    [Header("Volumen y tono")]
    [Range(0f, 1f)] public float volume = 1f;

    [Tooltip("Tono mínimo (x) y máximo (y). Un poco de variación evita que los sonidos repetidos cansen")]
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);

    [Header("3D")]
    [Tooltip("Si está activo y se reproduce con PlayAt, suena desde esa posición (más bajo cuanto más lejos)")]
    public bool spatial;
    [Min(0f)] public float minDistance = 2f;   // Hasta esta distancia se oye a volumen completo
    [Min(0f)] public float maxDistance = 30f;  // A partir de aquí ya no baja más

    [Header("Límites")]
    [Tooltip("Copias de este sonido que pueden sonar a la vez. Evita saturar con muchos enemigos")]
    [Min(1)] public int maxSimultaneous = 4;

    [Tooltip("Segundos mínimos entre dos reproducciones (0 = sin límite). Útil si varias balas impactan en el mismo frame")]
    [Min(0f)] public float minInterval = 0f;

    // Devuelve un clip al azar, o null si no hay ninguno asignado
    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0) return null;
        if (clips.Length == 1) return clips[0];

        // Empieza en una posición al azar y devuelve el primero que no esté vacío
        int start = Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip clip = clips[(start + i) % clips.Length];
            if (clip != null) return clip;
        }
        return null;
    }
}
