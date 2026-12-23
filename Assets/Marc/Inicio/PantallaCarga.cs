using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

// Pantalla de carga con barra. Se crea sola, cambia de escena y se quita cuando todo está listo
// (en la escena del juego, cuando también ha cargado el mapa). Uso: PantallaCarga.Cargar("SampleScene")
// También puede tapar otro trabajo, como el cambio de mapa: PantallaCarga.Tapar(corrutina)
// Si se le da un vídeo, espera quieto en el primer fotograma mientras carga y se ve entero después, para que no vaya a tirones.
// Se puede saltar con Intro.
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
    private Canvas lienzo;
    private VideoCarga video;
    private VideoPlayer reproductor;
    private RenderTexture imagenVideo;

    public static bool Activa => actual != null;

    public static void Cargar(string escena)
    {
        if (Crear()) actual.StartCoroutine(actual.Proceso(escena));
    }

    // Se pone, hace el trabajo y se quita. Con vídeo, el trabajo tiene que llamar a VerVideo cuando ya esté todo cargado
    public static void Tapar(IEnumerator trabajo, VideoCarga video = null)
    {
        if (Crear(video)) actual.StartCoroutine(actual.ProcesoTapado(trabajo));
    }

    // Reproduce el vídeo y espera a que acabe o a que lo salten. Si no hay pantalla de carga o no tiene vídeo, no hace nada
    public static IEnumerator VerVideo()
    {
        if (actual != null && actual.reproductor != null) yield return actual.Reproducir();
    }

    static bool Crear(VideoCarga video = null)
    {
        if (actual != null) return false;
        actual = new GameObject("PantallaCarga").AddComponent<PantallaCarga>();
        DontDestroyOnLoad(actual.gameObject);
        actual.video = video != null && video.clip != null ? video : null;
        actual.CrearUI();
        return true;
    }

    void OnDestroy()
    {
        if (imagenVideo != null) imagenVideo.Release();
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

        // Con vídeo, la barra la mueve Reproducir
        for (float t = 0f; !hecho || (video == null && t < TiempoMinimo); t += Time.unscaledDeltaTime)
        {
            if (video == null) Progreso(Mathf.Min(0.95f, t / TiempoMinimo));
            yield return null;
        }
        yield return Quitar();
    }

    IEnumerator Reproducir()
    {
        // Si el vídeo falla, no se queda aquí para siempre
        float limite = Time.unscaledTime + 3f;
        while (!reproductor.isPrepared && Time.unscaledTime < limite) yield return null;
        if (!reproductor.isPrepared)
        {
            Debug.LogWarning($"No se ha podido preparar el vídeo de carga {video.name}");
            yield break;
        }

        float duracion = (float)reproductor.length;
        limite = Time.unscaledTime + duracion + 2f;
        int siguiente = 0;
        bool acabado = false;
        reproductor.loopPointReached += _ => acabado = true;
        reproductor.Play();

        while (!acabado && Time.unscaledTime < limite && !QuiereSaltar())
        {
            float t = (float)reproductor.time;
            while (siguiente < video.sonidos.Length && t >= video.sonidos[siguiente].segundo)
            {
                AudioManager.Play(video.sonidos[siguiente].sonido);
                siguiente++;
            }
            Progreso(t / duracion);
            yield return null;
        }
        reproductor.Pause();
    }

    // Ni clic ni Espacio: se puede llegar disparando o saltando y se quitaría sin querer
    static bool QuiereSaltar() => Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;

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
        Canvas canvas = lienzo = Interfaz.Lienzo("Canvas", transform, 500);
        grupo = canvas.gameObject.AddComponent<CanvasGroup>();

        Interfaz.Estirar(Interfaz.Imagen(canvas.transform, "Fondo", new Color(0.05f, 0.05f, 0.07f), Vector2.zero, Vector2.zero).rectTransform);
        if (video != null) CrearVideo();

        // Con vídeo, todo va abajo para no taparlo
        float y = video != null ? -390f : 0f;
        TMP_Text titulo = Interfaz.Texto(canvas.transform, "CARGANDO", video != null ? 40f : 64f, new Vector2(0f, y + (video != null ? 0f : 40f)), new Vector2(1000f, 90f));
        titulo.fontStyle = FontStyles.Bold;
        titulo.color = Interfaz.Dorado;

        Image fondoBarra = Interfaz.Imagen(canvas.transform, "Barra", Interfaz.Gris, new Vector2(0f, y - 40f), new Vector2(AnchoBarra, 14f));
        Image relleno = Interfaz.Imagen(fondoBarra.transform, "Relleno", Interfaz.Dorado, Vector2.zero, new Vector2(0f, 14f));
        barra = relleno.rectTransform;
        barra.anchorMin = barra.anchorMax = barra.pivot = new Vector2(0f, 0.5f);
        barra.anchoredPosition = Vector2.zero;

        TMP_Text consejo = Interfaz.Texto(canvas.transform, Consejos[Random.Range(0, Consejos.Length)], 30f, new Vector2(0f, y - (video != null ? 85f : 110f)), new Vector2(1500f, 60f));
        consejo.color = video != null ? Color.white : Interfaz.Suave;
        if (video == null) return;

        TMP_Text saltar = Interfaz.Texto(canvas.transform, "Intro para saltar", 24f, new Vector2(790f, -505f), new Vector2(300f, 40f), TextAlignmentOptions.Right);
        saltar.color = Interfaz.Suave;
    }

    // A pantalla completa, recortando lo que sobre si la pantalla no es 16:9, y con una banda oscura abajo para leer el texto
    void CrearVideo()
    {
        imagenVideo = new RenderTexture((int)video.clip.width, (int)video.clip.height, 0);
        reproductor = gameObject.AddComponent<VideoPlayer>();
        reproductor.playOnAwake = false;
        reproductor.source = VideoSource.VideoClip;
        reproductor.clip = video.clip;
        reproductor.renderMode = VideoRenderMode.RenderTexture;
        reproductor.targetTexture = imagenVideo;
        reproductor.audioOutputMode = VideoAudioOutputMode.None;
        reproductor.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; // El juego está en pausa mientras se ve
        reproductor.isLooping = false;

        // Deja puesto el primer fotograma en cuanto lo tiene
        reproductor.prepareCompleted += p => p.StepForward();
        reproductor.Prepare();

        RawImage imagen = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
        imagen.transform.SetParent(lienzo.transform, false);
        imagen.texture = imagenVideo;
        AspectRatioFitter proporcion = imagen.GetComponent<AspectRatioFitter>();
        proporcion.aspectRatio = (float)video.clip.width / video.clip.height;
        proporcion.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        RectTransform banda = Interfaz.Imagen(lienzo.transform, "Banda", new Color(0f, 0f, 0f, 0.6f), Vector2.zero, Vector2.zero).rectTransform;
        banda.anchorMin = Vector2.zero;
        banda.anchorMax = new Vector2(1f, 0f);
        banda.pivot = new Vector2(0.5f, 0f);
        banda.sizeDelta = new Vector2(0f, 190f);
    }
}
