using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Piezas para crear por código las pantallas de inicio y de carga, con los mismos colores que el menú de sonido.
// Las posiciones van desde el centro del padre, en una pantalla de 1920 x 1080.
public static class Interfaz
{
    public static readonly Color Ventana = new Color(0.1f, 0.1f, 0.13f, 0.95f);
    public static readonly Color Gris = new Color(0.25f, 0.25f, 0.32f, 1f);
    public static readonly Color Rojo = new Color(0.6f, 0.15f, 0.15f, 1f);
    public static readonly Color Dorado = new Color(1f, 0.835f, 0.29f, 1f);
    public static readonly Color Suave = new Color(1f, 1f, 1f, 0.6f);

    public static Canvas Lienzo(string nombre, Transform padre, int orden)
    {
        GameObject go = new GameObject(nombre, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (padre != null) go.transform.SetParent(padre, false);

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = orden;

        CanvasScaler escala = go.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920, 1080);
        escala.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static Image Imagen(Transform padre, string nombre, Color color, Vector2 posicion, Vector2 tamano)
    {
        Image imagen = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Colocar(imagen.rectTransform, padre, posicion, tamano);
        imagen.color = color;
        return imagen;
    }

    public static TMP_Text Texto(Transform padre, string contenido, float letra, Vector2 posicion, Vector2 tamano,
        TextAlignmentOptions alineacion = TextAlignmentOptions.Center)
    {
        TextMeshProUGUI texto = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Colocar(texto.rectTransform, padre, posicion, tamano);
        texto.text = contenido;
        texto.fontSize = letra;
        texto.alignment = alineacion;
        texto.color = Color.white;
        texto.raycastTarget = false;
        return texto;
    }

    public static Button Boton(Transform padre, string contenido, Color color, Vector2 posicion, Vector2 tamano, float letra)
    {
        Image imagen = Imagen(padre, contenido, color, posicion, tamano);
        Button boton = imagen.gameObject.AddComponent<Button>();
        imagen.gameObject.AddComponent<UIButtonSound>();

        // El color del botón se multiplica por estos: normal un poco apagado para que se note al pasar por encima
        ColorBlock colores = boton.colors;
        colores.normalColor = new Color(0.8f, 0.8f, 0.8f);
        colores.highlightedColor = colores.selectedColor = Color.white;
        colores.pressedColor = new Color(0.6f, 0.6f, 0.6f);
        colores.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        boton.colors = colores;

        Estirar(Texto(imagen.transform, contenido, letra, Vector2.zero, tamano).rectTransform);
        return boton;
    }

    // Ocupa todo el padre
    public static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Colocar(RectTransform rt, Transform padre, Vector2 posicion, Vector2 tamano)
    {
        rt.SetParent(padre, false);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamano;
    }
}
