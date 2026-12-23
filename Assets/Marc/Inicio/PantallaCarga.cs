using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pantalla de carga con barra. Se crea sola, cambia de escena y se quita cuando todo está listo
// (en la escena del juego, cuando también ha cargado el mapa). Uso: PantallaCarga.Cargar("SampleScene")
// También puede tapar otro trabajo, como el cambio de mapa: PantallaCarga.Tapar(corrutina)
public class PantallaCarga : MonoBehaviour
{
    private const float Fundido = 0.25f;
    private const float TiempoMinimo = 1f;   // Para que se pueda leer el consejo
    private const float AnchoBarra = 900f;

    private static readonly string[] Consejos =
    {
        "Las puertas compradas se cierran gratis: úsalas para frenar a los enemigos.",
        "Arreglar una puerta rota cuesta 5 monedas.",
        "La Reimpresión dobla el daño del arma que lleves en la mano.",
        "Tres tréboles en la tragaperras dan el cañón.",
        "En La Cámara Acorazada, cada luz que enciendes abre otra puerta.",
        "En El Gran Casino, reúne los cuatro ases y llévalos a la ruleta.",
        "La partida se guarda sola al acabar cada ronda.",
        "El jefe de la última ronda tiene la llave de la puerta dorada.",
    };

    private static PantallaCarga actual;

    private CanvasGroup grupo;
    private RectTransform barra;

    public static bool Activa => actual != null;

    public static void Cargar(string escena)
    {
        if (Crear()) actual.StartCoroutine(actual.Proceso(escena));
    }

    // Se pone, hace el trabajo y se quita
    public static void Tapar(IEnumerator trabajo)
    {
        if (Crear()) actual.StartCoroutine(actual.ProcesoTapado(trabajo));
    }

    static bool Crear()
    {
        if (actual != null) return false;
        actual = new GameObject("PantallaCarga").AddComponent<PantallaCarga>();
        DontDestroyOnLoad(actual.gameObject);
        actual.CrearUI();
        return true;
    }

    // Con tiempo real: puede empezar con el juego en pausa
    IEnumerator Proceso(string escena)
    {
        yield return Fundir(0f, 1f);
        float inicio = Time.unscaledTime;

        AsyncOperation carga = SceneManager.LoadSceneAsync(escena);
        while (!carga.isDone)
        {
            Progreso(carga.progress * 0.7f);
            yield return null;
        }
        Time.timeScale = 1f; // Hasta aquí, si se sale de una partida, sigue en pausa detrás de esta pantalla

        // La escena del juego carga después el mapa encima
        SelectorMapas selector = FindFirstObjectByType<SelectorMapas>();
        float progreso = 0.7f;
        while (selector != null && (selector.MapaActual == null || selector.Cargando) || Time.unscaledTime - inicio < TiempoMinimo)
        {
            progreso = Mathf.MoveTowards(progreso, 0.95f, Time.unscaledDeltaTime * 0.4f);
            Progreso(progreso);
            yield return null;
        }

        yield return Quitar();
    }

    IEnumerator ProcesoTapado(IEnumerator trabajo)
    {
        yield return Fundir(0f, 1f);
        bool hecho = false;
        StartCoroutine(Hacer());
        IEnumerator Hacer()
        {
            yield return trabajo;
            hecho = true;
        }

        for (float t = 0f; !hecho || t < TiempoMinimo; t += Time.unscaledDeltaTime)
        {
            Progreso(Mathf.Min(0.95f, t / TiempoMinimo));
            yield return null;
        }
        yield return Quitar();
    }

    IEnumerator Quitar()
    {
        Progreso(1f);
        yield return Fundir(1f, 0f);
        actual = null;
        Destroy(gameObject);
    }

    IEnumerator Fundir(float desde, float hasta)
    {
        for (float t = 0f; t < Fundido; t += Time.unscaledDeltaTime)
        {
            grupo.alpha = Mathf.Lerp(desde, hasta, t / Fundido);
            yield return null;
        }
        grupo.alpha = hasta;
    }

    void Progreso(float k) => barra.sizeDelta = new Vector2(AnchoBarra * k, barra.sizeDelta.y);

    void CrearUI()
    {
        Canvas canvas = Interfaz.Lienzo("Canvas", transform, 500);
        grupo = canvas.gameObject.AddComponent<CanvasGroup>();

        Interfaz.Estirar(Interfaz.Imagen(canvas.transform, "Fondo", new Color(0.05f, 0.05f, 0.07f), Vector2.zero, Vector2.zero).rectTransform);
        TMP_Text titulo = Interfaz.Texto(canvas.transform, "CARGANDO", 64f, new Vector2(0f, 40f), new Vector2(1000f, 90f));
        titulo.fontStyle = FontStyles.Bold;
        titulo.color = Interfaz.Dorado;

        Image fondoBarra = Interfaz.Imagen(canvas.transform, "Barra", Interfaz.Gris, new Vector2(0f, -40f), new Vector2(AnchoBarra, 14f));
        Image relleno = Interfaz.Imagen(fondoBarra.transform, "Relleno", Interfaz.Dorado, Vector2.zero, new Vector2(0f, 14f));
        barra = relleno.rectTransform;
        barra.anchorMin = barra.anchorMax = barra.pivot = new Vector2(0f, 0.5f);
        barra.anchoredPosition = Vector2.zero;

        TMP_Text consejo = Interfaz.Texto(canvas.transform, Consejos[Random.Range(0, Consejos.Length)], 30f, new Vector2(0f, -110f), new Vector2(1500f, 60f));
        consejo.color = Interfaz.Suave;
    }
}
