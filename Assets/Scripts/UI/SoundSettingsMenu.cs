using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Menú de sonido: un slider de volumen por categoría (General, Música, Efectos, Interfaz).
// No hay que ponerlo en ninguna escena: se crea solo al arrancar y sobrevive a los cambios de escena.
//
// - En partida se abre y se cierra con Esc. Mientras está abierto, el juego se pausa y se bloquean
//   el movimiento, la cámara y el disparo (igual que en la tienda).
// - Desde otro script (por ejemplo, un botón "Opciones" del menú principal): SoundSettingsMenu.Open()
//
// Los volúmenes se aplican al momento y se guardan al cerrar (GameAudioSettings).
[DefaultExecutionOrder(-100)] // Lee Esc antes que la tienda: si la tienda está abierta, Esc solo la cierra a ella
public class SoundSettingsMenu : MonoBehaviour
{
    private static SoundSettingsMenu instance;

    [Tooltip("Abrir y cerrar con Esc")]
    public bool openWithEscape = true;

    [Tooltip("Pausar el juego y bloquear los controles del jugador mientras está abierto")]
    public bool pauseGame = true;

    // Se lanza al cerrar (por ejemplo, para que el menú principal vuelva a mostrar sus botones)
    public static event Action OnClosed;

    public static bool IsOpen => instance != null && instance.isOpen;

    // Filas del menú: categoría, texto y sonido de muestra al mover el slider
    private static readonly (AudioCategory category, string label)[] Rows =
    {
        (AudioCategory.Master, "General"),
        (AudioCategory.Music, "Música"),
        (AudioCategory.SFX, "Efectos"),
        (AudioCategory.UI, "Interfaz"),
    };

    private const float PreviewInterval = 0.25f; // Segundos mínimos entre sonidos de muestra al arrastrar

    private static readonly Color Overlay = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color WindowColor = new Color(0.1f, 0.1f, 0.13f, 0.97f);
    private static readonly Color TrackColor = new Color(0.25f, 0.25f, 0.32f, 1f);
    private static readonly Color AccentColor = new Color(1f, 0.835f, 0.29f, 1f); // Mismo amarillo que los precios de la tienda
    private static readonly Color ButtonColor = new Color(0.25f, 0.25f, 0.32f, 1f);

    private GameObject panel;
    private readonly Dictionary<AudioCategory, (Slider slider, TMP_Text value)> sliders =
        new Dictionary<AudioCategory, (Slider, TMP_Text)>();

    private bool isOpen;
    private float lastPreviewTime = float.NegativeInfinity;

    // Estado anterior a abrir el menú, para dejarlo todo igual al cerrar
    private float previousTimeScale = 1f;
    private CursorLockMode previousLockState;
    private bool previousCursorVisible;
    private readonly List<Behaviour> disabledControls = new List<Behaviour>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void CreateInstance()
    {
        if (instance != null) return;

        GameObject menuObject = new GameObject("SoundSettingsMenu");
        DontDestroyOnLoad(menuObject);
        menuObject.AddComponent<SoundSettingsMenu>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (!openWithEscape || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        if (isOpen) Close();
        else if (!IsShopOpen()) Open();
    }

    // ---------- API pública ----------

    public static void Open()
    {
        if (instance != null) instance.Show();
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    // ---------- Abrir y cerrar ----------

    void Show()
    {
        if (isOpen) return;
        isOpen = true;

        if (panel == null) BuildUI();
        EnsureEventSystem();

        RefreshSliders();
        panel.SetActive(true);

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseGame)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            DisablePlayerControls();
        }

        // Selecciona el primer slider para poder usar el menú también con teclado
        EventSystem.current.SetSelectedGameObject(sliders[Rows[0].category].slider.gameObject);
        AudioManager.Play(AudioManager.Sounds.shopOpen);
    }

