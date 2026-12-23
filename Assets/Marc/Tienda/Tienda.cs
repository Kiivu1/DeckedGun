using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Plataforma tienda: al subirte encima se abre una pantalla con las cartas en venta.
// Se pone en un objeto con collider normal (ej. un Cube aplanado). La zona que detecta
// al jugador encima y la interfaz se crean solas por código.
[RequireComponent(typeof(Collider))]
public class Tienda : MonoBehaviour
{
    // Un paquete de balas de reserva que se vende en la tienda
    [System.Serializable]
    public class PaqueteMunicion
    {
        public TipoMunicion tipo;
        [Min(1)] public int balas = 10;
        [Min(0)] public int precio = 20;
    }

    // Una mejora temporal que se vende en la tienda
    [System.Serializable]
    public class BuffEnVenta
    {
        public TipoBuff tipo;
        [Min(0)] public int precio = 50;
        [Min(1f)] public float segundos = 150f;
    }

    [Header("Productos")]
    public List<CardWeapon> productos = new List<CardWeapon>(); // El precio de cada carta es su cardValue. Las armas que ya tienes no salen

    public List<PaqueteMunicion> municion = new List<PaqueteMunicion>()
    {
        new PaqueteMunicion { tipo = TipoMunicion.Gun,       balas = 12, precio = 15 },
        new PaqueteMunicion { tipo = TipoMunicion.Revolver,  balas = 6,  precio = 20 },
        new PaqueteMunicion { tipo = TipoMunicion.Cartuchos, balas = 5,  precio = 25 },
    };

    public List<CardMapa> cartasBonus = new List<CardMapa>(); // Cartas de mapa bonus (se guardan y se usan al elegir mapa)

    // El doble de monedas no se vende: solo toca en la tragaperras
    public List<BuffEnVenta> buffs = new List<BuffEnVenta>()
    {
        new BuffEnVenta { tipo = TipoBuff.Velocidad,      precio = 40 },
        new BuffEnVenta { tipo = TipoBuff.Regeneracion,   precio = 50 },
        new BuffEnVenta { tipo = TipoBuff.CargadorLleno,  precio = 60 },
    };

    [Min(0)] public int extraBuffPorMapa = 10; // Lo que sube el precio de cada buff por cada mapa superado

    [Header("Opciones")]
    public bool pausarJuego = true;      // Congela el juego (enemigos incluidos) mientras la tienda está abierta
    public float alturaDeteccion = 1f;   // Altura de la zona encima de la plataforma que detecta al jugador

    // Componentes del jugador que está encima
    private Monedero monedero;
    private InventoryCard inventario;
    private PlayerMovement movimiento;

    private bool abierta = false;

    // Interfaz
    private GameObject panel;
    private TMP_Text textoMonedas;
    private TMP_Text textoMensaje;
    private Button botonCerrar;
    private readonly List<(CardWeapon carta, Button boton)> casillas = new List<(CardWeapon, Button)>();
    private readonly List<(PaqueteMunicion paquete, Button boton)> casillasMunicion = new List<(PaqueteMunicion, Button)>();
    private readonly List<(CardMapa carta, Button boton)> casillasBonus = new List<(CardMapa, Button)>();

    private readonly List<(BuffEnVenta buff, Button boton)> casillasBuffs = new List<(BuffEnVenta, Button)>();

    public bool EstaAbierta => abierta;

#if UNITY_EDITOR
    // Armas que se ponen solas en la tienda si la lista de productos está vacía.
    // El precio de cada una se cambia en su asset, en el campo "Card Value".
    private static readonly string[] armasPorDefecto =
    {
        "Assets/Ivan/Card/ScriptableObjects/CardNormal.asset",  // Normal (50 monedas)
        "Assets/Ivan/Card/ScriptableObjects/CardShotgun.asset", // Shotgun (100 monedas)
    };

