using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class SoundSettingsMenu : MonoBehaviour
{
    private static SoundSettingsMenu instance;

    [Header("Comportamiento")]
    [Tooltip("Abrir y cerrar con Esc")]
    public bool openWithEscape = true;

    [Tooltip("Pausar el juego y bloquear los controles del jugador mientras está abierto")]
    public bool pauseGame = true;

    [Tooltip("Mantener este objeto al cambiar de escena")]
    [SerializeField] private bool dontDestroyOnLoad = true;

    [Header("UI en escena")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Slider masterSlider;
    [SerializeField] private TMP_Text masterValue;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private TMP_Text musicValue;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TMP_Text sfxValue;
    [SerializeField] private Slider uiSlider;
    [SerializeField] private TMP_Text uiValue;

    [Header("Controles")]
    [Tooltip("Sensibilidad de la cámara, a los lados (X) y arriba y abajo (Y). Si se dejan vacíos, se crean dos filas " +
             "iguales que la del volumen de UI, debajo de ella, y se recolocan las demás para que quepan")]
    [SerializeField] private Slider sensitivityXSlider;
    [SerializeField] private TMP_Text sensitivityXValue;
    [SerializeField] private Slider sensitivityYSlider;
    [SerializeField] private TMP_Text sensitivityYValue;

    [SerializeField] private Button resetButton;
    [SerializeField] private Button backButton;

    public static event Action OnClosed;
    public static bool IsOpen => instance != null && instance.isOpen;

    private static readonly AudioCategory[] Categories =
    {
        AudioCategory.Master,
        AudioCategory.Music,
        AudioCategory.SFX,
        AudioCategory.UI,
    };

    private const float PreviewInterval = 0.25f;
    private const float RowStep = 70f;      // Distancia entre las filas de sliders del panel
    private const float SlidersRise = 76f;  // Lo que sube el bloque de sliders para que quepan las filas de sensibilidad

    private readonly Dictionary<AudioCategory, (Slider slider, TMP_Text value)> sliders =
        new Dictionary<AudioCategory, (Slider, TMP_Text)>();

    private bool isOpen;
    private float lastPreviewTime = float.NegativeInfinity;
    private float previousTimeScale = 1f;
    private CursorLockMode previousLockState;
    private bool previousCursorVisible;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (dontDestroyOnLoad)
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        if (sensitivityXSlider == null && sensitivityYSlider == null) CreateSensitivityRows();
        RebindUI();
        RefreshSliders();

        if (panel != null) panel.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupDuplicateEventSystems();
        RebindUI();
        RefreshSliders();
    }

    void OnApplicationQuit()
    {
        GameAudioSettings.Save();
    }

    void Update()
    {
        if (!openWithEscape || !GameInput.Pause.WasPressedThisFrame()) return;

        if (isOpen) Close();
        else if (!IsShopOpen() && !IsLoading() && !PantallaGameOver.Activa) Open();
    }

    public static void Open()
    {
        if (instance != null) instance.Show();
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    void Show()
    {
        if (isOpen) return;
        isOpen = true;

        CleanupDuplicateEventSystems();
        EnsureEventSystem();
        RebindUI();
        RefreshSliders();

        if (panel != null)
        {
            panel.SetActive(true);
            CanvasGroup cg = panel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }

        previousLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseGame)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            GameInput.Block(this);
        }

        Slider firstSlider = GetFirstConfiguredSlider();
        if (EventSystem.current != null && firstSlider != null)
        {
            EventSystem.current.SetSelectedGameObject(firstSlider.gameObject);
        }

        AudioManager.Play(AudioManager.Sounds.shopOpen);
    }

    void Hide()
    {
        if (!isOpen) return;
        isOpen = false;

        if (panel != null) panel.SetActive(false);
        GameAudioSettings.Save();

        Cursor.lockState = previousLockState;
        Cursor.visible = previousCursorVisible;

        if (pauseGame)
        {
            Time.timeScale = previousTimeScale;
            GameInput.Unblock(this);
        }

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        AudioManager.Play(AudioManager.Sounds.shopClose);
        OnClosed?.Invoke();
    }

    static bool IsShopOpen()
    {
        foreach (Tienda tienda in FindObjectsByType<Tienda>(FindObjectsSortMode.None))
        {
            if (tienda.EstaAbierta) return true;
        }
        return false;
    }

    // Mientras se carga una escena o un mapa, la carga pausa el juego y lo reanuda al acabar. Si el menú se abriera
    // entonces, guardaría esa pausa y al cerrarse la volvería a poner: el juego se quedaría congelado
    static bool IsLoading()
    {
        if (PantallaCarga.Activa) return true;
        foreach (SelectorMapas selector in FindObjectsByType<SelectorMapas>(FindObjectsSortMode.None))
        {
            if (selector.Cargando) return true;
        }
        return false;
    }

    static void CleanupDuplicateEventSystems()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
        if (systems.Length <= 1) return;

        EventSystem keep = EventSystem.current != null ? EventSystem.current : systems[0];
        foreach (EventSystem es in systems)
        {
            if (es != keep) Destroy(es.gameObject);
        }
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        EventSystem existing = FindFirstObjectByType<EventSystem>();
        if (existing != null) return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    void RebindUI()
    {
        sliders.Clear();
        BindSlider(AudioCategory.Master, masterSlider, masterValue);
        BindSlider(AudioCategory.Music, musicSlider, musicValue);
        BindSlider(AudioCategory.SFX, sfxSlider, sfxValue);
        BindSlider(AudioCategory.UI, uiSlider, uiValue);
        BindSensitivity();
        BindButtons();
    }

    // Añade debajo de la fila del volumen de UI dos copias suyas, Sens. X y Sens. Y. Para que quepan sin bajar los
    // botones, todas las filas quedan a RowStep de distancia, el bloque sube SlidersRise y el fondo de las filas de
    // abajo (SecondaryPanel) se alarga hasta las nuevas
    void CreateSensitivityRows()
    {
        if (masterSlider == null || musicSlider == null || sfxSlider == null || uiSlider == null) return;

        RectTransform[] rows = { Row(masterSlider), Row(musicSlider), Row(sfxSlider), Row(uiSlider) };
        float top = rows[0].anchoredPosition.y;
        float musicBefore = rows[1].anchoredPosition.y;
        for (int i = 1; i < rows.Length; i++) SetY(rows[i], top - RowStep * i);

        sensitivityXSlider = CopyRow(rows[3], top - RowStep * 4, "Sens. X", out sensitivityXValue);
        sensitivityYSlider = CopyRow(rows[3], top - RowStep * 5, "Sens. Y", out sensitivityYValue);

        Transform block = rows[0].parent;
        if (block is RectTransform blockRect) blockRect.anchoredPosition += new Vector2(0f, SlidersRise);

        if (block.Find("SecondaryPanel") is RectTransform background)
        {
            float extra = RowStep * 2f;
            background.anchoredPosition += new Vector2(0f, rows[1].anchoredPosition.y - musicBefore - extra / 2f);
            background.sizeDelta += new Vector2(0f, extra);
        }
    }

    static RectTransform Row(Slider slider) => (RectTransform)slider.transform.parent;

    static void SetY(RectTransform rt, float y) => rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);

    Slider CopyRow(RectTransform row, float y, string label, out TMP_Text value)
    {
        RectTransform copy = (RectTransform)Instantiate(row.gameObject, row.parent).transform;
        copy.name = "Value - " + label;
        SetY(copy, y);

        value = null;
        foreach (TMP_Text text in copy.GetComponentsInChildren<TMP_Text>())
        {
            if (uiValue != null && text.name == uiValue.name) value = text;
            else text.text = label;
        }
        return copy.GetComponentInChildren<Slider>();
    }

    void BindSensitivity()
    {
        BindSensitivitySlider(sensitivityXSlider, GameControlSettings.SetSensitivityX);
        BindSensitivitySlider(sensitivityYSlider, GameControlSettings.SetSensitivityY);
    }

    // El slider cuenta en pasos de GameControlSettings.SensitivityStep (con 0.1: de 2 a 30), así cada pulsación del
    // mando o de las flechas suma un paso y con el ratón también va de paso en paso
    void BindSensitivitySlider(Slider slider, Action<float> set)
    {
        if (slider == null) return;

        slider.interactable = true;
        slider.wholeNumbers = true;
        slider.minValue = SensitivityToSteps(GameControlSettings.MinSensitivity);
        slider.maxValue = SensitivityToSteps(GameControlSettings.MaxSensitivity);
        slider.onValueChanged.RemoveAllListeners();
        slider.onValueChanged.AddListener(steps =>
        {
            set(steps * GameControlSettings.SensitivityStep);
            UpdateSensitivityText();
        });
    }

    static float SensitivityToSteps(float sensitivity) => Mathf.Round(sensitivity / GameControlSettings.SensitivityStep);

    void UpdateSensitivityText()
    {
        if (sensitivityXValue != null) sensitivityXValue.text = $"{GameControlSettings.SensitivityX:0.0}x";
        if (sensitivityYValue != null) sensitivityYValue.text = $"{GameControlSettings.SensitivityY:0.0}x";
    }

    void BindSlider(AudioCategory category, Slider slider, TMP_Text valueText)
    {
        if (slider == null) return;

        slider.interactable = true;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.onValueChanged.RemoveAllListeners();
        slider.onValueChanged.AddListener(volume => OnSliderChanged(category, volume));

        sliders[category] = (slider, valueText);
    }

    void BindButtons()
    {
        if (resetButton != null)
        {
            resetButton.interactable = true;
            resetButton.onClick.RemoveAllListeners();
            resetButton.onClick.AddListener(ResetToDefaults);
        }

        if (backButton != null)
        {
            backButton.interactable = true;
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(Hide);
        }
    }

    Slider GetFirstConfiguredSlider()
    {
        foreach (AudioCategory category in Categories)
        {
            if (sliders.TryGetValue(category, out var entry) && entry.slider != null)
                return entry.slider;
        }
        return null;
    }

    void RefreshSliders()
    {
        foreach (AudioCategory category in Categories)
        {
            if (!sliders.TryGetValue(category, out var entry)) continue;

            float volume = GameAudioSettings.GetVolume(category);
            entry.slider.SetValueWithoutNotify(volume);
            UpdateValueText(category, volume);
        }

        if (sensitivityXSlider != null) sensitivityXSlider.SetValueWithoutNotify(SensitivityToSteps(GameControlSettings.SensitivityX));
        if (sensitivityYSlider != null) sensitivityYSlider.SetValueWithoutNotify(SensitivityToSteps(GameControlSettings.SensitivityY));
        UpdateSensitivityText();
    }

    void OnSliderChanged(AudioCategory category, float volume)
    {
        GameAudioSettings.SetVolume(category, volume);
        UpdateValueText(category, volume);
        PlayPreview(category);
    }

    void UpdateValueText(AudioCategory category, float volume)
    {
        if (!sliders.TryGetValue(category, out var entry) || entry.value == null) return;
        entry.value.text = Mathf.RoundToInt(volume * 100f) + "%";
    }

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
        foreach (AudioCategory category in Categories)
        {
            GameAudioSettings.SetVolume(category, 1f);
        }
        GameControlSettings.SetSensitivityX(GameControlSettings.DefaultSensitivity);
        GameControlSettings.SetSensitivityY(GameControlSettings.DefaultSensitivity);
        GameAudioSettings.Save(); // Guarda también la sensibilidad (PlayerPrefs)
        RefreshSliders();
    }
}