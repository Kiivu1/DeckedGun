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
        BindButtons();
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
        GameAudioSettings.Save();
        RefreshSliders();
    }
}