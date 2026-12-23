using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Da monedas al jugador cada vez que termina una oleada y lo anuncia con un texto grande en pantalla.
// Va en el Player, junto al Monedero. Busca solo el WaveManager de la escena y escucha su evento OnWaveCompleted.
[RequireComponent(typeof(Monedero))]
public class RecompensaOleada : MonoBehaviour
{
    [SerializeField, Min(0)] private int monedasPorOleada = 10;

    [SerializeField, Min(0)] private int extraPorMapa = 5; // Monedas de más por oleada por cada mapa superado

    [Header("Anuncio")]
    [SerializeField] private float duracionAnuncio = 2.5f; // Segundos que se ve el texto (incluido el fundido)
    [SerializeField] private float fundido = 0.4f;         // Segundos que tarda en aparecer y en desaparecer

    private Monedero monedero;
    private WaveManager oleadas;
    private TMP_Text textoAnuncio;
    private Coroutine anuncioActual;

    void Awake()
    {
        monedero = GetComponent<Monedero>();
    }

    void Start()
    {
        CrearUI();

        oleadas = FindFirstObjectByType<WaveManager>();
        if (oleadas == null)
        {
            Debug.LogWarning($"{name}: no hay WaveManager en la escena, no habrá recompensa por oleada.");
            return;
        }

        oleadas.OnWaveCompleted += DarRecompensa;
    }

    void OnDestroy()
    {
        if (oleadas != null) oleadas.OnWaveCompleted -= DarRecompensa;
    }

    void DarRecompensa(int numeroOleada)
    {
        int monedas = monedasPorOleada + extraPorMapa * (ProgresoMapas.NivelDe(gameObject) - 1);
        monedero.Anadir(monedas);

        if (anuncioActual != null) StopCoroutine(anuncioActual);
        anuncioActual = StartCoroutine(MostrarAnuncio(monedas));
    }

    // Aparece, se queda un momento y desaparece
    IEnumerator MostrarAnuncio(int monedas)
    {
        textoAnuncio.text = $"¡Has pasado de ronda!\n<size=60%><color=#FFD54A>+{monedas}</color></size>";
        textoAnuncio.gameObject.SetActive(true);

        for (float t = 0f; t < duracionAnuncio; t += Time.unscaledDeltaTime)
        {
            float entrada = fundido > 0f ? t / fundido : 1f;
            float salida = fundido > 0f ? (duracionAnuncio - t) / fundido : 1f;
            textoAnuncio.alpha = Mathf.Clamp01(Mathf.Min(entrada, salida));
            yield return null;
        }

        textoAnuncio.gameObject.SetActive(false);
        anuncioActual = null;
    }

    // Texto grande centrado en la parte de arriba de la pantalla, oculto hasta que acaba una oleada
    void CrearUI()
    {
        GameObject canvasGO = new GameObject("AnuncioOleadaCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // Por encima del HUD, por debajo de la tienda

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject go = new GameObject("TextoAnuncio", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvasGO.transform, false);

        textoAnuncio = go.GetComponent<TextMeshProUGUI>();
        textoAnuncio.fontSize = 90;
        textoAnuncio.fontStyle = FontStyles.Bold;
        textoAnuncio.alignment = TextAlignmentOptions.Center;
        textoAnuncio.color = Color.white;
        textoAnuncio.raycastTarget = false;

        RectTransform rt = textoAnuncio.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.7f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(1600, 260);

        go.SetActive(false);
    }
}
