using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Máquina tragaperras: se paga con E y puede dar monedas, un buff temporal, el cañón o nada.
// El cañón solo se consigue aquí. Cuando ya se tiene, los tres tréboles pagan un premio de monedas.
// Es independiente: basta con arrastrar su prefab a cualquier mapa (la parte de delante es -Z). No necesita ZonasMapa.
// La apuesta y los premios en monedas se multiplican por el nivel de la partida (5, 10, 15... al ir superando mapas).
// El resultado se decide al pagar y los rodillos se paran en unos símbolos que coinciden con él.
[RequireComponent(typeof(Collider))]
public class Tragaperras : MonoBehaviour
{
    public enum Resultado { Nada, Pareja, Trio, Diamantes, Sietes, Buff, Canon }

    // Orden de los símbolos en cada rodillo, uno cada 60 grados
    private const int Corazon = 0, Pica = 1, Diamante = 2, Trebol = 3, Siete = 4, Estrella = 5, NumSimbolos = 6;

    [Header("Apuesta (en el primer mapa)")]
    [Min(0)] public int precio = 5;
    [Min(0f)] public float distanciaUso = 2.2f;

    [Header("Probabilidad de cada premio (en %). Lo que falta hasta 100 es perder")]
    [Range(0f, 100f)] public float pareja = 16f;       // Dos iguales
    [Range(0f, 100f)] public float trio = 9f;          // Tres corazones o tres picas
    [Range(0f, 100f)] public float diamantes = 2.5f;
    [Range(0f, 100f)] public float sietes = 0.75f;
    [Range(0f, 100f)] public float buff = 5f;         // Tres estrellas
    [Range(0f, 100f)] public float canon = 3f;        // Tres tréboles

    [Header("Premios (en el primer mapa)")]
    [Min(0)] public int monedasPareja = 5;
    [Min(0)] public int monedasTrio = 15;
    [Min(0)] public int monedasDiamantes = 40;
    [Min(0)] public int monedasSietes = 100;
    [Min(1f)] public float duracionBuff = 150f;
    [Min(0)] public int monedasCanonRepetido = 500; // Si ya se tiene. Fijo: no sube con el mapa
    public CardWeapon cartaCanon;        // Vacía si la máquina no da el cañón

    [Header("Piezas")]
    public Transform[] rodillos;         // Tres. Giran sobre su eje X
    public Transform palanca;
    public TMP_Text cartel;
    public TMP_Text tabla;               // Lista de premios
    public Light luzPremio;

    [Header("Giro")]
    [Min(0.1f)] public float primeraParada = 1.2f;
    [Min(0f)] public float entreParadas = 0.6f;

    [Header("Sonidos (opcional)")]
    public SoundData sonidoPalanca;
    public SoundData sonidoParada;
    public SoundData sonidoPremio;
    public SoundData sonidoPremioGordo;
    public SoundData sonidoPerder;

    private GameObject jugador;
    private Monedero monedero;
    private InventoryCard inventario;
    private Collider cuerpo;
    private TMP_Text aviso;
    private string textoCartel;
    private string mensaje;
    private float finMensaje;
    private readonly float[] angulos = new float[3];

    // Premio de la tirada en marcha, ya decidido pero sin entregar
    private Resultado pendiente;
    private TipoBuff buffPendiente;
    private int monedasPendientes;       // Se calculan al pagar: si se cambia de mapa a media tirada, no suben

    public int Apuesta => precio * ProgresoMapas.NivelDe(jugador);

    public bool Girando { get; private set; }

