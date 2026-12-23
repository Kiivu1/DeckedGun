using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Pantalla de fin de partida. Va en la raíz de GameOverCanvas, en SampleScene, que está desactivado: al morir,
// PlayerHealth llama a Mostrar, el juego va a cámara lenta hasta pararse y sale la ventana con la ronda a la que
// se ha llegado y el récord, para volver a jugar o ir al menú.
//  - Se edita como cualquier Canvas: para verlo, se activa; al acabar, se desactiva otra vez
//    (si se queda activo, se esconde solo al empezar).
//  - En los textos, {ronda}, {mapa} y {record} se cambian por los datos de la partida. Si un texto queda vacío, se esconde.
//  - Los botones se conectan desde aquí: no hace falta ponerles nada en OnClick.
// La partida guardada ya se ha reiniciado antes (GestorPartida.AlMorir): solo se conserva el récord.
public class PantallaGameOver : MonoBehaviour
{
    private const float CamaraLenta = 1.2f; // Segundos reales hasta que el juego se para del todo
    private const float Fundido = 0.6f;     // Segundos reales que tarda en aparecer la ventana

    [Header("Piezas del Canvas")]
    public CanvasGroup grupo;          // En la raíz: hace aparecer todo poco a poco
    public TMP_Text textoRonda;        // "Has caído en la ronda {ronda}"
    public TMP_Text textoMapa;         // "{mapa}"
    public TMP_Text textoRecord;       // "Récord: {record}"
    public Button botonVolver;         // Empieza una partida nueva en la misma ranura
    public Button botonMenu;           // Vuelve a la pantalla de inicio

    // Mientras está, no se abren los ajustes con Esc ni se salta de mapa
    public static bool Activa { get; private set; }

    private string plantillaRonda, plantillaMapa, plantillaRecord;
    private bool preparada;

    public static void Mostrar()
    {
        if (Activa) return;

        PantallaGameOver pantalla = FindFirstObjectByType<PantallaGameOver>(FindObjectsInactive.Include);
        if (pantalla == null)
        {
            Debug.LogError("PantallaGameOver: la escena no tiene GameOverCanvas.");
            return;
        }
        Activa = true; // Antes de activarla: si no, Awake la escondería

        GameInput.Block(pantalla);
        pantalla.Preparar();
        pantalla.gameObject.SetActive(true);
        pantalla.StartCoroutine(pantalla.Aparecer());
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar() => Activa = false;

    void Awake()
    {
        // Se ha quedado activada en la escena al editarla: no tiene que verse hasta morir
        if (!Activa) gameObject.SetActive(false);
    }

    // Se guardan los textos tal como están en la escena, con sus marcas, y se conectan los botones
    void Preparar()
    {
        if (preparada) return;
        preparada = true;
        if (textoRonda != null) plantillaRonda = textoRonda.text;
        if (textoMapa != null) plantillaMapa = textoMapa.text;
        if (textoRecord != null) plantillaRecord = textoRecord.text;
        if (botonVolver != null) botonVolver.onClick.AddListener(() => Ir(PantallaInicio.EscenaJuego));
        if (botonMenu != null) botonMenu.onClick.AddListener(() => Ir(GestorPartida.EscenaInicio));
    }

    void OnDestroy()
    {
        if (!Activa) return;
        Activa = false;
        GameInput.Unblock(this);
    }

    // Con tiempo real: el juego se va parando mientras tanto
    IEnumerator Aparecer()
    {
        RellenarTextos();
        if (grupo != null)
        {
            grupo.alpha = 0f;
            grupo.interactable = grupo.blocksRaycasts = false;
        }

        for (float t = 0f; t < CamaraLenta; t += Time.unscaledDeltaTime)
        {
            float queda = 1f - t / CamaraLenta;
            Time.timeScale = queda * queda;
            yield return null;
        }
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (grupo != null)
        {
            for (float t = 0f; t < Fundido; t += Time.unscaledDeltaTime)
            {
                grupo.alpha = t / Fundido;
                yield return null;
            }
            grupo.alpha = 1f;
            grupo.interactable = grupo.blocksRaycasts = true;
        }

        // Con el mando se empieza en "Volver a jugar"
        if (EventSystem.current == null && FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        if (EventSystem.current != null && botonVolver != null) EventSystem.current.SetSelectedGameObject(botonVolver.gameObject);
    }

    void RellenarTextos()
    {
        WaveManager oleadas = FindFirstObjectByType<WaveManager>();
        int ronda = oleadas != null ? Mathf.Max(1, oleadas.CurrentWave) : 1;

        SelectorMapas selector = FindFirstObjectByType<SelectorMapas>();
        string mapa = selector != null && selector.MapaActual != null ? selector.MapaActual.cardName : "";

        // El récord ya está guardado: GestorPartida lo apunta al acabar cada ronda
        DatosPartida datos = Partidas.Actual != 0 ? Partidas.Leer(Partidas.Actual) : null;
        string record = datos != null && datos.record > 0 ? $"{datos.record} {(datos.record == 1 ? "ronda" : "rondas")}" : "";

        Rellenar(textoRonda, plantillaRonda, "{ronda}", ronda.ToString());
        Rellenar(textoMapa, plantillaMapa, "{mapa}", mapa);
        Rellenar(textoRecord, plantillaRecord, "{record}", record);
    }

    // Sin dato (por ejemplo, sin récord todavía) el texto entero se esconde
    static void Rellenar(TMP_Text texto, string plantilla, string marca, string valor)
    {
        if (texto == null || plantilla == null) return;
        bool usaMarca = plantilla.Contains(marca);
        texto.gameObject.SetActive(!usaMarca || !string.IsNullOrEmpty(valor));
        texto.text = plantilla.Replace(marca, valor);
    }

    // La pantalla de carga vuelve a poner el tiempo en marcha al acabar de cargar
    void Ir(string escena)
    {
        if (botonVolver != null) botonVolver.interactable = false;
        if (botonMenu != null) botonMenu.interactable = false;
        PantallaCarga.Cargar(escena);
    }
}
