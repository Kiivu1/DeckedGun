using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Piezas para crear por código cualquier pantalla del juego con el mismo estilo que la de inicio: letra en negrita
// cursiva, azul muy oscuro, amarillo para lo importante y los marcos y botones dibujados (EstiloMenus).
// Las posiciones van desde el centro del padre, en una pantalla de 1920 x 1080.
public static class Interfaz
{
    public const FontStyles Letra = FontStyles.Bold | FontStyles.Italic;

    public static readonly Color Tinta = new Color(0.05f, 0.05f, 0.24f);            // Letra de los botones y bordes
    public static readonly Color Oscuro = new Color(0.05f, 0.04f, 0.2f, 0.78f);     // Cajas y paneles
    public static readonly Color Velo = new Color(0.05f, 0.03f, 0.16f, 0.62f);       // Lo que oscurece el juego detrás de un menú
    public static readonly Color Amarillo = new Color(1f, 0.89f, 0.33f);
    public static readonly Color Rosa = new Color(0.95f, 0.23f, 0.44f);             // Barras, como la de vida
    public static readonly Color Suave = new Color(1f, 1f, 1f, 0.7f);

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
        texto.fontStyle = Letra;
        texto.alignment = alineacion;
        texto.color = Color.white;
        texto.raycastTarget = false;
        return texto;
    }

    // Cuanto más alta la escala, más pequeños salen los bordes y las esquinas del dibujo
    public static Image Dibujar(Image imagen, Sprite dibujo, float escala)
    {
        imagen.sprite = dibujo;
        imagen.type = Image.Type.Sliced;
        imagen.pixelsPerUnitMultiplier = escala;
        return imagen;
    }

    // Ventana con triángulos en las esquinas
    public static Image Marco(Transform padre, string nombre, Vector2 posicion, Vector2 tamano, float escala)
    {
        return Dibujar(Imagen(padre, nombre, Color.white, posicion, tamano), EstiloMenus.Actual.marco, escala);
    }

    public static Button Boton(Transform padre, string contenido, Sprite dibujo, Vector2 posicion, Vector2 tamano, float letra)
    {
        const float Escala = 1.25f;
        Image imagen = Dibujar(Imagen(padre, contenido, Color.white, posicion, tamano), dibujo, Escala);
        Button boton = imagen.gameObject.AddComponent<Button>();
        imagen.gameObject.AddComponent<UIButtonSound>();
        boton.colors = Colores(boton.colors);

        TMP_Text texto = Texto(imagen.transform, contenido, letra, Vector2.zero, tamano);
        Estirar(texto.rectTransform);
        texto.color = Tinta;
        if (dibujo == EstiloMenus.Actual.botonRojo) texto.rectTransform.offsetMin = new Vector2(72f / Escala, 0f); // La flecha ocupa la izquierda
        return boton;
    }

    // El dibujo se multiplica por estos: normal apagado y, el seleccionado (mando o teclado) o con el ratón encima,
    // en amarillo, para que se vea claro en qué botón se está
    public static ColorBlock Colores(ColorBlock colores)
    {
        colores.normalColor = new Color(0.6f, 0.6f, 0.6f);
        colores.highlightedColor = colores.selectedColor = Amarillo;
        colores.pressedColor = new Color(0.6f, 0.6f, 0.6f);
        colores.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f);
        return colores;
    }

    // Una casilla que se pulsa: panel oscuro con un texto y, abajo, una etiqueta (el precio, "Elegir"...) que es lo que se ilumina
    public static Button Casilla(Transform padre, string nombre, string contenido, float letra, string enEtiqueta, Sprite dibujo,
        out TMP_Text texto, out TMP_Text etiqueta, Sprite icono = null)
    {
        const float Alto = 48f, Margen = 8f;
        Image panel = Imagen(padre, nombre, Oscuro, Vector2.zero, Vector2.zero);

        texto = Texto(panel.transform, contenido, letra, Vector2.zero, Vector2.zero);
        Estirar(texto.rectTransform);
        texto.rectTransform.offsetMin = new Vector2(Margen, Alto + Margen);
        texto.rectTransform.offsetMax = new Vector2(-Margen, -Margen);

        // A la izquierda y con el alto de la casilla. Las cartas miden 4 x 5
        if (icono != null)
        {
            Image carta = Imagen(panel.transform, "Icono", Color.white, Vector2.zero, Vector2.zero);
            carta.sprite = icono;
            carta.preserveAspect = true;
            RectTransform rtCarta = carta.rectTransform;
            rtCarta.anchorMin = Vector2.zero;
            rtCarta.anchorMax = new Vector2(0.33f, 1f);
            rtCarta.offsetMin = new Vector2(Margen, Alto + Margen * 2f);
            rtCarta.offsetMax = new Vector2(0f, -Margen);
            texto.rectTransform.anchorMin = new Vector2(0.33f, 0f);
        }

        Image fondo = Dibujar(Imagen(panel.transform, "Etiqueta", Color.white, Vector2.zero, Vector2.zero), dibujo, 2.4f);
        RectTransform rt = fondo.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(Margen, Margen);
        rt.offsetMax = new Vector2(-Margen, Margen + Alto);
        etiqueta = Texto(fondo.transform, enEtiqueta, 24f, Vector2.zero, Vector2.zero);
        Estirar(etiqueta.rectTransform);
        etiqueta.color = Tinta;

        Button boton = panel.gameObject.AddComponent<Button>();
        boton.targetGraphic = fondo;
        boton.colors = Colores(boton.colors);
        return boton;
    }

    // Barra que se llena de izquierda a derecha cambiando el ancho (sizeDelta.x) de lo que devuelve
    public static RectTransform Barra(Transform padre, Vector2 posicion, float ancho, float alto, float borde = 5f)
    {
        Image fondo = Imagen(padre, "Barra", Tinta, posicion, new Vector2(ancho + borde * 2f, alto + borde * 2f));
        RectTransform relleno = Imagen(fondo.transform, "Relleno", Rosa, Vector2.zero, new Vector2(ancho, alto)).rectTransform;
        relleno.anchorMin = relleno.anchorMax = relleno.pivot = new Vector2(0f, 0.5f);
        relleno.anchoredPosition = new Vector2(borde, 0f);
        return relleno;
    }

    // Ocupa todo el padre
    public static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Centrado arriba del padre, a cierta distancia de su borde superior
    public static void Arriba(RectTransform rt, float distancia, Vector2 tamano)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -distancia);
        rt.sizeDelta = tamano;
    }

    static void Colocar(RectTransform rt, Transform padre, Vector2 posicion, Vector2 tamano)
    {
        rt.SetParent(padre, false);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamano;
    }
}
