using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Фабрика элементов uGUI, чтобы экраны меню собирались кодом, а не правкой YAML сцены.
/// Все размеры — в единицах опорного разрешения 1920×1080.
/// </summary>
public static class MenuUI
{
    public static readonly Color Idle = new Color(0.055f, 0.060f, 0.068f, 0.74f);
    public static readonly Color Panel = new Color(0.043f, 0.047f, 0.052f, 0.93f);
    public static readonly Color SoftPanel = new Color(0.09f, 0.095f, 0.105f, 0.65f);
    public static readonly Color Text = new Color(0.950f, 0.940f, 0.915f);
    public static readonly Color Muted = new Color(0.690f, 0.680f, 0.655f);
    public static readonly Color Dim = new Color(0.45f, 0.44f, 0.42f);
    public static readonly Color Accent = new Color(0.95f, 0.66f, 0.33f);

    public static Canvas CreateCanvas(Transform parent)
    {
        GameObject go = new GameObject("MenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    public static RectTransform Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    public static RectTransform Center(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        return rect;
    }

    public static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    public static Image CreateImage(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color color, bool raycast = false)
    {
        Image image = CreateImage(name, parent, sprite, color, raycast);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return image;
    }

    public static Image CreatePanel(string name, Transform parent, Color color, int radius = 24)
    {
        Image image = CreateImage(name, parent, MenuSprites.Round(radius), color, false);
        image.pixelsPerUnitMultiplier = 1.2f;
        return image;
    }

    public static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size, Color color,
                                              TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        RectTransform rect = CreateRect(name, parent);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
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

    public static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size, Color color,
                                              Vector2 position, Vector2 size2, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        TextMeshProUGUI label = CreateLabel(name, parent, text, size, color, alignment);
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size2;
        return label;
    }

    public static MenuButtonView CreateButton(string name, Transform parent, string text, Action onClick,
                                              float fontSize = 26f, bool alignLeft = true)
    {
        RectTransform root = CreateRect(name, parent);

        Image frame = CreateImage("Frame", root, MenuSprites.Round(30), new Color(1f, 1f, 1f, 0.12f));
        frame.rectTransform.anchorMin = Vector2.zero;
        frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = new Vector2(-2f, -2f);
        frame.rectTransform.offsetMax = new Vector2(2f, 2f);

        Image background = CreateImage("Background", root, MenuSprites.Round(28), Idle, true);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.offsetMin = Vector2.zero;
        background.rectTransform.offsetMax = Vector2.zero;

        TextMeshProUGUI label = CreateLabel("Label", root, text, fontSize, Text);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(alignLeft ? 34f : 10f, 0f);
        labelRect.offsetMax = new Vector2(-18f, 0f);
        label.alignment = alignLeft ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }

