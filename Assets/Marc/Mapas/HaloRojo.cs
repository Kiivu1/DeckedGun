using UnityEngine;
using UnityEngine.UI;

// Halo rojo muy fino alrededor de la pantalla, siempre visible durante la partida. Va por debajo del resto de la interfaz.
// La imagen se crea sola por código.
public class HaloRojo : MonoBehaviour
{
    public Color color = new Color(0.9f, 0.04f, 0.04f, 0.32f);
    [Tooltip("Cuánto entra en la pantalla, respecto a su altura")]
    [Range(0.01f, 0.3f)] public float grosor = 0.03f;

    private Texture2D textura;

    void Awake()
    {
        GameObject lienzo = new GameObject("HaloRojoCanvas", typeof(Canvas));
        lienzo.transform.SetParent(transform, false);
        Canvas canvas = lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;

        textura = CrearTextura();
        RawImage imagen = new GameObject("Halo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        imagen.transform.SetParent(lienzo.transform, false);
        imagen.texture = textura;
        imagen.color = color;
        imagen.raycastTarget = false;
        imagen.rectTransform.anchorMin = Vector2.zero;
        imagen.rectTransform.anchorMax = Vector2.one;
        imagen.rectTransform.offsetMin = imagen.rectTransform.offsetMax = Vector2.zero;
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
