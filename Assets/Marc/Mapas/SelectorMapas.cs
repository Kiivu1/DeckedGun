using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Cada mapa es su propia escena. Esta escena (la principal) tiene el jugador, las oleadas y la interfaz,
// y el mapa se carga encima (carga aditiva). Así el jugador no se destruye y conserva armas, balas y monedas.
//
// Cada mapa se juega varias rondas seguidas. En la última sale el jefe, que da la llave de la sala de salida (SalidaMapa),
// y por ella se pasa siempre al siguiente mapa de la lista.
// Al cambiar, descarga el mapa actual, carga el nuevo, lleva al jugador a su inicio y cambia los spawns.
// Va en un objeto de la escena principal (GestorMapas).
public class SelectorMapas : MonoBehaviour
{
    [Header("Mapas (cada carta dice el nombre de su escena)")]
    public CardMapa mapaInicial;
    public List<CardMapa> mapas = new List<CardMapa>(); // En el orden en que se juegan. Después del último, el primero

    [Header("Opciones")]
    [Min(1)] public int rondasPorMapa = 5;  // Rondas seguidas en cada mapa

    [Tooltip("Uno por cada cambio de mapa, en este orden y vuelta a empezar. Si está vacío, sale la pantalla de carga normal")]
    public VideoCarga[] videosCarga;

    [Tooltip("Para probar: con la K se pasa al siguiente mapa de la lista en cualquier momento")]
    public bool saltarConK = true;

    private WaveManager oleadas;
    private GameObject jugador;
    private string escenaActual;
    private CardMapa cartaActual;
    private int rondasEnMapa; // Rondas completadas en el mapa actual
    private SalidaMapa salida; // La del mapa actual, o null si no tiene

    private bool cargando;

    public CardMapa MapaActual => cartaActual;
    public bool Cargando => cargando;
    public int RondasEnMapa => rondasEnMapa;
    public bool MapaTerminado => rondasEnMapa >= rondasPorMapa;
    public CardMapa Siguiente => mapas.Count > 0 ? mapas[(mapas.IndexOf(cartaActual) + 1) % mapas.Count] : null; // Después del último, el primero
    public int RondasAlEntrar { get; set; } // Al continuar una partida guardada: las que ya se habían jugado en el primer mapa

    // Al terminar de cargar un mapa
    public event System.Action AlCambiarMapa;

    void Awake()
    {
        jugador = GameObject.FindGameObjectWithTag("Player");
        oleadas = FindFirstObjectByType<WaveManager>();

        // La primera oleada espera a que esté cargado el primer mapa
        if (oleadas != null) oleadas.BloquearSiguienteOleada();
    }

    void Start()
    {
        if (oleadas != null)
        {
            oleadas.OnWaveStarted += AlEmpezarRonda;
            oleadas.OnWaveCompleted += AlAcabarRonda;
        }
        StartCoroutine(CambiarMapa(mapaInicial));
    }

    void OnDestroy()
    {
        if (oleadas == null) return;
        oleadas.OnWaveStarted -= AlEmpezarRonda;
        oleadas.OnWaveCompleted -= AlAcabarRonda;
    }

    void Update()
    {
        if (saltarConK && Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) SaltarMapa();
    }

    // Pasa al siguiente mapa de la lista (después del último, vuelve al primero). Lo que quede de ronda sigue en el nuevo
    void SaltarMapa()
    {
        if (cargando || mapas.Count == 0) return;
        if (Time.timeScale == 0f || PantallaGameOver.Activa) return; // Tienda u otro menú abierto, o el jugador ha muerto

        // CambiarMapa la desbloquea al terminar. Con el mapa terminado ya estaba bloqueada
        if (oleadas != null && !MapaTerminado) oleadas.BloquearSiguienteOleada();
        BloquearJugador(true);

        // Los enemigos del mapa viejo se quitan sin dar monedas. WaveManager los descuenta solo
        foreach (EnemyHealth enemigo in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)) Destroy(enemigo.gameObject);