        MenuButtonView view = root.gameObject.AddComponent<MenuButtonView>();
        view.Button = button;
        view.Configure(background, frame, label, Idle, Accent);
        return view;
    }

    public static MenuCycler CreateCycler(string name, Transform parent, string[] options, int index, Action<int> changed, float width = 300f)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(width, 44f);

        MenuButtonView previous = CreateButton("Prev", root, "<", null, 26f, false);
        RectTransform previousRect = previous.GetComponent<RectTransform>();
        previousRect.anchorMin = new Vector2(0f, 0f);
        previousRect.anchorMax = new Vector2(0f, 1f);
        previousRect.pivot = new Vector2(0f, 0.5f);
        previousRect.anchoredPosition = Vector2.zero;
        previousRect.sizeDelta = new Vector2(38f, 0f);

        MenuButtonView following = CreateButton("Next", root, ">", null, 26f, false);
        RectTransform followingRect = following.GetComponent<RectTransform>();
        followingRect.anchorMin = new Vector2(1f, 0f);
        followingRect.anchorMax = new Vector2(1f, 1f);
        followingRect.pivot = new Vector2(1f, 0.5f);
        followingRect.anchoredPosition = Vector2.zero;
        followingRect.sizeDelta = new Vector2(38f, 0f);

        TextMeshProUGUI value = CreateLabel("Value", root, string.Empty, 24f, Text, TextAlignmentOptions.Center);
        RectTransform valueRect = value.rectTransform;
        valueRect.anchorMin = Vector2.zero;
        valueRect.anchorMax = Vector2.one;
        valueRect.offsetMin = new Vector2(44f, 0f);
        valueRect.offsetMax = new Vector2(-44f, 0f);

        MenuCycler cycler = new MenuCycler();
        cycler.Configure(value, previous.Button, following.Button, options, index, changed);
        previous.Button.onClick.AddListener(() => cycler.SetIndex(cycler.Index - 1));
        following.Button.onClick.AddListener(() => cycler.SetIndex(cycler.Index + 1));
        return cycler;
    }

    public static Slider CreateSlider(string name, Transform parent, float min, float max, float value, Action<float> changed)
    {
        RectTransform root = CreateRect(name, parent);

        Image track = CreateImage("Track", root, MenuSprites.Round(8), new Color(1f, 1f, 1f, 0.14f), true);
        RectTransform trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(0f, 0.5f);
        trackRect.anchorMax = new Vector2(1f, 0.5f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.sizeDelta = new Vector2(0f, 10f);
        trackRect.anchoredPosition = Vector2.zero;

        RectTransform fillArea = CreateRect("FillArea", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.pivot = new Vector2(0.5f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 10f);
        fillArea.anchoredPosition = Vector2.zero;

        Image fill = CreateImage("Fill", fillArea, MenuSprites.Round(8), Accent);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        RectTransform handleArea = CreateRect("HandleArea", root);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);

        Image handle = CreateImage("Handle", handleArea, MenuSprites.Round(24), Color.white, true);
        RectTransform handleRect = handle.rectTransform;
        handleRect.sizeDelta = new Vector2(26f, 26f);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.transition = Selectable.Transition.None;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(v => changed?.Invoke(v));
        return slider;
    }

    public static Toggle CreateToggle(string name, Transform parent, string text, bool value, Action<bool> changed)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(420f, 44f);

        Image box = CreateImage("Box", root, MenuSprites.Round(10), new Color(1f, 1f, 1f, 0.12f), true);
        RectTransform boxRect = box.rectTransform;
        boxRect.anchorMin = new Vector2(0f, 0.5f);
        boxRect.anchorMax = new Vector2(0f, 0.5f);
        boxRect.pivot = new Vector2(0f, 0.5f);
        boxRect.anchoredPosition = Vector2.zero;
        boxRect.sizeDelta = new Vector2(36f, 36f);

        Image check = CreateImage("Check", boxRect, MenuSprites.Round(8), Accent);
        RectTransform checkRect = check.rectTransform;
        checkRect.anchorMin = Vector2.zero;
        checkRect.anchorMax = Vector2.one;
        checkRect.offsetMin = new Vector2(7f, 7f);
        checkRect.offsetMax = new Vector2(-7f, -7f);

        TextMeshProUGUI label = CreateLabel("Label", root, text, 24f, Text);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(56f, 0f);
        labelRect.offsetMax = Vector2.zero;
        label.alignment = TextAlignmentOptions.Left;
        label.raycastTarget = true;

        Image hit = CreateImage("Hit", root, null, new Color(0f, 0f, 0f, 0f), true);
        Stretch(hit.rectTransform);
        hit.transform.SetAsFirstSibling();

        Toggle toggle = root.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = box;
        toggle.graphic = check;
        toggle.transition = Selectable.Transition.None;
        toggle.SetIsOnWithoutNotify(value);
        toggle.onValueChanged.AddListener(v => changed?.Invoke(v));
        return toggle;
    }

    public static TMP_InputField CreateInputField(string name, Transform parent, string initial, Action<string> changed)
    {
        RectTransform root = CreateRect(name, parent);

        Image background = CreatePanel("Background", root, new Color(0.02f, 0.022f, 0.026f, 0.85f), 16);
        background.raycastTarget = true;
        Stretch(background.rectTransform);

        RectTransform viewport = CreateRect("TextArea", root);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(22f, 8f);
        viewport.offsetMax = new Vector2(-22f, -8f);
        viewport.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI textComponent = CreateLabel("Text", viewport, string.Empty, 26f, Text, TextAlignmentOptions.MidlineLeft);
        RectTransform textRect = textComponent.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        textComponent.richText = false;

        TextMeshProUGUI placeholder = CreateLabel("Placeholder", viewport, "Имя мастера", 26f, new Color(0.65f, 0.64f, 0.62f, 0.7f), TextAlignmentOptions.MidlineLeft);
        RectTransform placeholderRect = placeholder.rectTransform;
        placeholderRect.anchorMin = Vector2.zero;
        placeholderRect.anchorMax = Vector2.one;
        placeholderRect.offsetMin = Vector2.zero;
        placeholderRect.offsetMax = Vector2.zero;

        TMP_InputField field = root.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = background;
        field.textViewport = viewport;
        field.textComponent = textComponent;
        field.placeholder = placeholder;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = 18;
        field.pointSize = 26f;
        field.text = initial;
        field.onValueChanged.AddListener(v => changed?.Invoke(v));
        return field;
    }

    public static RawImage CreateRaw(string name, Transform parent, Texture texture, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Обрезает текстуру под нужное соотношение сторон, не растягивая её.</summary>
    public static void FitTexture(RawImage image, float targetAspect)
    {
        if (image == null || image.texture == null)
        {
            return;
        }

        float sourceAspect = image.texture.width / (float)image.texture.height;
        if (sourceAspect > targetAspect)
        {
            float width = targetAspect / sourceAspect;
            image.uvRect = new Rect((1f - width) * 0.5f, 0f, width, 1f);
        }
        else
        {
            float height = sourceAspect / targetAspect;
            image.uvRect = new Rect(0f, (1f - height) * 0.5f, 1f, height);
        }
    }

    public static CanvasGroup CreateGroup(RectTransform rect)
    {
        CanvasGroup group = rect.gameObject.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = rect.gameObject.AddComponent<CanvasGroup>();
        }

        return group;
    }
}
