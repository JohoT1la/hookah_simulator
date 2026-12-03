using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Сохраняемые настройки меню: экран, графика, звук.</summary>
[Serializable]
public sealed class MenuSettingsData
{
    public int resolutionIndex = -1;
    public bool fullscreen = true;
    public bool vSync = true;
    public int fpsIndex = 1;
    public int quality = 2;
    public bool shadows = true;
    public int msaaIndex = 1;
    public float renderScale = 1f;
    public float masterVolume = 0.8f;
    public float musicVolume = 0.6f;
    public float effectsVolume = 0.8f;
}

/// <summary>
/// Настройки применяются сразу при изменении ползунка и сохраняются в PlayerPrefs.
/// Значения живут между запусками, поэтому меню стартует с тем же разрешением и звуком.
/// </summary>
public static class MenuSettings
{
    private const string PrefsKey = "hookah.menu.settings.v1";

    public static readonly int[] FpsValues = { 30, 60, 120, 144, 0 };
    public static readonly string[] FpsLabels = { "30", "60", "120", "144", "Без лимита" };
    public static readonly int[] MsaaValues = { 0, 2, 4, 8 };
    public static readonly string[] MsaaLabels = { "Выкл", "2x", "4x", "8x" };

    public static MenuSettingsData Data { get; private set; } = new MenuSettingsData();

    public static event Action Changed;

    public static void Load()
    {
        string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                MenuSettingsData loaded = JsonUtility.FromJson<MenuSettingsData>(json);
                if (loaded != null)
                {
                    Data = loaded;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Настройки меню не прочитались, беру значения по умолчанию: " + e.Message);
            }
        }

        ClampData();
    }

    public static void Save()
    {
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
    }

    public static void ApplyAll()
    {
        ApplyDisplay();
        ApplyGraphics();
        ApplyAudio();
        Save();
        Changed?.Invoke();
    }

    public static void ApplyDisplay()
    {
        List<Vector2Int> sizes = ResolutionOptions();
        FullScreenMode mode = Data.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (Data.resolutionIndex >= 0 && Data.resolutionIndex < sizes.Count)
        {
            Vector2Int size = sizes[Data.resolutionIndex];
            if (size.x != Screen.width || size.y != Screen.height)
            {
                Screen.SetResolution(size.x, size.y, mode);
                return;
            }
        }

        Screen.fullScreenMode = mode;
    }

    public static void ApplyGraphics()
    {
        QualitySettings.vSyncCount = Data.vSync ? 1 : 0;

        int fps = FpsValues[Mathf.Clamp(Data.fpsIndex, 0, FpsValues.Length - 1)];
        Application.targetFrameRate = fps > 0 ? fps : -1;

        int levels = QualitySettings.names.Length;
        if (levels > 0)
        {
            QualitySettings.SetQualityLevel(Mathf.Clamp(Data.quality, 0, levels - 1), true);
        }

        QualitySettings.shadows = Data.shadows ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;
        QualitySettings.antiAliasing = MsaaValues[Mathf.Clamp(Data.msaaIndex, 0, MsaaValues.Length - 1)];

        // В редакторе URP-ассет принадлежит проекту: менять его масштаб из Play нельзя,
        // иначе значение сохранится в ассете. В билде настройка применяется как обычно.
#if !UNITY_EDITOR
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = Mathf.Clamp(Data.renderScale, 0.5f, 2f);
        }
#endif
    }

    public static void ApplyAudio()
    {
        AudioListener.volume = Mathf.Clamp01(Data.masterVolume);
    }

    public static void ResetToDefaults()
    {
        Data = new MenuSettingsData();
        ClampData();
        ApplyAll();
    }

    /// <summary>Уникальные разрешения в порядке возрастания, для выпадающего списка.</summary>
    public static List<Vector2Int> Resolutions()
    {
        List<Vector2Int> result = new List<Vector2Int>();
        Resolution[] all = Screen.resolutions;
        for (int i = 0; i < all.Length; i++)
        {
            Vector2Int size = new Vector2Int(all[i].width, all[i].height);
            if (!result.Contains(size))
            {
                result.Add(size);
            }
        }

        if (result.Count == 0)
        {
            result.Add(new Vector2Int(Screen.width, Screen.height));
        }

        result.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return result;
    }

    /// <summary>Список для меню: текущий размер экрана всегда присутствует, чтобы первый запуск ничего не менял.</summary>
    public static List<Vector2Int> ResolutionOptions()
    {
        List<Vector2Int> list = Resolutions();
        Vector2Int current = new Vector2Int(Screen.width, Screen.height);
        if (!list.Contains(current))
        {
            list.Insert(0, current);
        }

        return list;
    }

    public static string ResolutionLabel(Vector2Int size)
    {
        return size.x + " × " + size.y;
    }

    private static void ClampData()
    {
        List<Vector2Int> sizes = ResolutionOptions();
        if (Data.resolutionIndex < 0 || Data.resolutionIndex >= sizes.Count)
        {
            Data.resolutionIndex = Mathf.Max(0, sizes.IndexOf(new Vector2Int(Screen.width, Screen.height)));
        }

        Data.fpsIndex = Mathf.Clamp(Data.fpsIndex, 0, FpsValues.Length - 1);
        Data.msaaIndex = Mathf.Clamp(Data.msaaIndex, 0, MsaaValues.Length - 1);
        Data.quality = Mathf.Clamp(Data.quality, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        Data.renderScale = Mathf.Clamp(Data.renderScale, 0.5f, 2f);
        Data.masterVolume = Mathf.Clamp01(Data.masterVolume);
        Data.musicVolume = Mathf.Clamp01(Data.musicVolume);
        Data.effectsVolume = Mathf.Clamp01(Data.effectsVolume);
    }
}