    // Solo en el editor: rellena la lista de productos con las armas por defecto
    void OnValidate()
    {
        if (Application.isPlaying || productos.Count > 0) return;

        foreach (string ruta in armasPorDefecto)
        {
            CardWeapon arma = UnityEditor.AssetDatabase.LoadAssetAtPath<CardWeapon>(ruta);
            if (arma != null) productos.Add(arma);
        }

        if (productos.Count > 0) UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    void Awake()
    {
        CrearZonaDeteccion();
        CrearUI();
    }

    void Update()
    {
        // Esc (o Start en el mando) cierra la tienda. Acción System/Pause en Assets/InputSystem_Actions.inputactions
        if (abierta && GameInput.Pause.WasPressedThisFrame())
        {
            Cerrar();
            return;
        }

        // El mando navega desde el botón seleccionado. Si se pierde (al comprar un arma su casilla
        // desaparece, o un clic en el fondo), se vuelve a seleccionar el botón de cerrar
        if (abierta)
        {
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || !sel.activeInHierarchy) SeleccionarCerrar();
        }
    }

    void SeleccionarCerrar()
    {
        EventSystem.current.SetSelectedGameObject(botonCerrar.gameObject);
    }

    // La UI necesita un EventSystem para recibir el mando y los clics. Si la escena no tiene, se crea uno
    static void AsegurarEventSystem()
    {
        if (EventSystem.current != null) return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        EventSystem.current = eventSystem.GetComponent<EventSystem>();
    }

    // Al subirse a la plataforma se abre la tienda
    void OnTriggerEnter(Collider other)
    {
        // Solo cuenta el CharacterController del jugador (no su hitbox ni otros colliders)
        if (!(other is CharacterController)) return;

        PlayerMovement jugador = other.GetComponent<PlayerMovement>();
        if (jugador == null) return;

        movimiento = jugador;
        inventario = jugador.GetComponentInChildren<InventoryCard>();
        monedero = jugador.GetComponent<Monedero>();
        if (monedero == null) monedero = jugador.gameObject.AddComponent<Monedero>();

        Abrir();
    }

    // Para volver a abrirla hay que bajarse y volver a subir
    void OnTriggerExit(Collider other)
    {
        if (!(other is CharacterController) || other.GetComponent<PlayerMovement>() != movimiento) return;

        Cerrar();
    }

    void OnDisable()
    {
        // Si la tienda desaparece estando abierta, devuelve el control al jugador
        Cerrar();
    }

    void Abrir()
    {
        if (abierta) return;

        abierta = true;
        panel.SetActive(true);
        AudioManager.Play(AudioManager.Sounds.shopOpen);
        textoMensaje.text = "";
        ActualizarUI();

        // Bloquea moverse, mirar y disparar mientras se compra (Esc sigue funcionando para cerrar)
        GameInput.Block(this);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pausarJuego) Time.timeScale = 0f;

