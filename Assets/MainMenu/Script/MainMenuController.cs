using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Главное меню: экраны-состояния (главный, режим, заведение, персонаж, настройки),
/// модальное подтверждение выхода и загрузка смены. Всё собирается кодом поверх
/// процедурного фона, поэтому сцену не нужно править руками.
/// </summary>
public sealed class MainMenuController : MonoBehaviour
{
    /// <summary>Префаб интерфейса в Resources. Если его нет, меню собирается кодом, как раньше.</summary>
    public const string CanvasPrefabResource = "MainMenuCanvas";

    private const float ScreenMargin = 148f;

    private MenuBackdrop _backdrop;
    private MenuCharacterPreview _preview;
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

    // ------------------------------------------------------------------ сборка

    public void Initialize(MenuBackdrop backdrop, MenuCharacterPreview preview)
    {
        _backdrop = backdrop;
        _preview = preview;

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

    /// <summary>
    /// Создаёт всю иерархию меню. Этот же метод вызывает бейкер префаба в редакторе,
    /// поэтому вёрстка из кода и префаб всегда совпадают.
    /// </summary>
    public Canvas BuildCanvas(Transform parent)
    {
        _canvas = MenuUI.CreateCanvas(parent);
        BuildShell();
        BuildMain();
        BuildMode();
        BuildLounge();
        BuildCharacter();
        BuildSettings();
        BuildExit();
        BuildLoading();
        return _canvas;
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

    /// <summary>Находит виджеты внутри загруженного префаба по именам, которые задаёт сборка.</summary>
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
        for (int i = 0; i < _presetCards.Length; i++)
        {
            _presetCards[i] = Find<MenuButtonView>("Screens/ScreenCharacter/Panel/Preset" + i);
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

    private void BuildShell()
    {
        RectTransform root = (RectTransform)_canvas.transform;

        Image shade = MenuUI.CreateImage("LeftShade", root, MenuSprites.HorizontalFade, new Color(0.015f, 0.017f, 0.02f, 0.95f));
        RectTransform shadeRect = shade.rectTransform;
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = Vector2.zero;
        shadeRect.offsetMax = Vector2.zero;

        Image vignette = MenuUI.CreateImage("Vignette", root, MenuSprites.VerticalFade, new Color(0f, 0f, 0f, 0.55f));
        RectTransform vignetteRect = vignette.rectTransform;
        vignetteRect.anchorMin = Vector2.zero;
        vignetteRect.anchorMax = Vector2.one;
        vignetteRect.offsetMin = Vector2.zero;
        vignetteRect.offsetMax = Vector2.zero;

        MenuUI.CreateLabel("Version", root, "прототип меню · v0.1", 18f, MenuUI.Dim,
            new Vector2(ScreenMargin, -1040f), new Vector2(600f, 30f));

        TextMeshProUGUI hint = MenuUI.CreateLabel("BackHint", root, "Esc — назад", 18f, MenuUI.Dim, TextAlignmentOptions.Right);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(1f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-ScreenMargin, 36f);
        hintRect.sizeDelta = new Vector2(300f, 30f);

        _screens = MenuUI.CreateRect("Screens", root);
        MenuUI.Stretch(_screens);
    }

    private RectTransform CreateScreen(MenuScreen screen, string name)
    {
        RectTransform root = MenuUI.CreateRect(name, _screens);
        MenuUI.Stretch(root);
        CanvasGroup group = MenuUI.CreateGroup(root);
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        _roots[screen] = root;
        _groups[screen] = group;
        return root;
    }

    // ------------------------------------------------------------ главный экран

    private void BuildMain()
    {
        RectTransform root = CreateScreen(MenuScreen.Main, "ScreenMain");

        TextMeshProUGUI title = MenuUI.CreateLabel("Title", root, "КАЛЬЯННАЯ\nСМЕНА", 82f, MenuUI.Text,
            new Vector2(ScreenMargin, -190f), new Vector2(1000f, 260f));
        title.characterSpacing = 6f;
        title.lineSpacing = -18f;
        title.fontStyle = FontStyles.Bold;

        MenuUI.CreateLabel("Subtitle", root,
            "Симулятор кальянного мастера: принять гостя, собрать кальян, помыть, подать и успеть к следующему заказу.",
            24f, MenuUI.Muted, new Vector2(ScreenMargin + 4f, -444f), new Vector2(720f, 90f));

        _underline = MenuUI.CreateImage("AccentLine", root, new Vector2(ScreenMargin + 4f, -540f), new Vector2(132f, 4f),
            MenuSprites.Round(4), MenuUI.Accent);

        string[] items = { "Новая игра", "Продолжить игру", "Настройки", "Выход" };

        for (int i = 0; i < items.Length; i++)
        {
            MenuButtonView button = MenuUI.CreateButton("Main" + i, root, items[i], null, 27f);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(ScreenMargin, -580f - i * 90f);
            rect.sizeDelta = new Vector2(470f, 74f);

            if (i == 1)
            {
                _continueButton = button;
                _continueHint = MenuUI.CreateLabel("ContinueHint", root, string.Empty, 18f, MenuUI.Dim,
                    new Vector2(ScreenMargin + 500f, -686f), new Vector2(520f, 44f));
                _continueHint.alignment = TextAlignmentOptions.MidlineLeft;
            }

            switch (i)
            {
                case 0:
                    Attach(button.gameObject, MenuActionId.Screen, 0, MenuScreen.Mode);
                    break;
                case 1:
                    Attach(button.gameObject, MenuActionId.Continue);
                    break;
                case 2:
                    Attach(button.gameObject, MenuActionId.Screen, 0, MenuScreen.Settings);
                    break;
                case 3:
                    Attach(button.gameObject, MenuActionId.ExitOpen);
                    break;
            }
        }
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

    private void BuildMode()
    {
        RectTransform root = CreateScreen(MenuScreen.Mode, "ScreenMode");
        AddBack(root, MenuScreen.Main);

        MenuUI.CreateLabel("Title", root, "Режим смены", 52f, MenuUI.Text,
            new Vector2(ScreenMargin, -128f), new Vector2(800f, 66f));
        MenuUI.CreateLabel("Subtitle", root, "Два способа пройти смену — выберите под настроение.", 21f, MenuUI.Muted,
            new Vector2(ScreenMargin, -196f), new Vector2(640f, 34f));

        _modeCards = new MenuButtonView[MenuCatalog.Modes.Length];
        for (int i = 0; i < MenuCatalog.Modes.Length; i++)
        {
            ModeInfo info = MenuCatalog.Modes[i];
            MenuButtonView card = MenuUI.CreateButton("Mode" + i, root, string.Empty, null, 26f, false);
            Attach(card.gameObject, MenuActionId.SelectMode, i);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(ScreenMargin, -252f - i * 178f);
            rect.sizeDelta = new Vector2(580f, 160f);
            card.Label.gameObject.SetActive(false);
            card.Configure(card.Background, card.Border, null, MenuUI.Idle, MenuUI.Accent, 1.02f);

            MenuUI.CreateLabel("Title", rect, info.Title, 32f, MenuUI.Text,
                new Vector2(28f, -22f), new Vector2(520f, 42f));
            MenuUI.CreateLabel("Text", rect, info.Subtitle, 18f, MenuUI.Muted,
                new Vector2(28f, -72f), new Vector2(520f, 62f));
            MenuUI.CreateLabel("Tag", rect, info.Tag, 16f, MenuUI.Accent,
                new Vector2(28f, -124f), new Vector2(520f, 26f));

            _modeCards[i] = card;
        }

        _modeDetails = MenuUI.CreatePanel("ModeDetails", root, MenuUI.Panel, 26).rectTransform;
        _modeDetails.anchorMin = new Vector2(0f, 1f);
        _modeDetails.anchorMax = new Vector2(0f, 1f);
        _modeDetails.pivot = new Vector2(0f, 1f);
        _modeDetails.anchoredPosition = new Vector2(780f, -252f);
        _modeDetails.sizeDelta = new Vector2(990f, 660f);

        MenuButtonView next = MenuUI.CreateButton("Next", root, "Далее", null, 26f, false);
        Attach(next.gameObject, MenuActionId.Screen, 0, MenuScreen.Lounge);
        PlaceBottomRight(next.GetComponent<RectTransform>(), new Vector2(-ScreenMargin, 96f), new Vector2(280f, 62f));
    }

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

        MenuUI.CreateLabel("Title", _modeDetails, info.Title, 44f, MenuUI.Text,
            new Vector2(40f, -34f), new Vector2(900f, 56f)).fontStyle = FontStyles.Bold;
        MenuUI.CreateLabel("Subtitle", _modeDetails, info.Subtitle, 20f, MenuUI.Muted,
            new Vector2(40f, -100f), new Vector2(900f, 68f));

        MenuUI.CreateImage("Rule", _modeDetails, new Vector2(40f, -176f), new Vector2(910f, 2f),
            MenuSprites.Round(2), new Color(1f, 1f, 1f, 0.12f));

        string bullets = string.Empty;
        for (int i = 0; i < info.Bullets.Length; i++)
        {
            bullets += "<color=#F2A854>•</color>  " + info.Bullets[i] + (i < info.Bullets.Length - 1 ? "\n\n" : string.Empty);
        }

        TextMeshProUGUI body = MenuUI.CreateLabel("Body", _modeDetails, bullets, 21f, MenuUI.Text,
            new Vector2(40f, -200f), new Vector2(910f, 440f));
        body.lineSpacing = 6f;
    }

    // ----------------------------------------------------------- экран заведения

    private void BuildLounge()
    {
        RectTransform root = CreateScreen(MenuScreen.Lounge, "ScreenLounge");
        AddBack(root, MenuScreen.Mode);

        MenuUI.CreateLabel("Title", root, "Заведение", 52f, MenuUI.Text,
            new Vector2(ScreenMargin, -128f), new Vector2(800f, 66f));
        MenuUI.CreateLabel("Subtitle", root, "Три зала из игры: светлый лофт, табачная лавка и тёмный бар.", 21f, MenuUI.Muted,
            new Vector2(ScreenMargin, -196f), new Vector2(760f, 34f));

        _loungeCards = new MenuButtonView[MenuCatalog.Lounges.Length];
        for (int i = 0; i < MenuCatalog.Lounges.Length; i++)
        {
            LoungeInfo lounge = MenuCatalog.Lounges[i];
            MenuButtonView card = BuildLoungeCard(root, lounge, i);
            Attach(card.gameObject, MenuActionId.SelectLounge, i);
            _loungeCards[i] = card;
        }

        _loungeDetails = MenuUI.CreatePanel("LoungeDetails", root, MenuUI.Panel, 26).rectTransform;
        _loungeDetails.anchorMin = new Vector2(0f, 1f);
        _loungeDetails.anchorMax = new Vector2(0f, 1f);
        _loungeDetails.pivot = new Vector2(0f, 1f);
        _loungeDetails.anchoredPosition = new Vector2(ScreenMargin, -610f);
        _loungeDetails.sizeDelta = new Vector2(1200f, 320f);

        MenuButtonView next = MenuUI.CreateButton("Next", root, "Далее", null, 26f, false);
        Attach(next.gameObject, MenuActionId.Screen, 0, MenuScreen.Character);
        PlaceBottomRight(next.GetComponent<RectTransform>(), new Vector2(-ScreenMargin, 96f), new Vector2(280f, 62f));
    }

    private MenuButtonView BuildLoungeCard(RectTransform root, LoungeInfo lounge, int index)
    {
        RectTransform cardRoot = MenuUI.CreateRect("Lounge" + index, root);
        cardRoot.anchorMin = new Vector2(0f, 1f);
        cardRoot.anchorMax = new Vector2(0f, 1f);
        cardRoot.pivot = new Vector2(0f, 1f);
        cardRoot.anchoredPosition = new Vector2(ScreenMargin + index * 520f, -252f);
        cardRoot.sizeDelta = new Vector2(440f, 352f);

        Image frame = MenuUI.CreateImage("Frame", cardRoot, MenuSprites.Round(30), new Color(1f, 1f, 1f, 0.12f));
        MenuUI.Stretch(frame.rectTransform, -2f, -2f, -2f, -2f);
        frame.rectTransform.offsetMin = new Vector2(-2f, -2f);
        frame.rectTransform.offsetMax = new Vector2(2f, 2f);

        Image background = MenuUI.CreateImage("Background", cardRoot, MenuSprites.Round(28), MenuUI.Idle, true);
        MenuUI.Stretch(background.rectTransform);

        Image maskImage = MenuUI.CreateImage("PhotoMask", cardRoot, MenuSprites.Round(18), Color.white);
        RectTransform maskRect = maskImage.rectTransform;
        maskRect.anchorMin = new Vector2(0f, 1f);
        maskRect.anchorMax = new Vector2(0f, 1f);
        maskRect.pivot = new Vector2(0f, 1f);
        maskRect.anchoredPosition = new Vector2(12f, -12f);
        maskRect.sizeDelta = new Vector2(416f, 270f);
        Mask mask = maskImage.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        Texture2D texture = Resources.Load<Texture2D>(lounge.ImageResource);
        RawImage photo = MenuUI.CreateRaw("Photo", maskRect, texture, texture != null ? Color.white : new Color(0.25f, 0.25f, 0.27f, 1f));
        MenuUI.Stretch(photo.rectTransform);
        MenuUI.FitTexture(photo, 416f / 270f);

        MenuUI.CreateLabel("Name", cardRoot, lounge.Name, 27f, MenuUI.Text,
            new Vector2(18f, -290f), new Vector2(404f, 34f));
        MenuUI.CreateLabel("Tagline", cardRoot, lounge.Tagline, 17f, MenuUI.Muted,
            new Vector2(18f, -320f), new Vector2(404f, 24f));

        Button button = cardRoot.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        MenuButtonView view = cardRoot.gameObject.AddComponent<MenuButtonView>();
        view.Button = button;
        view.Configure(background, frame, null, MenuUI.Idle, lounge.Palette.uiAccent, 1.015f);
        return view;
    }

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
        if (_backdrop != null)
        {
            _backdrop.Recolor(lounge.Palette);
        }
        else
        {
            ApplyLoungeToScene(lounge.Palette);
        }

        if (_preview != null)
        {
            _preview.SetAccent(lounge.Palette.uiAccent);
        }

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

        MenuUI.CreateLabel("Name", _loungeDetails, lounge.Name, 34f, MenuUI.Text,
            new Vector2(34f, -28f), new Vector2(500f, 44f)).fontStyle = FontStyles.Bold;
        MenuUI.CreateLabel("Tagline", _loungeDetails, lounge.Tagline, 19f, lounge.Palette.uiAccent,
            new Vector2(34f, -74f), new Vector2(600f, 28f));

        string badges = string.Join("   ·   ", lounge.Badges);
        MenuUI.CreateLabel("Badges", _loungeDetails, badges, 18f, MenuUI.Muted,
            new Vector2(34f, -108f), new Vector2(1130f, 28f));

        MenuUI.CreateLabel("Description", _loungeDetails, lounge.Description, 20f, MenuUI.Text,
            new Vector2(34f, -146f), new Vector2(1130f, 160f));

        MenuUI.CreateLabel("Difficulty", _loungeDetails, DifficultyLabel(lounge.Difficulty), 17f, MenuUI.Dim,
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

    private void BuildCharacter()
    {
        RectTransform root = CreateScreen(MenuScreen.Character, "ScreenCharacter");
        AddBack(root, MenuScreen.Lounge);

        Image panel = MenuUI.CreatePanel("Panel", root, MenuUI.Panel, 26);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(1f, 1f);
        panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-120f, -120f);
        panelRect.sizeDelta = new Vector2(800f, 840f);

        MenuUI.CreateLabel("Title", panelRect, "Мастер смены", 40f, MenuUI.Text,
            new Vector2(48f, -40f), new Vector2(700f, 52f)).fontStyle = FontStyles.Bold;
        MenuUI.CreateLabel("Subtitle", panelRect, "Имя и внешность. Остальное — работа в зале.", 19f, MenuUI.Muted,
            new Vector2(48f, -96f), new Vector2(700f, 28f));

        MenuUI.CreateLabel("NameLabel", panelRect, "Имя", 18f, MenuUI.Muted,
            new Vector2(48f, -142f), new Vector2(200f, 26f));
        _nameField = MenuUI.CreateInputField("Name", panelRect, MenuSession.CharacterName, null);
        RectTransform nameRect = _nameField.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(0f, 1f);
        nameRect.pivot = new Vector2(0f, 1f);
        nameRect.anchoredPosition = new Vector2(48f, -172f);
        nameRect.sizeDelta = new Vector2(704f, 64f);

        MenuUI.CreateLabel("AppearanceLabel", panelRect, "Внешность", 18f, MenuUI.Muted,
            new Vector2(48f, -264f), new Vector2(200f, 26f));

        _presetCards = new MenuButtonView[MenuCatalog.Characters.Length];
        for (int i = 0; i < MenuCatalog.Characters.Length; i++)
        {
            _presetCards[i] = BuildPresetCard(panelRect, i);
        }

        _presetDescription = MenuUI.CreateLabel("PresetDescription", panelRect, string.Empty, 19f, MenuUI.Muted,
            new Vector2(48f, -466f), new Vector2(704f, 64f));

        Image summaryPanel = MenuUI.CreatePanel("Summary", panelRect, MenuUI.SoftPanel, 18);
        RectTransform summaryRect = summaryPanel.rectTransform;
        summaryRect.anchorMin = new Vector2(0f, 1f);
        summaryRect.anchorMax = new Vector2(0f, 1f);
        summaryRect.pivot = new Vector2(0f, 1f);
        summaryRect.anchoredPosition = new Vector2(48f, -552f);
        summaryRect.sizeDelta = new Vector2(704f, 124f);

        _summary = MenuUI.CreateLabel("Text", summaryRect, string.Empty, 20f, MenuUI.Text,
            new Vector2(26f, -22f), new Vector2(650f, 84f));

        MenuButtonView start = MenuUI.CreateButton("Start", panelRect, "Начать смену", null, 26f, false);
        Attach(start.gameObject, MenuActionId.StartShift);
        RectTransform startRect = start.GetComponent<RectTransform>();
        startRect.anchorMin = new Vector2(0f, 1f);
        startRect.anchorMax = new Vector2(0f, 1f);
        startRect.pivot = new Vector2(0f, 1f);
        startRect.anchoredPosition = new Vector2(48f, -720f);
        startRect.sizeDelta = new Vector2(440f, 64f);

        MenuButtonView back = MenuUI.CreateButton("BackPanel", panelRect, "← Назад", null, 22f, false);
        Attach(back.gameObject, MenuActionId.Screen, 0, MenuScreen.Lounge);
        RectTransform backRect = back.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0f, 1f);
        backRect.anchorMax = new Vector2(0f, 1f);
        backRect.pivot = new Vector2(0f, 1f);
        backRect.anchoredPosition = new Vector2(504f, -720f);
        backRect.sizeDelta = new Vector2(216f, 64f);
    }

    private MenuButtonView BuildPresetCard(RectTransform parent, int index)
    {
        CharacterPreset preset = MenuCatalog.Characters[index];
        RectTransform cardRoot = MenuUI.CreateRect("Preset" + index, parent);
        cardRoot.anchorMin = new Vector2(0f, 1f);
        cardRoot.anchorMax = new Vector2(0f, 1f);
        cardRoot.pivot = new Vector2(0f, 1f);
        cardRoot.anchoredPosition = new Vector2(48f + index * 232f, -298f);
        cardRoot.sizeDelta = new Vector2(216f, 150f);

        Image frame = MenuUI.CreateImage("Frame", cardRoot, MenuSprites.Round(22), new Color(1f, 1f, 1f, 0.12f));
        frame.rectTransform.offsetMin = new Vector2(-2f, -2f);
        frame.rectTransform.offsetMax = new Vector2(2f, 2f);

        Image background = MenuUI.CreateImage("Background", cardRoot, MenuSprites.Round(20), MenuUI.Idle, true);
        MenuUI.Stretch(background.rectTransform);

        Image swatch = MenuUI.CreateImage("Swatch", cardRoot, MenuSprites.Round(32),
            preset.Uniform);
        RectTransform swatchRect = swatch.rectTransform;
        swatchRect.anchorMin = new Vector2(0.5f, 1f);
        swatchRect.anchorMax = new Vector2(0.5f, 1f);
        swatchRect.pivot = new Vector2(0.5f, 1f);
        swatchRect.anchoredPosition = new Vector2(0f, -14f);
        swatchRect.sizeDelta = new Vector2(64f, 64f);

        Image apron = MenuUI.CreateImage("Apron", cardRoot, MenuSprites.Round(4), preset.Apron);
        RectTransform apronRect = apron.rectTransform;
        apronRect.anchorMin = new Vector2(0.5f, 1f);
        apronRect.anchorMax = new Vector2(0.5f, 1f);
        apronRect.pivot = new Vector2(0.5f, 1f);
        apronRect.anchoredPosition = new Vector2(0f, -64f);
        apronRect.sizeDelta = new Vector2(34f, 34f);

        MenuUI.CreateLabel("Name", cardRoot, preset.Name, 21f, MenuUI.Text,
            new Vector2(0f, -110f), new Vector2(216f, 30f), TextAlignmentOptions.Center);

        Button button = cardRoot.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;

        MenuButtonView view = cardRoot.gameObject.AddComponent<MenuButtonView>();
        view.Button = button;
        view.Configure(background, frame, null, MenuUI.Idle, MenuUI.Accent, 1.03f);
        Attach(view.gameObject, MenuActionId.SelectPreset, index);
        return view;
    }

    private void SelectAppearance(int index)
    {
        _appearance = Mathf.Clamp(index, 0, MenuCatalog.Characters.Length - 1);
        MenuSession.SetAppearance(_appearance);
        for (int i = 0; i < _presetCards.Length; i++)
        {
            _presetCards[i].SetSelected(i == _appearance);
        }

        _presetDescription.text = MenuCatalog.Characters[_appearance].Description;
        if (_preview != null)
        {
            _preview.SetPreset(MenuCatalog.Characters[_appearance]);
        }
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
                        "\n<color=#9A968F>Внешность</color>   " + MenuCatalog.Characters[_appearance].Name;
    }

    // ---------------------------------------------------------------- настройки

    private void BuildSettings()
    {
        RectTransform root = CreateScreen(MenuScreen.Settings, "ScreenSettings");

        Image dim = MenuUI.CreateImage("Dim", root, null, new Color(0.01f, 0.012f, 0.015f, 0.72f), true);
        MenuUI.Stretch(dim.rectTransform);

        Image panel = MenuUI.CreatePanel("Panel", root, MenuUI.Panel, 26);
        RectTransform panelRect = panel.rectTransform;
        MenuUI.Center(panelRect, new Vector2(1420f, 820f));

        MenuUI.CreateLabel("Title", panelRect, "Настройки", 42f, MenuUI.Text,
            new Vector2(56f, -36f), new Vector2(600f, 54f)).fontStyle = FontStyles.Bold;
        MenuUI.CreateLabel("Hint", panelRect, "Изменения применяются сразу и сохраняются между запусками.", 18f, MenuUI.Muted,
            new Vector2(56f, -90f), new Vector2(900f, 26f));

        MenuButtonView close = MenuUI.CreateButton("Close", panelRect, "×", null, 34f, false);
        Attach(close.gameObject, MenuActionId.Screen, 0, MenuScreen.Main);
        PlaceTopRight(close.GetComponent<RectTransform>(), new Vector2(-40f, -36f), new Vector2(56f, 56f));

        string[] tabs = { "Экран", "Графика", "Звук" };
        for (int i = 0; i < tabs.Length; i++)
        {
            MenuButtonView tab = MenuUI.CreateButton("Tab" + i, panelRect, tabs[i], null, 24f);
            Attach(tab.gameObject, MenuActionId.SettingsTab, i);
            RectTransform rect = tab.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(52f, -150f - i * 72f);
            rect.sizeDelta = new Vector2(250f, 58f);
            _settingsTabs[i] = tab;
        }

        for (int i = 0; i < _settingsPanels.Length; i++)
        {
            RectTransform content = MenuUI.CreateRect("Content" + i, panelRect);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = new Vector2(360f, -150f);
            content.sizeDelta = new Vector2(980f, 520f);
            _settingsPanels[i] = content;
        }

        MenuButtonView reset = MenuUI.CreateButton("Reset", panelRect, "Сбросить", null, 22f, false);
        Attach(reset.gameObject, MenuActionId.ResetSettings);
        RectTransform resetRect = reset.GetComponent<RectTransform>();
        resetRect.anchorMin = new Vector2(0f, 1f);
        resetRect.anchorMax = new Vector2(0f, 1f);
        resetRect.pivot = new Vector2(0f, 1f);
        resetRect.anchoredPosition = new Vector2(360f, -700f);
        resetRect.sizeDelta = new Vector2(220f, 58f);

        MenuButtonView done = MenuUI.CreateButton("Done", panelRect, "Готово", null, 24f, false);
        Attach(done.gameObject, MenuActionId.Screen, 0, MenuScreen.Main);
        RectTransform doneRect = done.GetComponent<RectTransform>();
        doneRect.anchorMin = new Vector2(1f, 1f);
        doneRect.anchorMax = new Vector2(1f, 1f);
        doneRect.pivot = new Vector2(1f, 1f);
        doneRect.anchoredPosition = new Vector2(-56f, -700f);
        doneRect.sizeDelta = new Vector2(240f, 58f);
    }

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

    private void AddCyclerRow(RectTransform parent, float y, string title, string[] options, int index, Action<int> changed)
    {
        MenuUI.CreateLabel("Label" + title, parent, title, 23f, MenuUI.Text,
            new Vector2(0f, -y - 4f), new Vector2(360f, 40f)).alignment = TextAlignmentOptions.MidlineLeft;

        MenuCycler cycler = MenuUI.CreateCycler("Cycler" + title, parent, options, index, changed, 460f);
        RectTransform rect = cycler.Value.transform.parent.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(420f, -y);
        rect.sizeDelta = new Vector2(460f, 44f);
    }

    private void AddToggleRow(RectTransform parent, float y, string title, bool value, Action<bool> changed)
    {
        MenuUI.CreateLabel("Label" + title, parent, title, 23f, MenuUI.Text,
            new Vector2(0f, -y - 2f), new Vector2(400f, 40f)).alignment = TextAlignmentOptions.MidlineLeft;

        Toggle toggle = MenuUI.CreateToggle("Toggle" + title, parent, string.Empty, value, changed);
        RectTransform rect = toggle.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(420f, -y);
        rect.sizeDelta = new Vector2(120f, 44f);
    }

    private void AddSliderRow(RectTransform parent, float y, string title, float value, float min, float max,
                              Action<float> changed, float step)
    {
        MenuUI.CreateLabel("Label" + title, parent, title, 23f, MenuUI.Text,
            new Vector2(0f, -y - 2f), new Vector2(400f, 40f)).alignment = TextAlignmentOptions.MidlineLeft;

        TextMeshProUGUI valueLabel = MenuUI.CreateLabel("Value" + title, parent, Mathf.RoundToInt(value * step) + "%", 21f, MenuUI.Muted,
            new Vector2(880f, -y - 2f), new Vector2(80f, 40f), TextAlignmentOptions.Right);
        valueLabel.alignment = TextAlignmentOptions.MidlineRight;

        Slider slider = MenuUI.CreateSlider("Slider" + title, parent, min, max, value, v =>
        {
            changed?.Invoke(v);
            valueLabel.text = Mathf.RoundToInt(v * step) + "%";
        });
        RectTransform rect = slider.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(420f, -y - 52f);
        rect.sizeDelta = new Vector2(440f, 28f);
    }

    // ------------------------------------------------------------------- выход

    private void BuildExit()
    {
        RectTransform root = MenuUI.CreateRect("ExitModal", (RectTransform)_canvas.transform);
        MenuUI.Stretch(root);
        _exitModal = root;
        root.gameObject.SetActive(false);

        Image dim = MenuUI.CreateImage("Dim", root, null, new Color(0.01f, 0.012f, 0.015f, 0.78f), true);
        MenuUI.Stretch(dim.rectTransform);

        Image panel = MenuUI.CreatePanel("Panel", root, MenuUI.Panel, 24);
        RectTransform panelRect = panel.rectTransform;
        MenuUI.Center(panelRect, new Vector2(700f, 320f));

        MenuUI.CreateLabel("Title", panelRect, "Выйти из игры?", 34f, MenuUI.Text,
            new Vector2(48f, -42f), new Vector2(600f, 46f)).fontStyle = FontStyles.Bold;
        MenuUI.CreateLabel("Text", panelRect, "Несохранённая смена пропадёт, приложение закроется.", 20f, MenuUI.Muted,
            new Vector2(48f, -100f), new Vector2(600f, 60f));

        MenuButtonView yes = MenuUI.CreateButton("Yes", panelRect, "Да, выйти", null, 23f, false);
        Attach(yes.gameObject, MenuActionId.ExitConfirm);
        RectTransform yesRect = yes.GetComponent<RectTransform>();
        yesRect.anchorMin = new Vector2(0f, 0f);
        yesRect.anchorMax = new Vector2(0f, 0f);
        yesRect.pivot = new Vector2(0f, 0f);
        yesRect.anchoredPosition = new Vector2(48f, 48f);
        yesRect.sizeDelta = new Vector2(290f, 60f);

        MenuButtonView no = MenuUI.CreateButton("No", panelRect, "Отмена", null, 23f, false);
        Attach(no.gameObject, MenuActionId.ExitCancel);
        RectTransform noRect = no.GetComponent<RectTransform>();
        noRect.anchorMin = new Vector2(1f, 0f);
        noRect.anchorMax = new Vector2(1f, 0f);
        noRect.pivot = new Vector2(1f, 0f);
        noRect.anchoredPosition = new Vector2(-48f, 48f);
        noRect.sizeDelta = new Vector2(290f, 60f);
    }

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

    private void BuildLoading()
    {
        RectTransform root = MenuUI.CreateRect("Loading", (RectTransform)_canvas.transform);
        MenuUI.Stretch(root);
        _loading = root;
        root.gameObject.SetActive(false);

        Image dim = MenuUI.CreateImage("Dim", root, null, new Color(0.015f, 0.017f, 0.02f, 0.96f), true);
        MenuUI.Stretch(dim.rectTransform);

        _loadingTitle = MenuUI.CreateLabel("Title", root, "Смена начинается", 44f, MenuUI.Text, TextAlignmentOptions.Center);
        RectTransform titleRect = _loadingTitle.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 60f);
        titleRect.sizeDelta = new Vector2(900f, 62f);

        _loadingSubtitle = MenuUI.CreateLabel("Subtitle", root, string.Empty, 21f, MenuUI.Muted, TextAlignmentOptions.Center);
        RectTransform subtitleRect = _loadingSubtitle.rectTransform;
        subtitleRect.anchorMin = new Vector2(0.5f, 0.5f);
        subtitleRect.anchorMax = new Vector2(0.5f, 0.5f);
        subtitleRect.pivot = new Vector2(0.5f, 0.5f);
        subtitleRect.anchoredPosition = new Vector2(0f, 10f);
        subtitleRect.sizeDelta = new Vector2(900f, 34f);

        Image bar = MenuUI.CreateImage("Bar", root, MenuSprites.Round(8), new Color(1f, 1f, 1f, 0.12f));
        RectTransform barRect = bar.rectTransform;
        barRect.anchorMin = new Vector2(0.5f, 0.5f);
        barRect.anchorMax = new Vector2(0.5f, 0.5f);
        barRect.pivot = new Vector2(0.5f, 0.5f);
        barRect.anchoredPosition = new Vector2(0f, -46f);
        barRect.sizeDelta = new Vector2(520f, 8f);

        _loadingFill = MenuUI.CreateImage("Fill", barRect, MenuSprites.Round(8), MenuUI.Accent);
        RectTransform fillRect = _loadingFill.rectTransform;
        MenuUI.Stretch(fillRect);
        _loadingFill.type = Image.Type.Filled;
        _loadingFill.fillMethod = Image.FillMethod.Horizontal;
        _loadingFill.fillAmount = 0f;

        _loadingPercent = MenuUI.CreateLabel("Percent", root, "0%", 18f, MenuUI.Dim, TextAlignmentOptions.Center);
        RectTransform percentRect = _loadingPercent.rectTransform;
        percentRect.anchorMin = new Vector2(0.5f, 0.5f);
        percentRect.anchorMax = new Vector2(0.5f, 0.5f);
        percentRect.pivot = new Vector2(0.5f, 0.5f);
        percentRect.anchoredPosition = new Vector2(0f, -84f);
        percentRect.sizeDelta = new Vector2(300f, 30f);

        _loadingBack = MenuUI.CreateButton("Back", root, "Вернуться в меню", null, 22f, false);
        Attach(_loadingBack.gameObject, MenuActionId.LoadingBack);
        RectTransform backRect = _loadingBack.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0.5f, 0.5f);
        backRect.anchorMax = new Vector2(0.5f, 0.5f);
        backRect.pivot = new Vector2(0.5f, 0.5f);
        backRect.anchoredPosition = new Vector2(0f, -150f);
        backRect.sizeDelta = new Vector2(300f, 56f);
        _loadingBack.gameObject.SetActive(false);
    }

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

    private void AddBack(RectTransform root, MenuScreen target)
    {
        MenuButtonView back = MenuUI.CreateButton("Back", root, "← Назад", null, 22f, false);
        Attach(back.gameObject, MenuActionId.Screen, 0, target);
        RectTransform rect = back.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(56f, -44f);
        rect.sizeDelta = new Vector2(180f, 54f);
    }

    private static void PlaceBottomRight(RectTransform rect, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(offset.x, -offset.y);
        rect.sizeDelta = size;
    }

    private static void PlaceTopRight(RectTransform rect, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(offset.x, offset.y);
        rect.sizeDelta = size;
    }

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

        if (_preview != null)
        {
            _preview.SetVisible(screen == MenuScreen.Character);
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
}
