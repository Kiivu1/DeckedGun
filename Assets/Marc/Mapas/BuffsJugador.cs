using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum TipoBuff { Velocidad, CargadorLleno, DobleMonedas, Regeneracion }

// Mejoras temporales del jugador, con su cuenta atrás en pantalla. Va en el Player y se añade solo al dar el primer buff.
// Aguantan el cambio de mapa. Si el jugador muere se recarga la escena, así que se pierden.
public class BuffsJugador : MonoBehaviour
{
    public float extraVelocidad = 1.35f;      // Multiplica la velocidad del jugador
    public float vidaPorSegundo = 2f;

    private readonly Dictionary<TipoBuff, float> finales = new Dictionary<TipoBuff, float>(); // Time.time en el que acaba cada uno
    private readonly List<TipoBuff> acabados = new List<TipoBuff>();

    private PlayerMovement movimiento;
    private PlayerHealth vida;
    private InventoryCard inventario;
    private Monedero monedero;
    private float velocidadNormal;
    private TMP_Text texto;

    // Busca (o añade) el componente en el jugador
    public static BuffsJugador Del(GameObject jugador)
    {
        BuffsJugador b = jugador.GetComponent<BuffsJugador>();
        return b != null ? b : jugador.AddComponent<BuffsJugador>();
    }

    public static string Nombre(TipoBuff tipo)
    {
        switch (tipo)
        {
            case TipoBuff.Velocidad: return "Velocidad";
            case TipoBuff.CargadorLleno: return "Cargador lleno";
            case TipoBuff.DobleMonedas: return "Doble de monedas por baja";
            default: return "Regeneración";
        }
    }

    public static string Descripcion(TipoBuff tipo)
    {
        switch (tipo)
        {
            case TipoBuff.Velocidad: return "Te mueves más rápido";
            case TipoBuff.CargadorLleno: return "Disparas sin gastar balas";
            case TipoBuff.DobleMonedas: return "Las bajas pagan el doble";
            default: return "Recuperas vida poco a poco";
        }
    }

    // En minutos y segundos: 2:30
    public static string Tiempo(float segundos)
    {
        int s = Mathf.CeilToInt(segundos);
        return $"{s / 60}:{s % 60:00}";
    }

    public bool Activo(TipoBuff tipo) => finales.ContainsKey(tipo);
    public float Restante(TipoBuff tipo) => finales.TryGetValue(tipo, out float fin) ? Mathf.Max(0f, fin - Time.time) : 0f;

    void Awake()
    {
        movimiento = GetComponent<PlayerMovement>();
        vida = GetComponent<PlayerHealth>();
        inventario = GetComponent<InventoryCard>();
        monedero = GetComponent<Monedero>();
        if (movimiento != null) velocidadNormal = movimiento.velocity;
        CrearTexto();
    }

    // Si ya lo tenía, vuelve a empezar la cuenta (no se acumula)
    public void Dar(TipoBuff tipo, float segundos)
    {
        finales[tipo] = Time.time + segundos;
        Aplicar(tipo, true);
    }

    void Update()
    {
        acabados.Clear();
        foreach (KeyValuePair<TipoBuff, float> b in finales)
        {
            if (Time.time >= b.Value) acabados.Add(b.Key);
        }
        foreach (TipoBuff tipo in acabados)
        {
            finales.Remove(tipo);
            Aplicar(tipo, false);
        }

        // Directamente y no con Heal, que suena cada vez
        if (Activo(TipoBuff.Regeneracion) && vida != null && vida.vidaActual > 0f && vida.vidaActual < vida.vidaMaxima)
        {
            vida.vidaActual = Mathf.Min(vida.vidaMaxima, vida.vidaActual + vidaPorSegundo * Time.deltaTime);
            if (vida.barraDeVida != null) vida.barraDeVida.value = vida.vidaActual;
        }

        ActualizarTexto();
    }

    // Después de disparar: el cargador del arma actual vuelve a estar lleno sin gastar reserva
    void LateUpdate()
    {
        if (!Activo(TipoBuff.CargadorLleno) || inventario == null) return;
        CardInst carta = inventario.GetCurrentCard();
        if (carta != null && carta.weapon != null) carta.currAmmo = carta.Cargador;
    }

    void Aplicar(TipoBuff tipo, bool si)
    {
        if (tipo == TipoBuff.Velocidad && movimiento != null) movimiento.velocity = si ? velocidadNormal * extraVelocidad : velocidadNormal;
        if (tipo == TipoBuff.DobleMonedas && monedero != null) monedero.MultiplicadorPuntos = si ? 2 : 1;
    }

    // ---------- Cuenta atrás, abajo a la derecha ----------

    void ActualizarTexto()
    {
        string lineas = "";
        foreach (KeyValuePair<TipoBuff, float> b in finales)
        {
            lineas += $"{Nombre(b.Key)}  <color=#FFD54A><b>{Tiempo(b.Value - Time.time)}</b></color>\n";
        }
        texto.text = lineas;
    }

    void CrearTexto()
    {
        GameObject canvasGO = new GameObject("BuffsCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject go = new GameObject("Buffs", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvasGO.transform, false);
        texto = go.GetComponent<TextMeshProUGUI>();
        texto.fontSize = 28;
        texto.alignment = TextAlignmentOptions.BottomRight;
        texto.raycastTarget = false;

        RectTransform rt = texto.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-30f, 30f);
        rt.sizeDelta = new Vector2(560f, 200f);
    }
}
