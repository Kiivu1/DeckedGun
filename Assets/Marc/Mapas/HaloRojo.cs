using UnityEngine;
using UnityEngine.UI;

// Halo rojo muy fino alrededor de la pantalla, solo cuando el jugador recibe daño. Va por debajo del resto de la interfaz.
// La imagen se crea sola por código.
public class HaloRojo : MonoBehaviour
{
    public Color color = new Color(0.9f, 0.04f, 0.04f, 0.55f);
    [Tooltip("Cuánto entra en la pantalla, respecto a su altura")]
    [Range(0.01f, 0.3f)] public float grosor = 0.03f;

    [Tooltip("Segundos que tarda en desaparecer después de cada golpe")]
    [Min(0.05f)] public float duracion = 0.7f;

    private Texture2D textura;
    private RawImage imagen;
    private PlayerHealth vida;
    private float vidaAnterior;
    private float fuerza;                 // 1 justo al recibir el golpe, 0 cuando no se ve

    void Awake()
    {
        GameObject lienzo = new GameObject("HaloRojoCanvas", typeof(Canvas));
        lienzo.transform.SetParent(transform, false);
        Canvas canvas = lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;

        textura = CrearTextura();
        imagen = new GameObject("Halo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        imagen.transform.SetParent(lienzo.transform, false);
        imagen.texture = textura;
        imagen.raycastTarget = false;
        imagen.rectTransform.anchorMin = Vector2.zero;
        imagen.rectTransform.anchorMax = Vector2.one;
        imagen.rectTransform.offsetMin = imagen.rectTransform.offsetMax = Vector2.zero;
        Pintar();
    }

    // En Start: al continuar una partida, GestorPartida pone la vida guardada en su Awake
    void Start()
    {
        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador != null) vida = jugador.GetComponentInChildren<PlayerHealth>();
        if (vida != null) vidaAnterior = vida.vidaActual;
    }

    void Update()
    {
        if (vida == null) return;
        if (vida.vidaActual < vidaAnterior) fuerza = 1f;
        else fuerza = Mathf.Max(0f, fuerza - Time.deltaTime / duracion);
        vidaAnterior = vida.vidaActual;
        Pintar();
    }

    void Pintar()
    {
        imagen.enabled = fuerza > 0f;
        imagen.color = new Color(color.r, color.g, color.b, color.a * fuerza);
    }

    void OnDestroy() => Destroy(textura);

    // Blanca, opaca en el borde y transparente hacia dentro. El color lo pone la imagen
    Texture2D CrearTextura()
    {
        const int alto = 270, ancho = 480;
        Color32[] pixeles = new Color32[ancho * alto];
        float borde = grosor * alto;
        for (int y = 0; y < alto; y++)
        {
            for (int x = 0; x < ancho; x++)
            {
                float dx = Mathf.Clamp01(1f - Mathf.Min(x, ancho - 1 - x) / borde);
                float dy = Mathf.Clamp01(1f - Mathf.Min(y, alto - 1 - y) / borde);
                float a = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy)); // Así las esquinas quedan redondeadas
                pixeles[y * ancho + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
            }
        }

        Texture2D t = new Texture2D(ancho, alto, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(pixeles);
        t.Apply();
        return t;
    }
}
