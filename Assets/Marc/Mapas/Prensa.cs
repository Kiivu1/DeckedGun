using System.Collections;
using UnityEngine;

// Trampa del Paso de la Prensa. Se paga en una palanca y durante unos segundos la prensa golpea el suelo:
// aplasta a los enemigos (sin dar puntos) y también hace daño al jugador. Una luz avisa antes de cada golpe.
// De cobrar y de las palancas se encarga ZonasMapa.
public class Prensa : MonoBehaviour
{
    [Header("Piezas")]
    public Transform cabezal;            // Lo que baja. Su posición en la escena es la de reposo
    public Collider[] palancas;
    public Light luzAviso;
    public Renderer[] pilotos;           // Se encienden con la luz de aviso

    [Header("Uso")]
    [Min(0)] public int precio = 15;
    [Min(0f)] public float duracion = 20f;
    [Min(0f)] public float recarga = 60f; // Segundos de espera al terminar

    [Header("Golpes")]
    [Min(0.5f)] public float tiempoEntreGolpes = 3f;
    [Min(0f)] public float tiempoAviso = 1f;     // Cuánto antes del golpe se enciende la luz
    [Min(0.02f)] public float tiempoBajada = 0.12f;
    [Min(0.02f)] public float tiempoSubida = 0.9f;
    public float recorrido = 3.1f;               // Metros que baja el cabezal
    public Vector3 centroZona = new Vector3(0f, 2.2f, 0f);  // Zona que aplasta, respecto a este objeto
    public Vector3 tamanoZona = new Vector3(4f, 4.4f, 4.6f);
    [Min(0f)] public float danoJugador = 40f;

    [Header("Sonidos (opcional)")]
    public SoundData sonidoAviso;
    public SoundData sonidoGolpe;

    [Header("Pilotos")]
    public Color pilotoApagado = new Color(0.25f, 0.03f, 0.04f);
    public Color pilotoEncendido = new Color(1f, 0.12f, 0.08f);

    private Vector3 reposo;
    private float finRecarga;

    private Bounds Zona => new Bounds(transform.position + centroZona, tamanoZona);

    public bool EnMarcha { get; private set; }
    public float SegundosRecarga => Mathf.Max(0f, finRecarga - Time.time);
    public bool Lista => !EnMarcha && SegundosRecarga <= 0f;

    void Awake()
    {
        reposo = cabezal.position;
        Aviso(false);
    }

    public void Activar()
    {
        if (Lista) StartCoroutine(Funcionar());
    }

    IEnumerator Funcionar()
    {
        EnMarcha = true;
        float inicio = Time.time;

        for (float golpe = tiempoEntreGolpes; golpe <= duracion; golpe += tiempoEntreGolpes)
        {
            yield return new WaitUntil(() => Time.time >= inicio + golpe - tiempoAviso);
            Aviso(true);
            AudioManager.PlayAt(sonidoAviso, Zona.center);

            yield return new WaitUntil(() => Time.time >= inicio + golpe);
            yield return Mover(reposo, reposo + Vector3.down * recorrido, tiempoBajada);
            Aplastar();
            Aviso(false);
            yield return Mover(cabezal.position, reposo, tiempoSubida);
        }

        yield return new WaitUntil(() => Time.time >= inicio + duracion);
        EnMarcha = false;
        finRecarga = Time.time + recarga;
    }

    IEnumerator Mover(Vector3 desde, Vector3 hasta, float segundos)
    {
        for (float t = 0f; t < segundos; t += Time.deltaTime)
        {
            cabezal.position = Vector3.Lerp(desde, hasta, t / segundos);
            yield return null;
        }
        cabezal.position = hasta;
    }

    void Aplastar()
    {
        AudioManager.PlayAt(sonidoGolpe, Zona.center);
        Bounds zona = Zona;

        foreach (EnemyHealth enemigo in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!zona.Contains(enemigo.transform.position) || enemigo.GetComponent<JefeMapa>() != null) continue;

            // Las bajas de la prensa no dan puntos: sirve para salvarse, no para ganar monedas
            RecompensaPuntos recompensa = enemigo.GetComponent<RecompensaPuntos>();
            if (recompensa != null) recompensa.enabled = false;
            enemigo.TakeDamage(enemigo.CurrentHealth);
        }

        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador != null && zona.Contains(jugador.transform.position))
        {
            PlayerHealth vida = jugador.GetComponent<PlayerHealth>();
            if (vida != null) vida.TakeDamage(danoJugador);
        }
    }

    void Aviso(bool encendido)
    {
        if (luzAviso != null) luzAviso.enabled = encendido;
        foreach (Renderer piloto in pilotos)
        {
            if (piloto != null) piloto.material.color = encendido ? pilotoEncendido : pilotoApagado;
        }
    }

    // Dibuja la zona de golpe en la vista Scene
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(Zona.center, Zona.size);
    }
}
