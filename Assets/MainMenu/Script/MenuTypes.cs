using UnityEngine;

/// <summary>
/// Режим смены. Обычный — действия автоматизированы, реалистичный — полный
/// ручной цикл из документа (разобрать, помыть губкой, собрать).
/// </summary>
public enum GameMode
{
    Normal,
    Realistic
}

/// <summary>Экраны главного меню. Одновременно виден только один.</summary>
public enum MenuScreen
{
    Main,
    Mode,
    Lounge,
    Character,
    Settings
}

/// <summary>Общая палитра лаунжа: и для 3D-фона, и для акцентов интерфейса.</summary>
[System.Serializable]
public struct MenuPalette
{
    public Color wall;
    public Color floor;
    public Color counter;
    public Color accent;
    public Color lamp;
    public Color uiAccent;

    public MenuPalette(Color wall, Color floor, Color counter, Color accent, Color lamp, Color uiAccent)
    {
        this.wall = wall;
        this.floor = floor;
        this.counter = counter;
        this.accent = accent;
        this.lamp = lamp;
        this.uiAccent = uiAccent;
    }
}

/// <summary>Описание режима для экрана выбора и для итоговой сводки.</summary>
public sealed class ModeInfo
{
    public GameMode Mode;
    public string Title;
    public string Subtitle;
    public string Tag;
    public string[] Bullets;

    public ModeInfo(GameMode mode, string title, string subtitle, string tag, string[] bullets)
    {
        Mode = mode;
        Title = title;
        Subtitle = subtitle;
        Tag = tag;
        Bullets = bullets;
    }
}

/// <summary>Заведение, которое игрок выбирает после режима.</summary>
public sealed class LoungeInfo
{
    public string Id;
    public string Name;
    public string Tagline;
    public string Description;
    public string[] Badges;
    public string ImageResource;
    public string SceneName;
    public int Difficulty;
    public MenuPalette Palette;

    public LoungeInfo(string id, string name, string tagline, string description, string[] badges,
                      string imageResource, string sceneName, int difficulty, MenuPalette palette)
    {
        Id = id;
        Name = name;
        Tagline = tagline;
        Description = description;
        Badges = badges;
        ImageResource = imageResource;
        SceneName = sceneName;
        Difficulty = difficulty;
        Palette = palette;
    }
}

/// <summary>Персонаж на выбор: префаб из Resources/Guests и два цвета карточки.</summary>
public sealed class CharacterPreset
{
    public string Name;
    public string Description;
    public string Prefab;
    public Color Primary;
    public Color Secondary;

    public CharacterPreset(string name, string description, string prefab, Color primary, Color secondary)
    {
        Name = name;
        Description = description;
        Prefab = prefab;
        Primary = primary;
        Secondary = secondary;
    }
}

/// <summary>Весь контент меню в одном месте, чтобы тексты правились без кода интерфейса.</summary>
public static class MenuCatalog
{
    public static readonly ModeInfo[] Modes =
    {
        new ModeInfo(
            GameMode.Normal,
            "Обычный",
            "Смена от открытия до закрытия, но мытьё, чистка и сборка — одной кнопкой.",
            "для знакомства с циклом",
            new[]
            {
                "Кальян не разбираете: ставите его в раковину и нажимаете «Помыть» — идёт вода, рядом появляется чистый и уже собранный кальян.",
                "Каллауд и чаша чистятся так же: поставить в раковину, нажать — грязь сходит сама, губкой водить не нужно.",
                "Печь включаете по мере заказов, угли берёте готовыми, а вода в колбу набирается до нужной отметки автоматически.",
                "Ошибки прощаются: гость может сделать замечание, но кальян не вернёт и чаевые не срежет.",
                "Открытие и закрытие смены остаются: подготовить кальяны, выставить табак на полки, выключить печь и оставить заявку на угли."
            }),
        new ModeInfo(
            GameMode.Realistic,
            "Реалистичный",
            "Всё как за стойкой руками: разобрать, промыть каждую часть, собрать и проверить тягу.",
            "для тех, кто хочет полный цикл",
            new[]
            {
                "Каждую деталь разбираете и промываете отдельно: берёте губку, наводите на поверхность и водите мышью, пока не сойдёт грязь.",
                "Колбу наполняете сами до метки, шахту вставляете только после промывки, чашу и каллауд ставите последними.",
                "Каллауд чистите губкой вручную, чашу отмываете от табака, а гостям по ходу смены меняете угли.",
                "Смена начинается с подготовки кальянов и полок с табаком, а заканчивается выключением печи и заявкой на угли и ассортимент.",
                "Гость чувствует ошибки: слабая тяга или пережжённый табак — кальян вернут, чаевых будет меньше. Зато и чаевые выше, и диалоги глубже."
            })
    };

