using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Главное меню: экраны-состояния (главный, режим, заведение, персонаж, настройки),
/// модальное подтверждение выхода и загрузка смены. Вёрстка и действия берутся
/// из префаба MainMenu/MenuCanvas, фон и камера — из сцены.
/// </summary>
public sealed class MainMenuController : MonoBehaviour
{
    private static readonly Color TextColor = new Color(0.950f, 0.940f, 0.915f);
    private static readonly Color MutedColor = new Color(0.690f, 0.680f, 0.655f);
    private static readonly Color DimColor = new Color(0.45f, 0.44f, 0.42f);

    private Canvas _canvas;
    private RectTransform _screens;

    private readonly Dictionary<MenuScreen, RectTransform> _roots = new Dictionary<MenuScreen, RectTransform>();
    private readonly Dictionary<MenuScreen, CanvasGroup> _groups = new Dictionary<MenuScreen, CanvasGroup>();

    private MenuScreen _current = MenuScreen.Main;
    private Coroutine _fade;
    private bool _ready;

    private GameMode _mode = GameMode.Normal;
    private int _lounge;
    private int _appearance;

    private MenuButtonView[] _modeCards;
    private MenuButtonView[] _loungeCards;
    private MenuButtonView[] _presetCards;
    private TextMeshProUGUI[] _presetNames;
    private Image[] _presetSwatches;
    private Image[] _presetAprons;
    private TMP_InputField _nameField;
    private TextMeshProUGUI _presetDescription;
    private TextMeshProUGUI _summary;
    private RectTransform _modeDetails;
    private RectTransform _loungeDetails;
    private Image _underline;
    private MenuButtonView _continueButton;
    private TextMeshProUGUI _continueHint;

    private readonly RectTransform[] _settingsPanels = new RectTransform[3];
    private readonly MenuButtonView[] _settingsTabs = new MenuButtonView[3];
    private readonly List<Action> _settingsSync = new List<Action>();

    private RectTransform _exitModal;
    private RectTransform _loading;
    private Image _loadingFill;
    private TextMeshProUGUI _loadingPercent;
    private TextMeshProUGUI _loadingTitle;
    private TextMeshProUGUI _loadingSubtitle;
    private MenuButtonView _loadingBack;
    private Coroutine _loadingRoutine;

    // ------------------------------------------------------------------ запуск

    public void Initialize()
    {
        _mode = MenuSession.Mode;
        _lounge = Mathf.Max(0, Array.FindIndex(MenuCatalog.Lounges, l => l.Id == MenuSession.Lounge.Id));
        _appearance = MenuSession.Appearance;

        MenuSession.Refresh();

        _canvas = FindSceneCanvas();
        if (_canvas == null)
        {
            Debug.LogError("[MainMenu] В сцене нет префаба MainMenu с объектом MenuCanvas — интерфейс не привязан.");
            return;
        }

        BindRefs();
        WireActions();
        BindSettings();

        _ready = true;
        ShowScreen(MenuScreen.Main, true);
        ApplyLounge(_lounge);
        RefreshSaveState();
    }