    void Hide()
    {
        if (!isOpen) return;
        isOpen = false;

        panel.SetActive(false);
        GameAudioSettings.Save();

        Cursor.lockState = previousLockState;
        Cursor.visible = previousCursorVisible;

        if (pauseGame)
        {
            Time.timeScale = previousTimeScale;
            RestorePlayerControls();
        }

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        AudioManager.Play(AudioManager.Sounds.shopClose);
        OnClosed?.Invoke();
    }

    // Igual que la tienda: sin esto el jugador seguiría girando la cámara o cambiando de arma con el menú abierto
    void DisablePlayerControls()
    {
        disabledControls.Clear();
        DisableAll<PlayerMovement>();
        DisableAll<Camara>();
        DisableAll<InventoryCard>();
    }

    void DisableAll<T>() where T : Behaviour
    {
        foreach (T control in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (!control.enabled) continue;
            control.enabled = false;
            disabledControls.Add(control);
        }
    }

    void RestorePlayerControls()
    {
        foreach (Behaviour control in disabledControls)
        {
            if (control != null) control.enabled = true; // Puede haberse destruido si cambió la escena
        }
        disabledControls.Clear();
    }

    static bool IsShopOpen()
    {
        foreach (Tienda tienda in FindObjectsByType<Tienda>(FindObjectsSortMode.None))
        {
            if (tienda.EstaAbierta) return true;
        }
        return false;
    }