    public static readonly LoungeInfo[] Lounges =
    {
        new LoungeInfo(
            "loft",
            "Loft 551",
            "Светлый лофт с кофе-баром",
            "Белый кирпич, чёрные воздуховоды под потолком и длинная бетонная стойка с мягкими серыми стульями. " +
            "На полках банки табака, у стены рядами стоят заправленные кальяны, над залом висит зелёная люстра из мха. " +
            "За стойкой кофемашина, так что гостям наливают не только чай. " +
            "Печь муфельная: угли можно заготовить до смены. В зале хостес и второй кальянщик — в час пик успеваете вдвоём.",
            new[] { "Муфельная печь", "Бар и кофе", "Хостес", "Второй кальянщик" },
            "Lounges/lounge_loft",
            "Kalumbas",
            1,
            new MenuPalette(
                new Color(0.86f, 0.83f, 0.77f),
                new Color(0.55f, 0.54f, 0.53f),
                new Color(0.28f, 0.29f, 0.30f),
                new Color(0.46f, 0.72f, 0.18f),
                new Color(1.00f, 0.86f, 0.62f),
                new Color(0.62f, 0.84f, 0.35f))),
        new LoungeInfo(
            "lodge",
            "Lodge",
            "Табачная лавка-кальянная",
            "Деревянные стеллажи с банками табака занимают больше места, чем столы. " +
            "На стене синий логотип Lodge, рядом холодильник с напитками и нижние полки с кальянами в сборе. " +
            "Печь обычная, поэтому угли ставите по мере заказов; кухни нет — только чай, кофе и печенье. " +
            "Официанта и хостеса нет: гостей встречаете вы и напитки с закусками тоже носите сами.",
            new[] { "Обычная печь", "Чай и закуски", "Без официанта", "Маленький зал" },
            "Lounges/lounge_lodge",
            "Kalumbas",
            2,
            new MenuPalette(
                new Color(0.66f, 0.60f, 0.51f),
                new Color(0.24f, 0.21f, 0.19f),
                new Color(0.52f, 0.45f, 0.37f),
                new Color(0.30f, 0.72f, 1.00f),
                new Color(0.55f, 0.85f, 1.00f),
                new Color(0.38f, 0.78f, 1.00f))),
        new LoungeInfo(
            "darkside",
            "Darkside",
            "Тёмный бар для поздних смен",
            "Чёрный потолок, лампы-клетки и светящиеся вывески DARKSIDE и Starline над баром. " +
            "Вдоль стойки серые мягкие стулья, за спиной деревянные ламели и плитка на полу. " +
            "Бар с подсветкой и почти всегда очередь кальянов. " +
            "Муфельная печь, кухня и бар — работают все: хостес, официант и повар. " +
            "Заказов больше всего, а ошибки замечают быстрее: здесь платят за скорость и точность.",
            new[] { "Муфельная печь", "Кухня и бар", "Хостес и официант", "Полный зал" },
            "Lounges/lounge_darkside",
            "Kalumbas",
            3,
            new MenuPalette(
                new Color(0.10f, 0.10f, 0.11f),
                new Color(0.15f, 0.15f, 0.16f),
                new Color(0.19f, 0.19f, 0.21f),
                new Color(0.95f, 0.62f, 0.24f),
                new Color(1.00f, 0.72f, 0.35f),
                new Color(0.95f, 0.66f, 0.33f)))
    };

    public static readonly CharacterPreset[] Characters =
    {
        new CharacterPreset("Алекс", "Тёмная футболка и джинсы — спокойный образ для любого зала.", "Character01", new Color(0.16f, 0.18f, 0.22f), new Color(0.30f, 0.34f, 0.42f)),
        new CharacterPreset("Мия", "Светлый верх и тёплые тона — хорошо смотрится у светлой стойки.", "Character02", new Color(0.82f, 0.74f, 0.62f), new Color(0.52f, 0.36f, 0.26f)),
        new CharacterPreset("Кай", "Яркая одежда и спортивный силуэт — для оживлённого зала.", "Character03", new Color(0.24f, 0.50f, 0.62f), new Color(0.16f, 0.22f, 0.28f)),
        //new CharacterPreset("Нора", "Пастельные цвета и аккуратный силуэт — подходит под лаунж.", "Character04", new Color(0.68f, 0.48f, 0.56f), new Color(0.90f, 0.84f, 0.80f)),
        new CharacterPreset("Тим", "Классический комплект в нейтральных тонах.", "Character05", new Color(0.34f, 0.36f, 0.30f), new Color(0.72f, 0.68f, 0.58f)),
        new CharacterPreset("Зара", "Тёплый образ с заметной деталью в одежде.", "Character06", new Color(0.76f, 0.44f, 0.22f), new Color(0.24f, 0.18f, 0.16f)),
        new CharacterPreset("Лео", "Тёмный верх и контрастные акценты — образ из бара.", "Character07", new Color(0.18f, 0.17f, 0.20f), new Color(0.62f, 0.24f, 0.22f)),
        new CharacterPreset("Ирис", "Светлая одежда и холодные оттенки.", "Character08", new Color(0.74f, 0.80f, 0.88f), new Color(0.28f, 0.40f, 0.56f)),
        new CharacterPreset("Ян", "Сдержанный серый образ без лишних деталей.", "Character09", new Color(0.44f, 0.44f, 0.46f), new Color(0.20f, 0.20f, 0.22f)),
        new CharacterPreset("Ева", "Насыщенный цвет и лёгкий силуэт — для вечерней смены.", "Character10", new Color(0.52f, 0.28f, 0.52f), new Color(0.86f, 0.76f, 0.86f))
    };

    public static ModeInfo Mode(GameMode mode)
    {
        return Modes[mode == GameMode.Normal ? 0 : 1];
    }

    public static string ModeTitle(GameMode mode)
    {
        return mode == GameMode.Normal ? "Обычный" : "Реалистичный";
    }
}
