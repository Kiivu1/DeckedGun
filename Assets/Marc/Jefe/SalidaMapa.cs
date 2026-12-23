using System.Collections;
using TMPro;
using UnityEngine;

// Salida de un mapa: una sala cerrada que solo se abre con la llave del jefe. Nada más cruzar la puerta se va al mapa siguiente.
//  - SelectorMapas saca al jefe en la última ronda del mapa.
//  - Al morir da la llave, que se guarda en ProgresoMapas hasta que se cambia de mapa.
//  - La puerta se abre con E (lo gestiona ZonasMapa), cuando ya no queda nadie de la ronda.
public class SalidaMapa : MonoBehaviour
{
    [Header("Jefe")]
    public GameObject prefabJefe;
    public Transform puntoJefe;           // En el suelo
    [Min(0.1f)] public float escalaJefe = 1f;  // Según lo alto que sea el techo. Con 1 mide unos 5 m
    [Min(0f)] public float distanciaMinima = 5f; // Si el jugador está más cerca, espera a que se aparte para no salirle encima

    [Header("Sala")]
    public PuertaMapa puerta;             // No va en la lista de ZonasMapa: ni se compra ni se rompe
    public BoxCollider paso;              // Ocupa toda la sala: al entrar en él se cambia de mapa
    public TMP_Text cartel;               // Dice cuál es el mapa siguiente

    [Header("Sonidos (opcional)")]
    public SoundData sonidoJefe;
    public SoundData sonidoLlave;

    private SelectorMapas selector;
    private ProgresoMapas progreso;
    private Transform jugador;
    private TMP_Text objetivo;
    private bool jefeSacado;

    public GameObject Jefe { get; private set; }
    public bool TieneLlave => progreso != null && progreso.Tiene(ClaveLlave(gameObject.scene.name));

    public static string ClaveLlave(string escena) => $"{escena}/llave";

    void Awake()
    {
        selector = FindFirstObjectByType<SelectorMapas>();
        GameObject j = GameObject.FindGameObjectWithTag("Player");
        if (j != null) jugador = j.transform;
        progreso = ProgresoMapas.DelJugador(j);

        Canvas canvas = Interfaz.Lienzo("ObjetivoCanvas", transform, 15);
        objetivo = Interfaz.Texto(canvas.transform, "", 34f, new Vector2(0f, -290f), new Vector2(1400f, 50f));
        objetivo.color = Interfaz.Amarillo;
        CajaTexto.Poner(objetivo, new Vector2(26f, 10f));
    }

    void Update()
    {
        if (selector == null || jugador == null) return;
        if (selector.Siguiente != null) cartel.text = selector.Siguiente.cardName;

        objetivo.text = Objetivo();
        if (puerta.Abierta && !selector.Cargando && DentroDelPaso()) selector.IrAlSiguiente();
    }

    string Objetivo()
    {
        if (!TieneLlave) return "";
        if (!selector.MapaTerminado) return "Tienes la llave: acaba la ronda para poder salir";
        return puerta.Abierta ? "Cruza la puerta para ir al siguiente mapa" : "Lleva la llave a la puerta dorada";
    }

    bool DentroDelPaso()
    {
        Vector3 p = paso.transform.InverseTransformPoint(jugador.position) - paso.center;
        return Mathf.Abs(p.x) < paso.size.x * 0.5f && Mathf.Abs(p.y) < paso.size.y * 0.5f && Mathf.Abs(p.z) < paso.size.z * 0.5f;
    }

    // Se puede llamar varias veces: solo sale una vez, y nunca si ya se tiene la llave
    public void SacarJefe()
    {
        if (jefeSacado || TieneLlave) return;
        jefeSacado = true;
        StartCoroutine(Aparecer());
    }

    IEnumerator Aparecer()
    {
        while (jugador != null && (jugador.position - puntoJefe.position).magnitude < distanciaMinima) yield return null;

        Jefe = Instantiate(prefabJefe, puntoJefe.position, puntoJefe.rotation, transform);
        Jefe.transform.localScale *= escalaJefe;
        Jefe.GetComponent<EnemyHealth>().OnDeath += AlMorirJefe;
        AudioManager.PlayAt(sonidoJefe, puntoJefe.position);
    }

    void AlMorirJefe(EnemyHealth jefe)
    {
        if (progreso != null) progreso.Guardar(ClaveLlave(gameObject.scene.name));
        AudioManager.Play(sonidoLlave);
        GestorPartida partida = selector != null ? selector.GetComponent<GestorPartida>() : null;
        if (partida != null) partida.Guardar();
    }

    // ---------- La puerta (ZonasMapa) ----------

    public bool SePuedeAbrir => TieneLlave && selector != null && selector.MapaTerminado;

    public string TextoPuerta()
    {
        if (SePuedeAbrir) return $"Pulsa <b>{GameInput.InteractKey}</b> para usar la llave";
        return TieneLlave ? "Acaba la ronda antes de salir" : "Cerrada. La llave la tiene el jefe de la última ronda";
    }
}
