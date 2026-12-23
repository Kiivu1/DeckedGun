using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Cada mapa es su propia escena. Esta escena (la principal) tiene el jugador, las oleadas y la interfaz,
// y el mapa se carga encima (carga aditiva). Así el jugador no se destruye y conserva armas, balas y monedas.
//
// Cada mapa se juega varias rondas seguidas (los bonus, solo una). En la última sale el jefe, que da la llave de la sala
// de salida (SalidaMapa), y por ella se pasa al siguiente mapa de la lista.
// Si el mapa no tiene sala de salida, al terminar enseña cartas para elegir el siguiente: 3 mapas normales al azar y,
// además, las cartas bonus que tenga el jugador (compradas en la tienda).
// Al cambiar, descarga el mapa actual, carga el nuevo, lleva al jugador a su inicio y cambia los spawns.
// Va en un objeto de la escena principal (GestorMapas). La interfaz se crea sola por código.
public class SelectorMapas : MonoBehaviour
{
    [Header("Mapas (cada carta dice el nombre de su escena)")]
    public CardMapa mapaInicial;
    public List<CardMapa> mapas = new List<CardMapa>();      // Normales: salen al azar
    public List<CardMapa> mapasBonus = new List<CardMapa>(); // Bonus: solo si tienes su carta

    [Header("Opciones")]
    [Min(1)] public int cartasAElegir = 3;
    [Min(1)] public int rondasPorMapa = 5;  // Rondas seguidas en un mapa normal antes de elegir otro
    [Min(1)] public int rondasPorBonus = 1; // Rondas seguidas en un mapa bonus
    public float esperaTrasRonda = 1.5f; // Segundos (reales) antes de enseñar las cartas, para ver el aviso de ronda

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

    private GameObject panel;
    private Transform filaCartas;
    private bool abierto;
    private bool cargando;
    private bool esperandoCartas; // Ha acabado la última ronda y las cartas están a punto de salir

    public CardMapa MapaActual => cartaActual;
    public bool Cargando => cargando;
    public int RondasEnMapa => rondasEnMapa;
    public bool MapaTerminado => rondasEnMapa >= RondasDelMapa;
    public CardMapa Siguiente => mapas.Count > 0 ? mapas[(mapas.IndexOf(cartaActual) + 1) % mapas.Count] : null; // Después del último, el primero
    private int RondasDelMapa => mapasBonus.Contains(cartaActual) ? rondasPorBonus : rondasPorMapa;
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
        CrearUI();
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
        if (cargando || esperandoCartas || mapas.Count == 0) return;
        if (Time.timeScale == 0f && !abierto) return; // Tienda u otro menú abierto

