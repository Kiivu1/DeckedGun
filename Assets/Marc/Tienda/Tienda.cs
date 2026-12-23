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
        public Sprite icono;             // La carta del arma que las usa
    }

    // Una mejora temporal que se vende en la tienda
    [System.Serializable]
    public class BuffEnVenta
    {
        public TipoBuff tipo;
        [Min(0)] public int precio = 50;
        [Min(1f)] public float segundos = 30f;
        public Sprite icono;
    }

    [Header("Productos")]
    public List<CardWeapon> productos = new List<CardWeapon>(); // El precio de cada carta es su cardValue. Las armas que ya tienes no salen

    public List<PaqueteMunicion> municion = new List<PaqueteMunicion>()
    {
        new PaqueteMunicion { tipo = TipoMunicion.Gun,       balas = 24, precio = 15 },
        new PaqueteMunicion { tipo = TipoMunicion.Revolver,  balas = 18, precio = 20 },
        new PaqueteMunicion { tipo = TipoMunicion.Cartuchos, balas = 8,  precio = 25 },
        new PaqueteMunicion { tipo = TipoMunicion.Cannonball, balas = 3, precio = 40 },
    };

    // El doble de monedas no se vende: solo toca en la tragaperras
    public List<BuffEnVenta> buffs = new List<BuffEnVenta>()
    {
        new BuffEnVenta { tipo = TipoBuff.Velocidad,      precio = 35 },
        new BuffEnVenta { tipo = TipoBuff.Regeneracion,   precio = 40 },
        new BuffEnVenta { tipo = TipoBuff.CargadorLleno,  precio = 45 },
    };

    [Min(0)] public int extraBuffPorMapa = 0;  // Lo que sube el precio de cada buff por cada mapa superado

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
    private readonly List<(BuffEnVenta buff, Button boton, TMP_Text precio)> casillasBuffs = new List<(BuffEnVenta, Button, TMP_Text)>();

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
            textoMensaje.text = $"Has comprado {paquete.balas} balas de {Nombre(paquete.tipo)}";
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

    bool TieneArmaDe(TipoMunicion tipo)
    {
        if (inventario == null) return false;
        foreach (CardInst c in inventario.Mazo)
        {
            if (c != null && c.weapon != null && c.weapon.tipoMunicion == tipo) return true;
        }
        return false;
    }

    static string Nombre(TipoMunicion tipo) => tipo == TipoMunicion.Cannonball ? "Cañón" : tipo.ToString();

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
            // El cañón solo toca en la tragaperras: hasta entonces no se enseñan sus balas
            boton.gameObject.SetActive(paquete.tipo != TipoMunicion.Cannonball || TieneArmaDe(paquete.tipo));
            boton.interactable = monedas >= paquete.precio;
        }

        // El que ya está en marcha no se puede volver a comprar hasta que acabe
        foreach (var (buff, boton, precio) in casillasBuffs)
        {
            bool activo = BuffActivo(buff.tipo);
            boton.interactable = !activo && monedas >= PrecioBuff(buff);
            precio.text = activo ? "Ya activo" : TextoPrecio(PrecioBuff(buff));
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
        Canvas canvas = Interfaz.Lienzo("TiendaCanvas", transform, 100); // Por encima del HUD
        panel = Interfaz.Imagen(canvas.transform, "Tienda", Interfaz.Velo, Vector2.zero, Vector2.zero).gameObject;
        Interfaz.Estirar((RectTransform)panel.transform);
        Interfaz.Imagen(panel.transform, "Fondo", new Color(0.06f, 0.04f, 0.2f, 0.85f), Vector2.zero, new Vector2(1326f, 976f));
        Transform ventana = Interfaz.Marco(panel.transform, "Ventana", Vector2.zero, new Vector2(1420f, 1070f), 1.6f).transform;

        Titulo(ventana, "TIENDA", 76f, 52f);
        textoMonedas = Titulo(ventana, "", 36f, 142f);
        textoMonedas.color = Interfaz.Amarillo;

        botonCerrar = Interfaz.Boton(ventana, "CERRAR", EstiloMenus.Actual.botonRojo, new Vector2(-490f, 430f), new Vector2(300f, 88f), 32f);
        botonCerrar.onClick.AddListener(Cerrar);

        // Sección de armas
        Titulo(ventana, "ARMAS", 32f, 196f);
        Transform rejillaArmas = CrearRejilla(ventana, 242f, 190f);

        foreach (CardWeapon carta in productos)
        {
            if (carta != null) CrearCasilla(carta, rejillaArmas);
        }

        // Sección de munición
        Titulo(ventana, "MUNICIÓN", 32f, 440f);
        Transform rejillaMunicion = CrearRejilla(ventana, 486f, 136f);

        foreach (PaqueteMunicion paquete in municion)
        {
            if (paquete != null) CrearCasillaMunicion(paquete, rejillaMunicion);
        }

        // Sección de buffs
        Titulo(ventana, "BUFFS", 32f, 630f);
        Transform rejillaBuffs = CrearRejilla(ventana, 676f, 200f);

        foreach (BuffEnVenta buff in buffs)
        {
            if (buff != null) CrearCasillaBuff(buff, rejillaBuffs);
        }

        textoMensaje = Titulo(ventana, "", 32f, 896f);
        textoMensaje.color = Interfaz.Amarillo;
        Titulo(ventana, "Pulsa una casilla (o A en el mando) para comprar  ·  Esc / Start para cerrar", 24f, 956f).color = Interfaz.Suave;

        panel.SetActive(false);
    }

    // Un texto centrado, a tantos píxeles del borde de arriba de la ventana
    static TMP_Text Titulo(Transform ventana, string contenido, float letra, float arriba)
    {
        TMP_Text texto = Interfaz.Texto(ventana, contenido, letra, Vector2.zero, Vector2.zero);
        Interfaz.Arriba(texto.rectTransform, arriba, new Vector2(1200f, letra * 1.35f));
        return texto;
    }

    // Fila de casillas centrada, que empieza a "arriba" píxeles del borde superior de la ventana
    Transform CrearRejilla(Transform ventana, float arriba, float alto)
    {
        GridLayoutGroup rejilla = new GameObject("Casillas", typeof(RectTransform), typeof(GridLayoutGroup)).GetComponent<GridLayoutGroup>();
        rejilla.transform.SetParent(ventana, false);
        Interfaz.Arriba((RectTransform)rejilla.transform, arriba, new Vector2(1240f, alto));

        rejilla.cellSize = new Vector2(295f, alto);
        rejilla.spacing = new Vector2(20f, 20f);
        rejilla.childAlignment = TextAnchor.UpperCenter;
        return rejilla.transform;
    }

    // Una casilla de arma: nombre, datos de la carta y precio. Se pulsa para comprar
    void CrearCasilla(CardWeapon carta, Transform padre)
    {
        string reserva = carta.municionInfinita ? "∞" : (carta.tamanoCargador * CardInst.RecargasIniciales).ToString();
        Button boton = CrearBotonCasilla(padre, carta.cardName,
            $"{carta.cardName}\n<size=21>Daño: {carta.damage:0.#}\nBalas: {carta.tamanoCargador} + {reserva}</size>", carta.cardValue, carta.cardSprite);
        boton.onClick.AddListener(() => Comprar(carta));

        casillas.Add((carta, boton));
    }

    // Una casilla de munición: tipo, cuántas balas trae y precio
    void CrearCasillaMunicion(PaqueteMunicion paquete, Transform padre)
    {
        Button boton = CrearBotonCasilla(padre, paquete.tipo.ToString(), $"{Nombre(paquete.tipo)}\n<size=20>+{paquete.balas} balas</size>", paquete.precio, paquete.icono);
        boton.onClick.AddListener(() => ComprarMunicion(paquete));

        casillasMunicion.Add((paquete, boton));
    }

    // Una casilla de buff: nombre, qué hace, cuánto dura y precio (que cambia con el mapa)
    void CrearCasillaBuff(BuffEnVenta buff, Transform padre)
    {
        Button boton = Interfaz.Casilla(padre, buff.tipo.ToString(),
            $"{BuffsJugador.Nombre(buff.tipo)}\n<size=18>{BuffsJugador.Descripcion(buff.tipo)}\nDura {BuffsJugador.Tiempo(buff.segundos)}</size>",
            22f, TextoPrecio(PrecioBuff(buff)), EstiloMenus.Actual.botonNaranja, out _, out TMP_Text precio, buff.icono);
        boton.onClick.AddListener(() => ComprarBuff(buff));

        casillasBuffs.Add((buff, boton, precio));
    }

    static Button CrearBotonCasilla(Transform padre, string nombre, string contenido, int precio, Sprite icono)
    {
        return Interfaz.Casilla(padre, nombre, contenido, 28f, TextoPrecio(precio), EstiloMenus.Actual.botonNaranja, out _, out _, icono);
    }

    static string TextoPrecio(int precio) => $"{precio} monedas";
}