        StartCoroutine(CambiarMapa(Siguiente));
    }

    // Al cruzar la sala de salida, con el mapa terminado. Lo tapa una pantalla de carga
    public void IrAlSiguiente()
    {
        if (cargando || !MapaTerminado || Siguiente == null || PantallaCarga.Activa) return;
        cargando = true;
        BloquearJugador(true);
        Cursor.visible = false;

        VideoCarga video = null;
        if (videosCarga != null && videosCarga.Length > 0) video = videosCarga[(ProgresoMapas.NivelDe(jugador) - 1) % videosCarga.Length];
        PantallaCarga.Tapar(CambiarMapa(Siguiente), video);
    }

    void AlEmpezarRonda(int ronda)
    {
        if (salida != null && rondasEnMapa == rondasPorMapa - 1) salida.SacarJefe();
    }

    void AlAcabarRonda(int ronda)
    {
        rondasEnMapa++;
        if (!MapaTerminado) return; // Se sigue en el mismo mapa

        oleadas.BloquearSiguienteOleada(); // La siguiente oleada espera a que se cambie de mapa
        if (salida != null) salida.SacarJefe(); // Normalmente ya ha salido al empezar la ronda
        else IrAlSiguiente();                   // Un mapa sin sala de salida pasa solo al siguiente
    }

    // Descarga el mapa actual, carga el nuevo y coloca al jugador. Funciona con el juego en pausa
    IEnumerator CambiarMapa(CardMapa carta)
    {
        if (carta == null || string.IsNullOrEmpty(carta.escena))
        {
            Debug.LogError($"{name}: la carta de mapa no tiene escena asignada.");
            yield break;
        }

        cargando = true;

        if (!string.IsNullOrEmpty(escenaActual))
        {
            Scene vieja = SceneManager.GetSceneByName(escenaActual);
            if (vieja.isLoaded) yield return SceneManager.UnloadSceneAsync(vieja);
            if (jugador != null) ProgresoMapas.DelJugador(jugador).Quitar(SalidaMapa.ClaveLlave(escenaActual)); // Si se vuelve, hay otro jefe
        }

        // Antes de cargarlo, para que el mapa ya lea el nivel nuevo
        if (jugador != null) ProgresoMapas.DelJugador(jugador).EntrarEnMapaNormal();

        yield return SceneManager.LoadSceneAsync(carta.escena, LoadSceneMode.Additive);
        escenaActual = carta.escena;
        cartaActual = carta;
        rondasEnMapa = RondasAlEntrar;
        RondasAlEntrar = 0;

        MapaJugable mapa = BuscarMapa(SceneManager.GetSceneByName(carta.escena));
        salida = mapa != null ? mapa.GetComponentInChildren<SalidaMapa>() : null;
        if (mapa == null)
        {
            Debug.LogError($"{name}: la escena {carta.escena} no tiene ningún MapaJugable.");
        }
        else
        {
            if (oleadas != null) oleadas.CambiarPuntosDeSpawn(mapa.puntosSpawn);
            ColocarJugador(mapa.puntoInicio);
        }

        // El juego sigue en pausa hasta que acaba el vídeo de carga, si lo hay
        yield return PantallaCarga.VerVideo();

        cargando = false;
        AlCambiarMapa?.Invoke();

        // Partida guardada con el mapa ya terminado: falta el jefe o la salida, y la oleada sigue esperando
        if (MapaTerminado && salida != null)
        {
            salida.SacarJefe();
            BloquearJugador(false);
            yield break;
        }

        BloquearJugador(false);
        if (oleadas != null) oleadas.DesbloquearSiguienteOleada();
    }

    MapaJugable BuscarMapa(Scene escena)
    {
        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            MapaJugable m = raiz.GetComponentInChildren<MapaJugable>();
            if (m != null) return m;
        }
        return null;
    }

    void ColocarJugador(Transform inicio)
    {
        if (jugador == null || inicio == null) return;

        // El CharacterController no deja mover al jugador de golpe si está activado
        CharacterController cc = jugador.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        jugador.transform.SetPositionAndRotation(inicio.position, inicio.rotation);
        if (cc != null) cc.enabled = true;
    }

    // Pausa el juego y quita los controles mientras se cambia de mapa
    void BloquearJugador(bool bloquear)
    {
        if (jugador != null)
        {
            PlayerMovement movimiento = jugador.GetComponent<PlayerMovement>();
            Camara camara = jugador.GetComponentInChildren<Camara>();
            InventoryCard inventario = jugador.GetComponentInChildren<InventoryCard>();
            if (movimiento != null) movimiento.enabled = !bloquear;
            if (camara != null) camara.enabled = !bloquear;
            if (inventario != null) inventario.enabled = !bloquear;
        }

        Cursor.lockState = bloquear ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = bloquear;
        Time.timeScale = bloquear ? 0f : 1f;
    }
}
