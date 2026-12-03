using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>То, что пишется в файл сохранения на диск.</summary>
[Serializable]
public sealed class MenuSaveData
{
    public int version = 1;
    public string mode = nameof(GameMode.Normal);
    public string loungeId = "loft";
    public string characterName = "Мастер";
    public int appearance;
    public string sceneName = "Kalumbas";
    public string savedAtUtc = "";
}

/// <summary>
/// Выбор игрока между экранами меню и файл сохранения. Новая игра пишет файл сразу,
/// поэтому «Продолжить» становится активной, а прогресс игры сможет дописываться
/// в тот же файл, когда в смене появится сохранение состояния.
/// </summary>
public static class MenuSession
{
    private const string FileName = "hookah_shift_save.json";

    public static GameMode Mode { get; private set; } = GameMode.Normal;
    public static LoungeInfo Lounge { get; private set; } = MenuCatalog.Lounges[0];
    public static int Appearance { get; private set; }
    public static string CharacterName { get; private set; } = "Мастер";

    public static MenuSaveData LastSave { get; private set; }
    public static bool HasSave => LastSave != null;

    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

    public static event Action SaveStateChanged;

    public static void Refresh()
    {
        LastSave = null;
        try
        {
            if (File.Exists(SavePath))
            {
                string json = File.ReadAllText(SavePath);
                MenuSaveData data = JsonUtility.FromJson<MenuSaveData>(json);
                if (data != null && !string.IsNullOrEmpty(data.loungeId))
                {
                    LastSave = data;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Сохранение не прочиталось: " + e.Message);
        }

        SaveStateChanged?.Invoke();
    }

    public static void SetLounge(int index)
    {
        Lounge = MenuCatalog.Lounges[Mathf.Clamp(index, 0, MenuCatalog.Lounges.Length - 1)];
    }

    public static void SetMode(GameMode mode)
    {
        Mode = mode;
    }

    public static void SetAppearance(int index)
    {
        Appearance = Mathf.Clamp(index, 0, MenuCatalog.Characters.Length - 1);
    }

    public static void SetCharacterName(string value)
    {
        CharacterName = string.IsNullOrWhiteSpace(value) ? "Мастер" : value.Trim();
    }

    public static void StartNewShift()
    {
        MenuSaveData data = new MenuSaveData
        {
            mode = Mode.ToString(),
            loungeId = Lounge.Id,
            characterName = CharacterName,
            appearance = Appearance,
            sceneName = PlayableSceneFor(Lounge),
            savedAtUtc = DateTime.UtcNow.ToString("o")
        };

        try
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            LastSave = data;
            SaveStateChanged?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogError("Не удалось записать сохранение: " + e.Message);
            LastSave = data;
        }
    }

    public static void ContinueLast()
    {
        if (LastSave == null)
        {
            return;
        }

        Mode = ParseMode(LastSave.mode);
        int loungeIndex = Array.FindIndex(MenuCatalog.Lounges, l => l.Id == LastSave.loungeId);
        SetLounge(loungeIndex < 0 ? 0 : loungeIndex);
        Appearance = Mathf.Clamp(LastSave.appearance, 0, MenuCatalog.Characters.Length - 1);
        CharacterName = string.IsNullOrWhiteSpace(LastSave.characterName) ? "Мастер" : LastSave.characterName;
    }

    /// <summary>Имя сцены, которую реально можно загрузить: только если она есть в Build Settings.</summary>
    public static string PlayableSceneFor(LoungeInfo lounge)
    {
        if (lounge != null && HasScene(lounge.SceneName))
        {
            return lounge.SceneName;
        }

        return HasScene("Kalumbas") ? "Kalumbas" : null;
    }

    public static bool HasScene(string sceneName)
    {
        int count = SceneManager.sceneCountInBuildSettings;
        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (Path.GetFileNameWithoutExtension(path) == sceneName)
            {
                return true;
            }
        }

        return false;
    }

    public static GameMode ParseMode(string value)
    {
        return string.Equals(value, GameMode.Realistic.ToString(), StringComparison.OrdinalIgnoreCase)
            ? GameMode.Realistic
            : GameMode.Normal;
    }
}