        AsegurarEventSystem();
        SeleccionarCerrar();
    }

    void Cerrar()
    {
        if (!abierta) return;

        abierta = false;
        if (panel != null) panel.SetActive(false);
        AudioManager.Play(AudioManager.Sounds.shopClose);

        GameInput.Unblock(this);

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (pausarJuego) Time.timeScale = 1f;
    }

    void Comprar(CardWeapon carta)
    {
        if (monedero == null || inventario == null)
        {
            textoMensaje.text = "Error: el jugador no tiene InventoryCard";
            return;
        }

        if (monedero.Gastar(carta.cardValue))
        {
            inventario.AnadirCarta(carta);
            textoMensaje.text = $"Has comprado {carta.cardName}";
            AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
        }
        else
        {
            textoMensaje.text = "No tienes suficientes monedas";
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }

        ActualizarUI();
    }

    void ComprarMunicion(PaqueteMunicion paquete)
    {
        if (monedero == null || inventario == null)
        {
            textoMensaje.text = "Error: el jugador no tiene InventoryCard";
            return;
        }

        if (monedero.Gastar(paquete.precio))
        {
            inventario.AnadirMunicion(paquete.tipo, paquete.balas);
            textoMensaje.text = $"Has comprado {paquete.balas} balas de {paquete.tipo}";
            AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
        }
        else
        {
            textoMensaje.text = "No tienes suficientes monedas";
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }

        ActualizarUI();
    }

    // Compra una carta de mapa bonus: se guarda en el jugador y se usa al elegir el siguiente mapa
    void ComprarBonus(CardMapa carta)
    {
        if (monedero == null) return;

        if (monedero.Gastar(carta.cardValue))
        {
            CartasBonus.DelJugador(monedero.gameObject).Anadir(carta);
            textoMensaje.text = $"Has comprado la carta {carta.cardName}. Úsala al elegir el siguiente mapa";
            AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
        }
        else
        {
            textoMensaje.text = "No tienes suficientes monedas";
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }

        ActualizarUI();
    }

    // Empieza a contar al comprarlo (con la tienda abierta el juego está en pausa y no gasta tiempo)
    void ComprarBuff(BuffEnVenta buff)
    {
        if (monedero == null || BuffActivo(buff.tipo)) return;

        if (monedero.Gastar(PrecioBuff(buff)))
        {
            BuffsJugador.Del(monedero.gameObject).Dar(buff.tipo, buff.segundos);
            textoMensaje.text = $"{BuffsJugador.Nombre(buff.tipo)} durante {BuffsJugador.Tiempo(buff.segundos)}";
            AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
        }
        else
        {
            textoMensaje.text = "No tienes suficientes monedas";
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }

        ActualizarUI();
    }

    int PrecioBuff(BuffEnVenta buff)
    {
        int nivel = ProgresoMapas.NivelDe(monedero != null ? monedero.gameObject : null);
        return buff.precio + extraBuffPorMapa * (nivel - 1);
    }

    bool BuffActivo(TipoBuff tipo)
    {
        BuffsJugador buffsJugador = monedero != null ? monedero.GetComponent<BuffsJugador>() : null;
        return buffsJugador != null && buffsJugador.Activo(tipo);
    }

    // ¿El jugador ya tiene esta arma en el inventario?
    bool YaLaTiene(CardWeapon carta)
    {
        if (inventario == null) return false;

        foreach (CardInst c in inventario.Mazo)
        {
            if (c != null && Reimpresion.Original(c.weapon) == carta) return true;
        }
        return false;
    }

    void ActualizarUI()
    {
        int monedas = monedero != null ? monedero.Monedas : 0;
        textoMonedas.text = $"Monedas: {monedas}";

        // Las armas que ya tienes desaparecen de la tienda.
        // Las que no te puedes permitir salen desactivadas
        foreach (var (carta, boton) in casillas)
        {
            boton.gameObject.SetActive(!YaLaTiene(carta));
            boton.interactable = monedas >= carta.cardValue;
        }

        foreach (var (paquete, boton) in casillasMunicion)
        {
            boton.interactable = monedas >= paquete.precio;
        }

        foreach (var (carta, boton) in casillasBonus)
        {
            boton.interactable = monedas >= carta.cardValue;
        }

        // El que ya está en marcha no se puede volver a comprar hasta que acabe
        foreach (var (buff, boton) in casillasBuffs)
        {
            bool activo = BuffActivo(buff.tipo);
            boton.interactable = !activo && monedas >= PrecioBuff(buff);
            boton.GetComponentInChildren<TMP_Text>().text = TextoBuff(buff, activo);
        }
    }

    // Añade un segundo BoxCollider (trigger) justo encima de la plataforma
    void CrearZonaDeteccion()
    {
        Bounds b = GetComponent<Collider>().bounds;
        Vector3 escala = transform.lossyScale;

        BoxCollider zona = gameObject.AddComponent<BoxCollider>();
        zona.isTrigger = true;

        // Las medidas del BoxCollider van en espacio local, por eso se divide por la escala
        Vector3 centroMundo = new Vector3(b.center.x, b.max.y + alturaDeteccion / 2f, b.center.z);
        zona.center = transform.InverseTransformPoint(centroMundo);
        zona.size = new Vector3(
            b.size.x / Mathf.Abs(escala.x),
            alturaDeteccion / Mathf.Abs(escala.y),
            b.size.z / Mathf.Abs(escala.z));
    }

    // ---------- Creación de la interfaz por código ----------

    void CrearUI()
    {
        GameObject canvasGO = new GameObject("TiendaCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // Por encima del HUD

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Fondo oscuro de toda la pantalla
        panel = CrearImagen("Tienda", canvasGO.transform, new Color(0f, 0f, 0f, 0.6f));
        Estirar(panel.GetComponent<RectTransform>());

        // Ventana central
        GameObject ventana = CrearImagen("Ventana", panel.transform, new Color(0.1f, 0.1f, 0.13f, 0.97f));
        RectTransform rtVentana = ventana.GetComponent<RectTransform>();
        rtVentana.sizeDelta = new Vector2(1200, 960);

        TMP_Text titulo = CrearTexto(ventana.transform, "TIENDA", 56);
        titulo.fontStyle = FontStyles.Bold;
        Colocar(titulo.rectTransform, new Vector2(0, -30), new Vector2(600, 80));

        textoMonedas = CrearTexto(ventana.transform, "", 34);
        Colocar(textoMonedas.rectTransform, new Vector2(0, -110), new Vector2(600, 50));

        // Botón X para cerrar, arriba a la derecha
        GameObject cerrar = CrearImagen("Cerrar", ventana.transform, new Color(0.6f, 0.15f, 0.15f, 1f));
        RectTransform rtCerrar = cerrar.GetComponent<RectTransform>();
        rtCerrar.anchorMin = rtCerrar.anchorMax = rtCerrar.pivot = new Vector2(1f, 1f);
        rtCerrar.anchoredPosition = new Vector2(-20, -20);
        rtCerrar.sizeDelta = new Vector2(60, 60);
        botonCerrar = cerrar.AddComponent<Button>();
        botonCerrar.onClick.AddListener(Cerrar);
        TMP_Text textoX = CrearTexto(cerrar.transform, "X", 36);
        Estirar(textoX.rectTransform);
        textoX.raycastTarget = false;

        // Sección de armas
        TMP_Text tituloArmas = CrearTexto(ventana.transform, "ARMAS", 30);
        tituloArmas.fontStyle = FontStyles.Bold;
        Colocar(tituloArmas.rectTransform, new Vector2(0, -160), new Vector2(600, 40));
        Transform rejillaArmas = CrearRejilla(ventana.transform, -200, 190);

        foreach (CardWeapon carta in productos)
        {
            if (carta != null) CrearCasilla(carta, rejillaArmas);
        }

        // Sección de munición
        TMP_Text tituloMunicion = CrearTexto(ventana.transform, "MUNICIÓN", 30);
        tituloMunicion.fontStyle = FontStyles.Bold;
        Colocar(tituloMunicion.rectTransform, new Vector2(0, -400), new Vector2(600, 40));
        Transform rejillaMunicion = CrearRejilla(ventana.transform, -440, 130);

        foreach (PaqueteMunicion paquete in municion)
        {
            if (paquete != null) CrearCasillaMunicion(paquete, rejillaMunicion);
        }

        // Sección de cartas de mapa bonus
        TMP_Text tituloBonus = CrearTexto(ventana.transform, cartasBonus.Count > 0 ? "CARTAS BONUS Y BUFFS" : "BUFFS", 30);
        tituloBonus.fontStyle = FontStyles.Bold;
        tituloBonus.color = new Color(1f, 0.84f, 0.29f);
        Colocar(tituloBonus.rectTransform, new Vector2(0, -585), new Vector2(600, 40));
        Transform rejillaBonus = CrearRejilla(ventana.transform, -625, 190);

        foreach (CardMapa carta in cartasBonus)
        {
            if (carta != null) CrearCasillaBonus(carta, rejillaBonus);
        }
        foreach (BuffEnVenta buff in buffs)
        {
            if (buff != null) CrearCasillaBuff(buff, rejillaBonus);
        }

        textoMensaje = CrearTexto(ventana.transform, "", 30);
        RectTransform rtMensaje = textoMensaje.rectTransform;
        rtMensaje.anchorMin = rtMensaje.anchorMax = rtMensaje.pivot = new Vector2(0.5f, 0f);
        rtMensaje.anchoredPosition = new Vector2(0, 50);
        rtMensaje.sizeDelta = new Vector2(900, 50);

        TMP_Text ayuda = CrearTexto(ventana.transform, "Pulsa una casilla (o A en el mando) para comprar  ·  Esc / Start para cerrar", 22);
        ayuda.color = new Color(1f, 1f, 1f, 0.5f);
        RectTransform rtAyuda = ayuda.rectTransform;
        rtAyuda.anchorMin = rtAyuda.anchorMax = rtAyuda.pivot = new Vector2(0.5f, 0f);
        rtAyuda.anchoredPosition = new Vector2(0, 15);
        rtAyuda.sizeDelta = new Vector2(900, 35);

        panel.SetActive(false);
    }

    // Fila de casillas centrada, que empieza a "arriba" píxeles del borde superior de la ventana
    Transform CrearRejilla(Transform padre, float arriba, float alto)
    {
        GameObject rejilla = new GameObject("Casillas", typeof(RectTransform), typeof(GridLayoutGroup));
        rejilla.transform.SetParent(padre, false);
        Colocar(rejilla.GetComponent<RectTransform>(), new Vector2(0, arriba), new Vector2(1120, alto));

        GridLayoutGroup grid = rejilla.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(200, alto);
        grid.spacing = new Vector2(20, 20);
        grid.childAlignment = TextAnchor.UpperCenter;
        return rejilla.transform;
    }

    // Una casilla de arma: nombre, datos de la carta y precio. Se pulsa para comprar
    void CrearCasilla(CardWeapon carta, Transform padre)
    {
        string reserva = carta.municionInfinita ? "∞" : (carta.tamanoCargador * CardInst.RecargasIniciales).ToString();
        Button boton = CrearBotonCasilla(carta.cardName, padre,
            $"<b>{carta.cardName}</b>\n" +
            $"<size=20>Balas: {carta.tamanoCargador} + {reserva}\n" +
            $"Munición: {carta.tipoMunicion}\nDaño: {carta.damage}</size>\n" +
            $"<color=#FFD54A><b>{carta.cardValue} monedas</b></color>");
        boton.onClick.AddListener(() => Comprar(carta));

        casillas.Add((carta, boton));
    }

    // Una casilla de munición: tipo, cuántas balas trae y precio
    void CrearCasillaMunicion(PaqueteMunicion paquete, Transform padre)
    {
        Button boton = CrearBotonCasilla(paquete.tipo.ToString(), padre,
            $"<b>{paquete.tipo}</b>\n" +
            $"<size=20>+{paquete.balas} balas</size>\n" +
            $"<color=#FFD54A><b>{paquete.precio} monedas</b></color>");
        boton.onClick.AddListener(() => ComprarMunicion(paquete));

        casillasMunicion.Add((paquete, boton));
    }

    // Una casilla de carta bonus: nombre, descripción y precio
    void CrearCasillaBonus(CardMapa carta, Transform padre)
    {
        Button boton = CrearBotonCasilla(carta.cardName, padre,
            $"<b><color=#FFD54A>{carta.cardName}</color></b>\n" +
            $"<size=18>{carta.cardDesc}</size>\n" +
            $"<color=#FFD54A><b>{carta.cardValue} monedas</b></color>");
        boton.onClick.AddListener(() => ComprarBonus(carta));

        casillasBonus.Add((carta, boton));
    }

    // Una casilla de buff: nombre, qué hace, cuánto dura y precio
    void CrearCasillaBuff(BuffEnVenta buff, Transform padre)
    {
        Button boton = CrearBotonCasilla(buff.tipo.ToString(), padre, TextoBuff(buff, false));
        boton.onClick.AddListener(() => ComprarBuff(buff));

        casillasBuffs.Add((buff, boton));
    }

    string TextoBuff(BuffEnVenta buff, bool activo)
    {
        return $"<b>{BuffsJugador.Nombre(buff.tipo)}</b>\n" +
            $"<size=18>{BuffsJugador.Descripcion(buff.tipo)}\nDura {BuffsJugador.Tiempo(buff.segundos)}</size>\n" +
            $"<color=#FFD54A><b>{(activo ? "Ya activo" : $"{PrecioBuff(buff)} monedas")}</b></color>";
    }

    Button CrearBotonCasilla(string nombre, Transform padre, string contenido)
    {
        GameObject casilla = CrearImagen(nombre, padre, new Color(0.25f, 0.25f, 0.32f, 1f));
        Button boton = casilla.AddComponent<Button>();

        TMP_Text texto = CrearTexto(casilla.transform, contenido, 26);
        Estirar(texto.rectTransform);
        texto.raycastTarget = false;
        return boton;
    }



    GameObject CrearImagen(string nombre, Transform padre, Color color)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(padre, false);
        go.GetComponent<Image>().color = color;
        return go;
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
        return texto;
    }

    // Ocupa todo el padre
    void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Centrado arriba del padre, a cierta distancia del borde superior
    void Colocar(RectTransform rt, Vector2 posicion, Vector2 tamano)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamano;
    }
}
