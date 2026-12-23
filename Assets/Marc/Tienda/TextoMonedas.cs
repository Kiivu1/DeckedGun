using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Muestra las monedas del jugador en el HUD en una posición explícita del Canvas (1280x960).
// Va en el Player, junto a Monedero. El texto se crea solo por código.
[RequireComponent(typeof(Monedero))]
public class TextoMonedas : MonoBehaviour
{
    [Header("HUD en Canvas (1280x960)")]
    [SerializeField] private Vector2 posicionEnCanvas = new Vector2(-560f, 300f); // (0,0) = centro del Canvas
    [SerializeField] private Vector2 tamanoCajaTexto = new Vector2(260f, 44f);
    [SerializeField] private float tamanoTexto = 32f;
    [SerializeField] private Color color = new Color(1f, 0.84f, 0.29f, 1f); // Dorado

    [Header("Aviso +N")]
    [SerializeField] private float duracionAviso = 1.2f; // Segundos que tarda el "+5" en desaparecer
    [SerializeField] private float subidaAviso = 30f;    // Píxeles que sube mientras desaparece
    [SerializeField] private Vector2 posicionAvisoMira = new Vector2(-530f, 25f); // Respecto al centro de la pantalla
    [SerializeField] private float tamanoAvisoMira = 36f;

    private Monedero monedero;
    private TMP_Text texto;
    private Transform canvasCentro; // Canvas propio para el "+N" que sale junto a la mira
    private int monedasAntes; // Para saber cuántas se han ganado en cada cambio

    void Awake()
    {
        monedero = GetComponent<Monedero>();
    }

    void Start()
    {
        CrearTexto();
        CrearCanvasCentro();
        monedasAntes = monedero.Monedas;
        Actualizar(monedero.Monedas);
        monedero.AlCambiarMonedas += Actualizar;
    }

    void OnDestroy()
    {
        if (monedero != null) monedero.AlCambiarMonedas -= Actualizar;
    }

    void Actualizar(int monedas)
    {
        if (texto == null) return;

        texto.text = $"{monedas}";

        // Si se han ganado monedas (no al gastarlas en la tienda), sale un "+N" al lado
        int ganadas = monedas - monedasAntes;
        monedasAntes = monedas;
        if (ganadas > 0)
        {
            // Uno al lado del contador...
            RectTransform rtTexto = texto.rectTransform;
            StartCoroutine(MostrarAviso(
                ganadas,
                texto.transform.parent,
                rtTexto.anchorMin,
                rtTexto.pivot,
                rtTexto.anchoredPosition + new Vector2(texto.preferredWidth + 15f, 0f),
                tamanoTexto));

            // ...y otro junto a la mira, en el centro de la pantalla, para que se vea mientras apuntas
            StartCoroutine(MostrarAviso(
                ganadas,
                canvasCentro,
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f),
                posicionAvisoMira,
                tamanoAvisoMira));
        }
    }

    // Un "+N" que sube un poco y se desvanece
    IEnumerator MostrarAviso(int cantidad, Transform padre, Vector2 ancla, Vector2 pivote, Vector2 inicio, float tamano)
    {
        GameObject go = new GameObject("AvisoMonedas", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(padre, false);

        TextMeshProUGUI aviso = go.GetComponent<TextMeshProUGUI>();
        aviso.text = $"+{cantidad}";
        aviso.fontSize = tamano;
        aviso.fontStyle = FontStyles.Bold;
        aviso.color = color;
        aviso.alignment = TextAlignmentOptions.Left;
        aviso.raycastTarget = false;

        RectTransform rt = aviso.rectTransform;
        rt.anchorMin = rt.anchorMax = ancla;
        rt.pivot = pivote;
        rt.sizeDelta = new Vector2(150f, tamano + 10f);
        rt.anchoredPosition = inicio;

        // Tiempo sin escalar, para que funcione aunque el juego esté en pausa
        for (float t = 0f; t < duracionAviso; t += Time.unscaledDeltaTime)
        {
            float progreso = t / duracionAviso;
            rt.anchoredPosition = inicio + Vector2.up * subidaAviso * progreso;
            aviso.alpha = 1f - progreso;
            yield return null;
        }

        Destroy(go);
    }

    // Canvas a pantalla completa para los avisos que salen junto a la mira
    void CrearCanvasCentro()
    {
        GameObject canvasGO = new GameObject("AvisosMiraCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 960f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasCentro = canvasGO.transform;
    }

    // Crea el texto en una posición explícita del Canvas (1280x960)
    void CrearTexto()
    {
        Transform padreCanvas = ResolverPadreCanvas();
        if (padreCanvas == null)
        {
            Debug.LogWarning($"{name}: no se encuentra ningún Canvas, no se mostrarán las monedas.");
            return;
        }

        GameObject go = new GameObject("TextoMonedas", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(padreCanvas, false);

        texto = go.GetComponent<TextMeshProUGUI>();
        texto.fontSize = tamanoTexto;
        texto.fontStyle = FontStyles.Bold;
        texto.color = color;
        texto.alignment = TextAlignmentOptions.MidlineLeft;
        texto.raycastTarget = false;

        RectTransform rt = texto.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = tamanoCajaTexto;
        rt.anchoredPosition = posicionEnCanvas;
    }

    private Transform ResolverPadreCanvas()
    {
        PlayerHealth vida = GetComponent<PlayerHealth>();
        Slider barra = vida != null ? vida.barraDeVida : null;
        if (barra != null)
        {
            Canvas canvasBarra = barra.GetComponentInParent<Canvas>();
            if (canvasBarra != null) return canvasBarra.transform;
            return barra.transform.parent;
        }

        Canvas canvasEscena = FindFirstObjectByType<Canvas>();
        return canvasEscena != null ? canvasEscena.transform : null;
    }
}