    /// <summary>Ищет Canvas префаба меню, размещённого в сцене (MainMenu/MenuCanvas).</summary>
    private static Canvas FindSceneCanvas()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.name == "MenuCanvas" && canvas.transform.parent != null && canvas.transform.parent.name == "MainMenu")
            {
                return canvas;
            }
        }

        return null;
    }

    /// <summary>Действие на кнопке: данные лежат в компоненте на объекте префаба.</summary>
    public static void Attach(GameObject target, MenuActionId id, int index = 0, MenuScreen screen = MenuScreen.Main)
    {
        MenuAction action = target.GetComponent<MenuAction>();
        if (action == null)
        {
            action = target.AddComponent<MenuAction>();
        }

        action.Id = id;
        action.Index = index;
        action.Screen = screen;
    }

    private void WireActions()
    {
        foreach (MenuAction action in _canvas.GetComponentsInChildren<MenuAction>(true))
        {
            Button button = action.GetComponent<Button>();
            if (button == null)
            {
                continue;
            }

            MenuAction captured = action;
            button.onClick.AddListener(() => Dispatch(captured));
        }

        if (_nameField != null)
        {
            _nameField.onValueChanged.AddListener(MenuSession.SetCharacterName);
        }
    }

    private void Dispatch(MenuAction action)
    {
        switch (action.Id)
        {
            case MenuActionId.Screen:
                ShowScreen(action.Screen);
                break;
            case MenuActionId.Continue:
                ContinueLastShift();
                break;
            case MenuActionId.ExitOpen:
                OpenExit();
                break;
            case MenuActionId.ExitConfirm:
                QuitGame();
                break;
            case MenuActionId.ExitCancel:
                CloseExit();
                break;
            case MenuActionId.SelectMode:
                if (action.Index >= 0 && action.Index < MenuCatalog.Modes.Length)
                {
                    SelectMode(MenuCatalog.Modes[action.Index].Mode);
                }

                break;
            case MenuActionId.SelectLounge:
                SelectLounge(action.Index);
                break;
            case MenuActionId.SelectPreset:
                SelectAppearance(action.Index);
                break;
            case MenuActionId.SettingsTab:
                ShowSettingsTab(action.Index);
                break;
            case MenuActionId.ResetSettings:
                MenuSettings.ResetToDefaults();
                RefreshSettingsValues();
                break;
            case MenuActionId.StartShift:
                StartShift();
                break;
            case MenuActionId.LoadingBack:
                CancelLoading();
                break;
        }
    }

    /// <summary>Находит виджеты внутри префаба по именам.</summary>
    private void BindRefs()
    {
        _screens = Find<RectTransform>("Screens");

        foreach (MenuScreen screen in (MenuScreen[])Enum.GetValues(typeof(MenuScreen)))
        {
            RectTransform root = Find<RectTransform>("Screens/Screen" + screen);
            if (root == null)
            {
                continue;
            }

            _roots[screen] = root;
            _groups[screen] = root.GetComponent<CanvasGroup>();
        }

        _modeCards = new MenuButtonView[MenuCatalog.Modes.Length];
        for (int i = 0; i < _modeCards.Length; i++)
        {
            _modeCards[i] = Find<MenuButtonView>("Screens/ScreenMode/Mode" + i);
        }

        _modeDetails = Find<RectTransform>("Screens/ScreenMode/ModeDetails");

        _loungeCards = new MenuButtonView[MenuCatalog.Lounges.Length];
        for (int i = 0; i < _loungeCards.Length; i++)
        {
            _loungeCards[i] = Find<MenuButtonView>("Screens/ScreenLounge/Lounge" + i);
        }

        _loungeDetails = Find<RectTransform>("Screens/ScreenLounge/LoungeDetails");

        _underline = Find<Image>("Screens/ScreenMain/AccentLine");
        _continueButton = Find<MenuButtonView>("Screens/ScreenMain/Main1");
        _continueHint = Find<TextMeshProUGUI>("Screens/ScreenMain/ContinueHint");

        _nameField = Find<TMP_InputField>("Screens/ScreenCharacter/Panel/Name");
        _presetDescription = Find<TextMeshProUGUI>("Screens/ScreenCharacter/Panel/PresetDescription");
        _summary = Find<TextMeshProUGUI>("Screens/ScreenCharacter/Panel/Summary/Text");

        _presetCards = new MenuButtonView[MenuCatalog.Characters.Length];
        _presetNames = new TextMeshProUGUI[_presetCards.Length];
        _presetSwatches = new Image[_presetCards.Length];
        _presetAprons = new Image[_presetCards.Length];
        for (int i = 0; i < _presetCards.Length; i++)
        {
            string card = "Screens/ScreenCharacter/Panel/Preset" + i;
            _presetCards[i] = Find<MenuButtonView>(card);
            _presetNames[i] = Find<TextMeshProUGUI>(card + "/Name");
            _presetSwatches[i] = Find<Image>(card + "/Swatch");
            _presetAprons[i] = Find<Image>(card + "/Apron");
            CharacterPreset preset = MenuCatalog.Characters[i];
            if (_presetNames[i] != null)
            {
                _presetNames[i].text = preset.Name;
            }

            if (_presetSwatches[i] != null)
            {
                _presetSwatches[i].color = preset.Primary;
            }

            if (_presetAprons[i] != null)
            {
                _presetAprons[i].color = preset.Secondary;
            }
        }

        for (int i = 0; i < _settingsPanels.Length; i++)
        {
            _settingsPanels[i] = Find<RectTransform>("Screens/ScreenSettings/Panel/Content" + i);
            _settingsTabs[i] = Find<MenuButtonView>("Screens/ScreenSettings/Panel/Tab" + i);
        }

        _exitModal = Find<RectTransform>("ExitModal");
        _loading = Find<RectTransform>("Loading");
        _loadingTitle = Find<TextMeshProUGUI>("Loading/Title");
        _loadingSubtitle = Find<TextMeshProUGUI>("Loading/Subtitle");
        _loadingFill = Find<Image>("Loading/Bar/Fill");
        _loadingPercent = Find<TextMeshProUGUI>("Loading/Percent");
        _loadingBack = Find<MenuButtonView>("Loading/Back");
    }

    private T Find<T>(string path) where T : Component
    {
        if (_canvas == null)
        {
            return null;
        }

        Transform found = _canvas.transform.Find(path);
        return found != null ? found.GetComponent<T>() : null;
    }

    private void RefreshSaveState()
    {
        if (_continueButton == null)
        {
            return;
        }

        bool hasSave = MenuSession.HasSave;
        _continueButton.SetInteractable(hasSave);
        if (_continueHint == null)
        {
            return;
        }

        if (!hasSave)
        {
            _continueHint.text = "сохранений пока нет";
            return;
        }

        LoungeInfo lounge = MenuCatalog.Lounges[Mathf.Max(0, Array.FindIndex(MenuCatalog.Lounges, l => l.Id == MenuSession.LastSave.loungeId))];
        _continueHint.text = lounge.Name + " · " + MenuCatalog.ModeTitle(MenuSession.ParseMode(MenuSession.LastSave.mode));
    }

    // ------------------------------------------------------------- экран режима

    private void SelectMode(GameMode mode)
    {
        _mode = mode;
        for (int i = 0; i < _modeCards.Length; i++)
        {
            _modeCards[i].SetSelected(MenuCatalog.Modes[i].Mode == mode);
        }

        RefreshModeDetails();
    }

    private void RefreshModeDetails()
    {
        for (int i = _modeDetails.childCount - 1; i >= 0; i--)
        {
            Destroy(_modeDetails.GetChild(i).gameObject);
        }

        ModeInfo info = MenuCatalog.Mode(_mode);

        CreateLabel("Title", _modeDetails, info.Title, 44f, TextColor,
            new Vector2(40f, -34f), new Vector2(900f, 56f)).fontStyle = FontStyles.Bold;
        CreateLabel("Subtitle", _modeDetails, info.Subtitle, 20f, MutedColor,
            new Vector2(40f, -100f), new Vector2(900f, 68f));

        CreateRule(_modeDetails, new Vector2(40f, -176f), new Vector2(910f, 2f));

        string bullets = string.Empty;
        for (int i = 0; i < info.Bullets.Length; i++)
        {
            bullets += "<color=#F2A854>•</color>  " + info.Bullets[i] + (i < info.Bullets.Length - 1 ? "\n\n" : string.Empty);
        }

        TextMeshProUGUI body = CreateLabel("Body", _modeDetails, bullets, 21f, TextColor,
            new Vector2(40f, -200f), new Vector2(910f, 440f));
        body.lineSpacing = 6f;
    }

    // ----------------------------------------------------------- экран заведения

    private void SelectLounge(int index)
    {
        _lounge = Mathf.Clamp(index, 0, MenuCatalog.Lounges.Length - 1);
        MenuSession.SetLounge(_lounge);
        ApplyLounge(_lounge);
        RefreshLoungeDetails();
        RefreshCharacterSummary();
    }

    private void ApplyLounge(int index)
    {
        LoungeInfo lounge = MenuCatalog.Lounges[Mathf.Clamp(index, 0, MenuCatalog.Lounges.Length - 1)];
        ApplyLoungeToScene(lounge.Palette);

        if (_underline != null)
        {
            _underline.color = lounge.Palette.uiAccent;
        }

        if (_loungeCards != null)
        {
            for (int i = 0; i < _loungeCards.Length; i++)
            {
                _loungeCards[i].SetSelected(i == _lounge);
            }
        }
    }

    /// <summary>Красит существующую сцену (MainCamera и BarLounge_Start) под заведение.</summary>
    private static void ApplyLoungeToScene(MenuPalette palette)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.backgroundColor = Color.Lerp(palette.wall, Color.black, 0.45f);
        }

        GameObject room = GameObject.Find("BarLounge_Start");
        if (room == null)
        {
            return;
        }

        foreach (Light light in room.GetComponentsInChildren<Light>(true))
        {
            if (light.type == LightType.Directional)
            {
                light.color = palette.lamp;
            }
        }
    }

    private void RefreshLoungeDetails()
    {
        for (int i = _loungeDetails.childCount - 1; i >= 0; i--)
        {
            Destroy(_loungeDetails.GetChild(i).gameObject);
        }

        LoungeInfo lounge = MenuCatalog.Lounges[_lounge];

        CreateLabel("Name", _loungeDetails, lounge.Name, 34f, TextColor,
            new Vector2(34f, -28f), new Vector2(500f, 44f)).fontStyle = FontStyles.Bold;
        CreateLabel("Tagline", _loungeDetails, lounge.Tagline, 19f, lounge.Palette.uiAccent,
            new Vector2(34f, -74f), new Vector2(600f, 28f));

        string badges = string.Join("   ·   ", lounge.Badges);
        CreateLabel("Badges", _loungeDetails, badges, 18f, MutedColor,
            new Vector2(34f, -108f), new Vector2(1130f, 28f));

        CreateLabel("Description", _loungeDetails, lounge.Description, 20f, TextColor,
            new Vector2(34f, -146f), new Vector2(1130f, 160f));

        CreateLabel("Difficulty", _loungeDetails, DifficultyLabel(lounge.Difficulty), 17f, DimColor,
            new Vector2(960f, -74f), new Vector2(200f, 26f), TextAlignmentOptions.Right);
    }

    private static string DifficultyLabel(int difficulty)
    {
        switch (difficulty)
        {
            case 1: return "сложность: низкая";
            case 2: return "сложность: средняя";
            default: return "сложность: высокая";
        }
    }

    // ------------------------------------------------------------- экран мастера

    private void SelectAppearance(int index)
    {
        _appearance = Mathf.Clamp(index, 0, MenuCatalog.Characters.Length - 1);
        MenuSession.SetAppearance(_appearance);
        for (int i = 0; i < _presetCards.Length; i++)
        {
            _presetCards[i].SetSelected(i == _appearance);
        }

        CharacterPreset preset = MenuCatalog.Characters[_appearance];
        if (_presetDescription != null)
        {
            _presetDescription.text = preset.Description;
        }

        MenuGuests.SetBartender(preset.Prefab);
        if (_current == MenuScreen.Character)
        {
            MenuCharacterPreview.Show(preset.Prefab);
        }

        RefreshCharacterSummary();
    }

    private void RefreshCharacterSummary()
    {
        if (_summary == null)
        {
            return;
        }

        LoungeInfo lounge = MenuCatalog.Lounges[_lounge];
        _summary.text = "<color=#9A968F>Режим</color>   " + MenuCatalog.ModeTitle(_mode) +
                        "\n<color=#9A968F>Заведение</color>   " + lounge.Name +
                        "\n<color=#9A968F>Персонаж</color>   " + MenuCatalog.Characters[_appearance].Name;
    }

    // ---------------------------------------------------------------- настройки

    private void ShowSettingsTab(int index)
    {
        for (int i = 0; i < _settingsPanels.Length; i++)
        {
            bool active = i == index;
            _settingsPanels[i].gameObject.SetActive(active);
            if (_settingsTabs[i] != null)
            {
                _settingsTabs[i].SetSelected(active);
            }
        }
    }

    /// <summary>Привязывает существующие элементы экрана настроек префаба к MenuSettings.</summary>
    private void BindSettings()
    {
        _settingsSync.Clear();
        MenuSettingsData data = MenuSettings.Data;

        // Экран.
        RectTransform screen = _settingsPanels[0];
        List<Vector2Int> sizes = MenuSettings.ResolutionOptions();
        string[] resolutionLabels = new string[sizes.Count];
        for (int i = 0; i < sizes.Count; i++)
        {
            resolutionLabels[i] = MenuSettings.ResolutionLabel(sizes[i]);
        }

        BindCycler(screen, "Разрешение", resolutionLabels, () => data.resolutionIndex, index =>
        {
            data.resolutionIndex = index;
            MenuSettings.ApplyDisplay();
            MenuSettings.Save();
        });
        BindToggle(screen, "Полный экран", () => data.fullscreen, value =>
        {
            data.fullscreen = value;
            MenuSettings.ApplyDisplay();
            MenuSettings.Save();
        });
        BindToggle(screen, "Вертикальная синхронизация", () => data.vSync, value =>
        {
            data.vSync = value;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });
        BindCycler(screen, "Лимит FPS", MenuSettings.FpsLabels, () => data.fpsIndex, index =>
        {
            data.fpsIndex = index;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });

        // Графика.
        RectTransform graphics = _settingsPanels[1];
        string[] qualityNames = QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "По умолчанию" };
        BindCycler(graphics, "Качество", qualityNames, () => data.quality, index =>
        {
            data.quality = index;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });
        BindToggle(graphics, "Тени", () => data.shadows, value =>
        {
            data.shadows = value;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });
        BindCycler(graphics, "Сглаживание", MenuSettings.MsaaLabels, () => data.msaaIndex, index =>
        {
            data.msaaIndex = index;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });
        BindSlider(graphics, "Масштаб рендера", 0.5f, 2f, 100f, () => data.renderScale, value =>
        {
            data.renderScale = value;
            MenuSettings.ApplyGraphics();
            MenuSettings.Save();
        });

        // Звук.
        RectTransform audio = _settingsPanels[2];
        BindSlider(audio, "Общая громкость", 0f, 1f, 100f, () => data.masterVolume, value =>
        {
            data.masterVolume = value;
            MenuSettings.ApplyAudio();
            MenuSettings.Save();
        });
        BindSlider(audio, "Музыка", 0f, 1f, 100f, () => data.musicVolume, value =>
        {
            data.musicVolume = value;
            MenuSettings.Save();
        });
        BindSlider(audio, "Эффекты", 0f, 1f, 100f, () => data.effectsVolume, value =>
        {
            data.effectsVolume = value;
            MenuSettings.Save();
        });

        RefreshSettingsValues();
        ShowSettingsTab(0);
    }

    private void BindCycler(RectTransform panel, string title, string[] options, Func<int> get, Action<int> set)
    {
        if (panel == null)
        {
            return;
        }

        Transform row = panel.Find("Cycler" + title);
        if (row == null)
        {
            return;
        }

        TextMeshProUGUI value = FindChild<TextMeshProUGUI>(row, "Value");
        Action refresh = () =>
        {
            if (value != null && options.Length > 0)
            {
                value.text = options[Mathf.Clamp(get(), 0, options.Length - 1)];
            }
        };

        BindStep(row, "Prev", -1, options.Length, get, set, refresh);
        BindStep(row, "Next", 1, options.Length, get, set, refresh);
        refresh();
        _settingsSync.Add(refresh);
    }

    private static void BindStep(Transform row, string childName, int step, int count, Func<int> get, Action<int> set, Action refresh)
    {
        Button button = FindChild<Button>(row, childName);
        if (button == null)
        {
            return;
        }

        button.onClick.AddListener(() =>
        {
            if (count <= 0)
            {
                return;
            }

            set(((get() + step) % count + count) % count);
            refresh();
        });
    }

    private void BindToggle(RectTransform panel, string title, Func<bool> get, Action<bool> set)
    {
        if (panel == null)
        {
            return;
        }

        Toggle toggle = FindChild<Toggle>(panel, "Toggle" + title);
        if (toggle == null)
        {
            return;
        }

        toggle.SetIsOnWithoutNotify(get());
        toggle.onValueChanged.AddListener(value => set(value));
        _settingsSync.Add(() => toggle.SetIsOnWithoutNotify(get()));
    }

    private void BindSlider(RectTransform panel, string title, float min, float max, float scale, Func<float> get, Action<float> set)
    {
        if (panel == null)
        {
            return;
        }

        Slider slider = FindChild<Slider>(panel, "Slider" + title);
        if (slider == null)
        {
            return;
        }

        TextMeshProUGUI value = FindChild<TextMeshProUGUI>(panel, "Value" + title);
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;

        Action refresh = () =>
        {
            float current = get();
            slider.SetValueWithoutNotify(current);
            if (value != null)
            {
                value.text = Mathf.RoundToInt(current * scale) + "%";
            }
        };

        slider.onValueChanged.AddListener(current =>
        {
            set(current);
            if (value != null)
            {
                value.text = Mathf.RoundToInt(current * scale) + "%";
            }
        });
        refresh();
        _settingsSync.Add(refresh);
    }

    private static T FindChild<T>(Transform parent, string childName) where T : Component
    {
        Transform child = parent.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void RefreshSettingsValues()
    {
        foreach (Action refresh in _settingsSync)
        {
            refresh();
        }
    }

    // ------------------------------------------------------------------- выход

    private void OpenExit()
    {
        if (_exitModal != null)
        {
            _exitModal.gameObject.SetActive(true);
        }
    }

    private void CloseExit()
    {
        if (_exitModal != null)
        {
            _exitModal.gameObject.SetActive(false);
        }
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- загрузка

    private void StartShift()
    {
        MenuSession.SetMode(_mode);
        MenuSession.SetLounge(_lounge);
        MenuSession.SetAppearance(_appearance);
        MenuSession.SetCharacterName(_nameField != null ? _nameField.text : MenuSession.CharacterName);
        MenuSession.StartNewShift();

        string scene = MenuSession.PlayableSceneFor(MenuSession.Lounge);
        OpenLoading(scene);
    }

    private void ContinueLastShift()
    {
        MenuSession.ContinueLast();
        if (!MenuSession.HasSave)
        {
            return;
        }

        _mode = MenuSession.Mode;
        _lounge = Mathf.Max(0, Array.FindIndex(MenuCatalog.Lounges, l => l.Id == MenuSession.Lounge.Id));
        _appearance = MenuSession.Appearance;
        string scene = MenuSession.PlayableSceneFor(MenuSession.Lounge);
        OpenLoading(scene);
    }

    private void CancelLoading()
    {
        if (_loadingRoutine != null)
        {
            StopCoroutine(_loadingRoutine);
            _loadingRoutine = null;
        }

        if (_loading != null)
        {
            _loading.gameObject.SetActive(false);
        }

        ShowScreen(MenuScreen.Character);
    }

    private void OpenLoading(string sceneName)
    {
        if (_loading == null)
        {
            return;
        }

        _loading.gameObject.SetActive(true);
        _loadingFill.fillAmount = 0f;
        _loadingPercent.text = "0%";
        _loadingBack.gameObject.SetActive(false);

        if (string.IsNullOrEmpty(sceneName))
        {
            _loadingTitle.text = "Сцена смены не найдена";
            _loadingSubtitle.text = "Добавьте Kalumbas в Build Settings — и смена загрузится отсюда.";
            _loadingBack.gameObject.SetActive(true);
            return;
        }

        _loadingTitle.text = "Смена начинается";
        _loadingSubtitle.text = MenuCatalog.ModeTitle(_mode) + " · " + MenuCatalog.Lounges[_lounge].Name +
                                " · мастер " + MenuSession.CharacterName;
        _loadingRoutine = StartCoroutine(LoadSceneRoutine(sceneName));
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        while (operation != null && !operation.isDone)
        {
            float progress = Mathf.Clamp01(operation.progress / 0.9f);
            _loadingFill.fillAmount = progress;
            _loadingPercent.text = Mathf.RoundToInt(progress * 100f) + "%";
            yield return null;
        }

        _loadingRoutine = null;
    }

    // --------------------------------------------------------------- навигация

    public void ShowScreen(MenuScreen screen, bool instant = false)
    {
        if (!_ready && !instant)
        {
            return;
        }

        if (_fade != null)
        {
            StopCoroutine(_fade);
            _fade = null;
        }

        _current = screen;
        foreach (KeyValuePair<MenuScreen, RectTransform> pair in _roots)
        {
            bool active = pair.Key == screen;
            pair.Value.gameObject.SetActive(active);
            CanvasGroup group = _groups[pair.Key];
            group.alpha = active ? 1f : 0f;
            group.interactable = active;
            group.blocksRaycasts = active;
        }

        if (screen == MenuScreen.Mode)
        {
            SelectMode(_mode);
        }
        else if (screen == MenuScreen.Lounge)
        {
            RefreshLoungeDetails();
            ApplyLounge(_lounge);
        }
        else if (screen == MenuScreen.Character)
        {
            SelectAppearance(_appearance);
            RefreshCharacterSummary();
        }
        else if (screen == MenuScreen.Settings)
        {
            ShowSettingsTab(0);
        }

        if (screen == MenuScreen.Character)
        {
            MenuCharacterPreview.Show(MenuCatalog.Characters[_appearance].Prefab);
        }
        else
        {
            MenuCharacterPreview.Hide();
        }

        if (!instant && _groups.TryGetValue(screen, out CanvasGroup target))
        {
            _fade = StartCoroutine(FadeIn(target, _roots[screen]));
        }
    }

    private IEnumerator FadeIn(CanvasGroup group, RectTransform root)
    {
        group.interactable = false;
        group.blocksRaycasts = false;
        float time = 0f;
        const float duration = 0.22f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / duration);
            float eased = 1f - (1f - t) * (1f - t);
            group.alpha = eased;
            root.anchoredPosition = new Vector2(0f, (1f - eased) * -18f);
            yield return null;
        }

        group.alpha = 1f;
        root.anchoredPosition = Vector2.zero;
        group.interactable = true;
        group.blocksRaycasts = true;
        _fade = null;
    }

    private void Update()
    {
        if (!_ready || !Input.GetKeyDown(KeyCode.Escape))
        {
            return;
        }

        if (_exitModal != null && _exitModal.gameObject.activeSelf)
        {
            CloseExit();
            return;
        }

        if (_loading != null && _loading.gameObject.activeSelf)
        {
            return;
        }

        switch (_current)
        {
            case MenuScreen.Settings:
            case MenuScreen.Mode:
            case MenuScreen.Character:
            case MenuScreen.Lounge:
                ShowScreen(_current == MenuScreen.Settings ? MenuScreen.Main :
                           _current == MenuScreen.Character ? MenuScreen.Lounge :
                           _current == MenuScreen.Lounge ? MenuScreen.Mode : MenuScreen.Main);
                break;
            case MenuScreen.Main:
                OpenExit();
                break;
        }
    }

    // --------------------------------------------------------- тексты деталей

    private static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size, Color color,
                                               Vector2 position, Vector2 box, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = box;

        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            label.font = TMP_Settings.defaultFontAsset;
        }

        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        label.margin = Vector4.zero;
        return label;
    }

    private static void CreateRule(Transform parent, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject("Rule", typeof(RectTransform), typeof(Image));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.12f);
        image.raycastTarget = false;
    }
}