    void Awake()
    {
        cuerpo = GetComponent<Collider>();
        jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador != null)
        {
            monedero = jugador.GetComponent<Monedero>();
            inventario = jugador.GetComponentInChildren<InventoryCard>();
        }
        PonerPrecios();
        if (luzPremio != null) luzPremio.enabled = false;
        CrearAviso();
    }

    void PonerPrecios()
    {
        textoCartel = $"777 = {Monedas(Resultado.Sietes)}";
        if (cartel != null) cartel.text = textoCartel;
        if (tabla != null)
        {
            tabla.text = $"3 sietes: {Monedas(Resultado.Sietes)}\n3 diamantes: {Monedas(Resultado.Diamantes)}\n" +
                $"3 tréboles: {(FaltaCanon() ? "CAÑÓN" : Monedas(Resultado.Canon).ToString())}\n3 corazones o picas: {Monedas(Resultado.Trio)}\n" +
                $"3 estrellas: buff\nPareja: {Monedas(Resultado.Pareja)}";
        }
    }

    // La máquina puede dar el cañón y el jugador todavía no lo tiene (reimpreso también cuenta)
    bool FaltaCanon()
    {
        if (cartaCanon == null || inventario == null) return false;
        foreach (CardInst c in inventario.Mazo)
        {
            if (c != null && Reimpresion.Original(c.weapon) == cartaCanon) return false;
        }
        return true;
    }

    // Si se cambia de mapa a mitad de una tirada, el premio no se pierde
    void OnDisable()
    {
        if (!Girando) return;
        Girando = false;
        Entregar();
    }

    void Update()
    {
        if (jugador == null || Time.timeScale == 0f || !Cerca())
        {
            aviso.text = "";
            return;
        }

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) Jugar();

        if (Time.time < finMensaje) aviso.text = mensaje;
        else aviso.text = Girando ? "" : $"Pulsa <b>E</b> para jugar · <color=#FFD54A><b>{Apuesta} monedas</b></color>";
    }

    bool Cerca()
    {
        Vector3 pos = jugador.transform.position;
        return Vector3.Distance(pos, cuerpo.ClosestPoint(pos)) <= distanciaUso;
    }

    public void Jugar()
    {
        if (Girando || monedero == null) return;

        if (!monedero.Gastar(Apuesta))
        {
            int faltan = Apuesta - monedero.Monedas;
            Avisar(faltan == 1 ? "Te falta 1 moneda" : $"Te faltan {faltan} monedas");
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
            return;
        }

        Girar(Sortear());
    }

    // ---------- Sorteo ----------

    public Resultado Sortear()
    {
        float n = Random.value * 100f;
        if ((n -= sietes) < 0f) return Resultado.Sietes;
        if ((n -= diamantes) < 0f) return Resultado.Diamantes;
        if ((n -= trio) < 0f) return Resultado.Trio;
        if ((n -= canon) < 0f) return Resultado.Canon;
        if ((n -= buff) < 0f) return Resultado.Buff;
        if ((n -= pareja) < 0f) return Resultado.Pareja;
        return Resultado.Nada;
    }

    // Símbolos que corresponden a ese resultado
    public static int[] Simbolos(Resultado r)
    {
        switch (r)
        {
            case Resultado.Sietes: return new[] { Siete, Siete, Siete };
            case Resultado.Diamantes: return new[] { Diamante, Diamante, Diamante };
            case Resultado.Buff: return new[] { Estrella, Estrella, Estrella };
            case Resultado.Canon: return new[] { Trebol, Trebol, Trebol };
            case Resultado.Trio:
                int s = Random.value < 0.5f ? Corazon : Pica;
                return new[] { s, s, s };
        }

        // Tres distintos; si es pareja, uno copia a otro
        int a = Random.Range(0, NumSimbolos);
        int b = (a + Random.Range(1, NumSimbolos)) % NumSimbolos;
        int c;
        do c = Random.Range(0, NumSimbolos); while (c == a || c == b);
        int[] tres = { a, b, c };
        if (r == Resultado.Pareja)
        {
            int copia = Random.Range(0, 3);
            tres[copia] = tres[(copia + Random.Range(1, 3)) % 3];
        }
        return tres;
    }

    // ---------- Tirada ----------

    void Girar(Resultado resultado)
    {
        pendiente = resultado;
        monedasPendientes = Monedas(resultado);
        buffPendiente = (TipoBuff)Random.Range(0, System.Enum.GetValues(typeof(TipoBuff)).Length);
        Girando = true;
        finMensaje = 0f;
        StopAllCoroutines();
        StartCoroutine(Animar(Simbolos(resultado)));
    }

    IEnumerator Animar(int[] simbolos)
    {
        AudioManager.PlayAt(sonidoPalanca, transform.position);
        if (luzPremio != null) luzPremio.enabled = false;
        if (cartel != null) cartel.text = "...";

        // Cada rodillo da unas vueltas y acaba con su símbolo delante
        float[] inicio = new float[3], fin = new float[3];
        for (int i = 0; i < 3; i++)
        {
            inicio[i] = Mathf.Repeat(angulos[i], 360f);
            fin[i] = -360f * (3 + i) - simbolos[i] * (360f / NumSimbolos);
        }

        int parados = 0;
        for (float t = 0f; parados < 3; t += Time.deltaTime)
        {
            for (int i = parados; i < 3; i++)
            {
                float p = Mathf.Clamp01(t / (primeraParada + i * entreParadas));
                PonerRodillo(i, Mathf.Lerp(inicio[i], fin[i], 1f - (1f - p) * (1f - p)));
            }
            while (parados < 3 && t >= primeraParada + parados * entreParadas)
            {
                AudioManager.PlayAt(sonidoParada, transform.position);
                parados++;
            }
            if (palanca != null) palanca.localRotation = Quaternion.Euler(-70f * Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI), 0f, 0f);
            yield return null;
        }

        Girando = false;
        Entregar();

        // Parpadea si ha tocado algo
        if (pendiente != Resultado.Nada && luzPremio != null)
        {
            for (int i = 0; i < 12; i++)
            {
                luzPremio.enabled = i % 2 == 0;
                yield return new WaitForSeconds(0.15f);
            }
            luzPremio.enabled = false;
        }
        else yield return new WaitForSeconds(1.5f);
        if (cartel != null) cartel.text = textoCartel;
    }

    void PonerRodillo(int i, float angulo)
    {
        angulos[i] = angulo;
        if (rodillos[i] != null) rodillos[i].localRotation = Quaternion.AngleAxis(angulo, Vector3.right);
    }

    // ---------- Premio ----------

    void Entregar()
    {
        if (jugador == null || monedero == null) return; // Se está cerrando la escena

        if (pendiente == Resultado.Nada)
        {
            Anunciar("Nada", "Has perdido la apuesta", sonidoPerder);
            return;
        }

        if (pendiente == Resultado.Buff)
        {
            BuffsJugador.Del(jugador).Dar(buffPendiente, duracionBuff);
            string nombre = BuffsJugador.Nombre(buffPendiente);
            Anunciar("BUFF", $"<color=#FFD54A><b>{nombre}</b></color> durante {BuffsJugador.Tiempo(duracionBuff)}", sonidoPremioGordo);
            return;
        }

        if (pendiente == Resultado.Canon && FaltaCanon())
        {
            inventario.AnadirCarta(cartaCanon);
            PonerPrecios();
            Anunciar("CAÑÓN", "¡Te ha tocado el <color=#FFD54A><b>CAÑÓN</b></color>!", sonidoPremioGordo);
            return;
        }

        int monedas = monedasPendientes;
        monedero.Anadir(monedas);
        if (pendiente == Resultado.Pareja) Anunciar($"+{monedas}", "Pareja: recuperas la apuesta", sonidoPremio);
        else Anunciar($"+{monedas}", $"¡Has ganado <color=#FFD54A><b>{monedas} monedas</b></color>!", pendiente == Resultado.Trio ? sonidoPremio : sonidoPremioGordo);
    }

    public int Monedas(Resultado r)
    {
        int nivel = ProgresoMapas.NivelDe(jugador);
        switch (r)
        {
            case Resultado.Pareja: return monedasPareja * nivel;
            case Resultado.Trio: return monedasTrio * nivel;
            case Resultado.Canon: return monedasCanonRepetido; // Solo se cobra si ya se tiene
            case Resultado.Diamantes: return monedasDiamantes * nivel;
            case Resultado.Sietes: return monedasSietes * nivel;
            default: return 0;
        }
    }

    void Anunciar(string enCartel, string enPantalla, SoundData sonido)
    {
        if (cartel != null) cartel.text = enCartel;
        Avisar(enPantalla);
        AudioManager.PlayAt(sonido, transform.position);
    }

    void Avisar(string t)
    {
        mensaje = t;
        finMensaje = Time.time + 2f;
    }

    // ---------- Aviso en pantalla (igual que el de ZonasMapa) ----------

    void CrearAviso()
    {
        GameObject canvasGO = new GameObject("AvisoTragaperrasCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject go = new GameObject("Aviso", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvasGO.transform, false);
        aviso = go.GetComponent<TextMeshProUGUI>();
        aviso.text = "";
        aviso.fontSize = 36;
        aviso.alignment = TextAlignmentOptions.Center;
        aviso.raycastTarget = false;

        RectTransform rt = aviso.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -140f);
        rt.sizeDelta = new Vector2(1000f, 60f);
    }
}