        if (abierto)
        {
            abierto = false;
            panel.SetActive(false);
        }
        else
        {
            // CambiarMapa la desbloquea al terminar. Con el mapa terminado ya estaba bloqueada
            if (oleadas != null && !MapaTerminado) oleadas.BloquearSiguienteOleada();
            BloquearJugador(true);
        }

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
        if (salida != null && rondasEnMapa == RondasDelMapa - 1) salida.SacarJefe();
    }

    void AlAcabarRonda(int ronda)
    {
        rondasEnMapa++;
        if (!MapaTerminado) return; // Se sigue en el mismo mapa

        oleadas.BloquearSiguienteOleada(); // La siguiente oleada espera a que se cambie de mapa
        if (salida != null)
        {
            salida.SacarJefe(); // Normalmente ya ha salido al empezar la ronda
            return;
        }
        esperandoCartas = true;
        StartCoroutine(AbrirTrasEspera());
    }

    IEnumerator AbrirTrasEspera()
    {
        yield return new WaitForSecondsRealtime(esperaTrasRonda);
        esperandoCartas = false;
        Abrir();
    }

    void Abrir()
    {
        // Borra las cartas de la vez anterior
        foreach (Transform hijo in filaCartas) Destroy(hijo.gameObject);

        // 3 mapas normales al azar
        List<CardMapa> baraja = new List<CardMapa>(mapas);
        for (int i = baraja.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (baraja[i], baraja[j]) = (baraja[j], baraja[i]);
        }
        for (int i = 0; i < Mathf.Min(cartasAElegir, baraja.Count); i++)
        {
            if (baraja[i] != null) CrearCarta(baraja[i], false);
        }

        // Una carta por cada bonus que tenga el jugador
        CartasBonus bonus = CartasBonus.DelJugador(jugador);
        foreach (CardMapa carta in mapasBonus)
        {
            if (carta == null) continue;
            int cuantas = bonus != null ? bonus.Cuantas(carta) : 0;
            if (cuantas > 0) CrearCarta(carta, true, cuantas);
        }

        abierto = true;
        panel.SetActive(true);
        BloquearJugador(true);
    }

    void Elegir(CardMapa carta, bool esBonus)
    {
        if (!abierto || cargando) return;

        if (esBonus)
        {
            CartasBonus bonus = CartasBonus.DelJugador(jugador);
            if (bonus == null || !bonus.Gastar(carta)) return;
        }

        abierto = false;
        panel.SetActive(false);
        StartCoroutine(CambiarMapa(carta));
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
        if (!mapasBonus.Contains(carta) && jugador != null) ProgresoMapas.DelJugador(jugador).EntrarEnMapaNormal();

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

        // Partida guardada con el mapa ya terminado: falta el jefe, la salida o elegir carta, y la oleada sigue esperando
        if (MapaTerminado)
        {
            if (salida == null) Abrir();
            else
            {
                salida.SacarJefe();
                BloquearJugador(false);
            }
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

    // Igual que la tienda: pausa el juego y deja usar el ratón mientras eliges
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

    // ---------- Creación de la interfaz por código ----------

    void CrearUI()
    {
        GameObject canvasGO = new GameObject("SelectorMapasCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120; // Por encima de todo

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        panel = new GameObject("Selector", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGO.transform, false);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
        Estirar(panel.GetComponent<RectTransform>());

        TMP_Text titulo = CrearTexto(panel.transform, "ELIGE EL SIGUIENTE MAPA", 60);
        titulo.fontStyle = FontStyles.Bold;
        RectTransform rtTitulo = titulo.rectTransform;
        rtTitulo.anchorMin = rtTitulo.anchorMax = rtTitulo.pivot = new Vector2(0.5f, 1f);
        rtTitulo.anchoredPosition = new Vector2(0, -120);
        rtTitulo.sizeDelta = new Vector2(1400, 90);

        GameObject fila = new GameObject("Cartas", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        fila.transform.SetParent(panel.transform, false);
        RectTransform rtFila = fila.GetComponent<RectTransform>();
        rtFila.anchorMin = rtFila.anchorMax = rtFila.pivot = new Vector2(0.5f, 0.5f);
        rtFila.anchoredPosition = new Vector2(0, -20);
        rtFila.sizeDelta = new Vector2(1700, 420);

        HorizontalLayoutGroup layout = fila.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 40;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        filaCartas = fila.transform;

        panel.SetActive(false);
    }

    void CrearCarta(CardMapa carta, bool esBonus, int cuantas = 0)
    {
        Color colorBorde = esBonus ? new Color(1f, 0.84f, 0.29f) : new Color(1f, 1f, 1f, 0.35f);

        GameObject go = new GameObject(carta.cardName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        go.transform.SetParent(filaCartas, false);
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 400);
        go.GetComponent<Image>().color = esBonus ? new Color(0.25f, 0.2f, 0.08f, 1f) : new Color(0.15f, 0.15f, 0.2f, 1f);
        Outline borde = go.GetComponent<Outline>();
        borde.effectColor = colorBorde;
        borde.effectDistance = new Vector2(4, -4);
        go.GetComponent<Button>().onClick.AddListener(() => Elegir(carta, esBonus));

        string etiqueta = esBonus ? $"<color=#FFD54A>BONUS</color>  <size=70%>(tienes {cuantas})</size>" : "<color=#AAAAAA>MAPA</color>";
        TMP_Text texto = CrearTexto(go.transform,
            $"<size=24>{etiqueta}</size>\n\n<b>{carta.cardName}</b>\n\n<size=24>{carta.cardDesc}</size>", 38);
        texto.alignment = TextAlignmentOptions.Top;
        RectTransform rt = texto.rectTransform;
        Estirar(rt);
        rt.offsetMin = new Vector2(20, 20);
        rt.offsetMax = new Vector2(-20, -30);
    }

    TMP_Text CrearTexto(Transform padre, string contenido, float tamano)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(padre, false);
        TextMeshProUGUI texto = go.GetComponent<TextMeshProUGUI>();
        texto.text = contenido;
        texto.fontSize = tamano;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = Color.white;
        texto.raycastTarget = false;
        return texto;
    }

    void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