    // La UI necesita un EventSystem para recibir clics. Las escenas del juego ya lo tienen;
    // si alguna no, se crea uno en esa escena
    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        EventSystem.current = eventSystem.GetComponent<EventSystem>();
    }

    // ---------- Volúmenes ----------

    void RefreshSliders()
    {
        foreach (var row in Rows)
        {
            float volume = GameAudioSettings.GetVolume(row.category);
            sliders[row.category].slider.SetValueWithoutNotify(volume);
            UpdateValueText(row.category, volume);
        }
    }

    void OnSliderChanged(AudioCategory category, float volume)
    {
        GameAudioSettings.SetVolume(category, volume);
        UpdateValueText(category, volume);
        PlayPreview(category);
    }

    void UpdateValueText(AudioCategory category, float volume)
    {
        sliders[category].value.text = Mathf.RoundToInt(volume * 100f) + "%";
    }

    // Un sonido de la categoría para oír cómo queda el volumen. La música ya está sonando
    void PlayPreview(AudioCategory category)
    {
        if (Time.unscaledTime - lastPreviewTime < PreviewInterval) return;
        lastPreviewTime = Time.unscaledTime;

        switch (category)
        {
            case AudioCategory.Master:
            case AudioCategory.SFX:
                AudioManager.Play(AudioManager.Sounds.pistolShot);
                break;
            case AudioCategory.UI:
                AudioManager.Play(AudioManager.Sounds.buttonClick);
                break;
        }
    }

    void ResetToDefaults()
    {
        foreach (var row in Rows)
        {
            GameAudioSettings.SetVolume(row.category, 1f);
        }
        RefreshSliders();
    }

    // ---------- Creación de la interfaz por código ----------

    void BuildUI()
    {
        GameObject canvasObject = new GameObject("SoundSettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // Por encima del HUD y de la tienda

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Fondo oscuro de toda la pantalla
        panel = CreateImage("SoundSettings", canvasObject.transform, Overlay).gameObject;
        Stretch(panel.GetComponent<RectTransform>());

        // Ventana central
        RectTransform window = CreateImage("Window", panel.transform, WindowColor).rectTransform;
        window.sizeDelta = new Vector2(900, 640);

        TMP_Text title = CreateText(window, "SONIDO", 56);
        title.fontStyle = FontStyles.Bold;
        PlaceTop(title.rectTransform, new Vector2(0, -30), new Vector2(600, 80));

        for (int i = 0; i < Rows.Length; i++)
        {
            CreateRow(window, Rows[i].category, Rows[i].label, -160 - i * 95);
        }

        Button reset = CreateButton(window, "Restablecer", ButtonColor, new Vector2(-150, 70));
        reset.onClick.AddListener(ResetToDefaults);

        Button back = CreateButton(window, "Volver", new Color(0.6f, 0.15f, 0.15f, 1f), new Vector2(150, 70));
        back.onClick.AddListener(Hide);

        TMP_Text hint = CreateText(window, "Esc para volver", 22);
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        PlaceBottom(hint.rectTransform, new Vector2(0, 15), new Vector2(600, 35));

        panel.SetActive(false);
    }

    // Una fila: nombre a la izquierda, slider en el centro y porcentaje a la derecha
    void CreateRow(RectTransform window, AudioCategory category, string label, float y)
    {
        TMP_Text labelText = CreateText(window, label, 34);
        labelText.alignment = TextAlignmentOptions.MidlineLeft;
        PlaceTopLeft(labelText.rectTransform, new Vector2(70, y), new Vector2(220, 60));

        Slider slider = CreateSlider(window);
        PlaceTopLeft((RectTransform)slider.transform, new Vector2(300, y), new Vector2(400, 60));
        slider.onValueChanged.AddListener(volume => OnSliderChanged(category, volume));

        TMP_Text value = CreateText(window, "100%", 32);
        value.alignment = TextAlignmentOptions.MidlineRight;
        value.color = AccentColor;
        PlaceTopLeft(value.rectTransform, new Vector2(720, y), new Vector2(110, 60));

        sliders[category] = (slider, value);
    }

    // Slider horizontal de 0 a 1, con la misma estructura que el que crea Unity desde el menú GameObject > UI
    Slider CreateSlider(Transform parent)
    {
        GameObject root = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        root.transform.SetParent(parent, false);

        // Barra de fondo, centrada en vertical
        RectTransform background = CreateImage("Background", root.transform, TrackColor).rectTransform;
        background.anchorMin = new Vector2(0f, 0.38f);
        background.anchorMax = new Vector2(1f, 0.62f);
        background.offsetMin = background.offsetMax = Vector2.zero;

        // Parte rellena (el Slider la estira según el valor)
        RectTransform fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(root.transform, false);
        fillArea.anchorMin = new Vector2(0f, 0.38f);
        fillArea.anchorMax = new Vector2(1f, 0.62f);
        fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;

        // El Slider solo ajusta el anclaje horizontal: el vertical se deja estirado aquí
        RectTransform fill = CreateImage("Fill", fillArea, AccentColor).rectTransform;
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(0f, 1f);
        fill.sizeDelta = Vector2.zero;

        // Tirador
        RectTransform handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(root.transform, false);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(14f, 0f);
        handleArea.offsetMax = new Vector2(-14f, 0f);

        Image handle = CreateImage("Handle", handleArea, Color.white);
        handle.rectTransform.anchorMin = new Vector2(0f, 0.15f);
        handle.rectTransform.anchorMax = new Vector2(0f, 0.85f);
        handle.rectTransform.sizeDelta = new Vector2(28f, 0f);

        Slider slider = root.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;

        ColorBlock colors = slider.colors;
        colors.highlightedColor = AccentColor;
        colors.selectedColor = AccentColor;
        colors.pressedColor = new Color(0.85f, 0.7f, 0.2f, 1f);
        slider.colors = colors;

        return slider;
    }

    Button CreateButton(RectTransform parent, string label, Color color, Vector2 position)
    {
        Image image = CreateImage(label, parent, color);
        PlaceBottom(image.rectTransform, position, new Vector2(260, 70));

        Button button = image.gameObject.AddComponent<Button>();
        image.gameObject.AddComponent<UIButtonSound>();

        TMP_Text text = CreateText(image.transform, label, 32);
        Stretch(text.rectTransform);
        text.raycastTarget = false;

        return button;
    }

    static Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    static TMP_Text CreateText(Transform parent, string content, float size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    // Ocupa todo el padre
    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Centrado arriba del padre
    static void PlaceTop(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    // Centrado abajo del padre
    static void PlaceBottom(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    // Desde la esquina superior izquierda del padre
    static void PlaceTopLeft(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }
}
