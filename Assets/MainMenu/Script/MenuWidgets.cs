using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Спрайты интерфейса: скруглённые панели и градиенты.
/// В редакторе и в собранной игре берутся готовые PNG из Resources/Generated,
/// а если файла нет — рисуются процедурно и в редакторе сразу сохраняются как ассет,
/// чтобы их можно было сериализовать в префаб.
/// </summary>
public static class MenuSprites
{
    private const string GeneratedFolder = "Assets/MainMenu/Resources/Generated";
    private const string GeneratedResourceFolder = "Generated/";

    private static readonly Dictionary<int, Sprite> Rounded = new Dictionary<int, Sprite>();
    private static Sprite _verticalFade;
    private static Sprite _horizontalFade;

    public static Sprite Round(int radius)
    {
        radius = Mathf.Clamp(radius, 2, 128);
        if (!Rounded.TryGetValue(radius, out Sprite sprite))
        {
            string key = "MenuRound_" + radius;
            sprite = LoadGenerated(key) ?? BuildRounded(radius);
            Rounded[radius] = sprite;
        }

        return sprite;
    }

    public static Sprite VerticalFade
    {
        get
        {
            if (_verticalFade == null)
            {
                _verticalFade = LoadGenerated("MenuFadeV") ?? BuildFade(false);
            }

            return _verticalFade;
        }
    }

    public static Sprite HorizontalFade
    {
        get
        {
            if (_horizontalFade == null)
            {
                _horizontalFade = LoadGenerated("MenuFadeH") ?? BuildFade(true);
            }

            return _horizontalFade;
        }
    }

    /// <summary>В редакторе возвращает ассет, а если его нет — создаёт PNG и импортирует как Sprite.</summary>
    private static Sprite LoadGenerated(string key)
    {
#if UNITY_EDITOR
        string path = GeneratedFolder + "/" + key + ".png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null)
        {
            return sprite;
        }

        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null)
        {
            return null;
        }

        Texture2D texture;
        Vector4 border;
        if (key.StartsWith("MenuRound_", StringComparison.Ordinal))
        {
            int radius = int.Parse(key.Substring("MenuRound_".Length));
            texture = BuildRoundedTexture(radius);
            border = new Vector4(radius, radius, radius, radius);
        }
        else
        {
            texture = BuildFadeTexture(key == "MenuFadeH");
            border = Vector4.zero;
        }

        Directory.CreateDirectory(GeneratedFolder);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteBorder = border;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
#else
        return Resources.Load<Sprite>(GeneratedResourceFolder + key);
#endif
    }

    private static Sprite BuildRounded(int radius)
    {
        int size = radius * 2 + 8;
        Texture2D texture = BuildRoundedTexture(radius);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                             new Vector4(radius, radius, radius, radius));
    }

    private static Texture2D BuildRoundedTexture(int radius)
    {
        int size = radius * 2 + 8;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "MenuRounded" + radius,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        return texture;
    }

    private static Sprite BuildFade(bool horizontal)
    {
        Texture2D texture = BuildFadeTexture(horizontal);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Texture2D BuildFadeTexture(bool horizontal)
    {
        const int length = 128;
        Texture2D texture = new Texture2D(horizontal ? length : 1, horizontal ? 1 : length, TextureFormat.RGBA32, false)
        {
            name = horizontal ? "MenuFadeH" : "MenuFadeV",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] pixels = new Color32[length];
        for (int i = 0; i < length; i++)
        {
            // Тёмный левый край для текста меню, плавно уходящий в прозрачность к правому.
            float t = i / (float)(length - 1);
            float alpha = horizontal ? (1f - t) * (1f - t) : Mathf.Clamp01(t);
            pixels[i] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }

        texture.SetPixels32(pixels);
        return texture;
    }
}

/// <summary>Список значений с двумя стрелками: вместо выпадающего списка, который в uGUI собирается громоздко.</summary>
public sealed class MenuCycler
{
    public TextMeshProUGUI Value;
    public Button Previous;
    public Button Next;

    private string[] _options;
    private int _index;
    private Action<int> _changed;

    public void Configure(TextMeshProUGUI value, Button previous, Button next, string[] options, int index, Action<int> changed)
    {
        Value = value;
        Previous = previous;
        Next = next;
        _options = options;
        _changed = changed;
        SetIndex(index, false);
    }

    public void SetIndex(int index, bool notify = true)
    {
        if (_options == null || _options.Length == 0)
        {
            return;
        }

        _index = ((index % _options.Length) + _options.Length) % _options.Length;
        if (Value != null)
        {
            Value.text = _options[_index];
        }

        if (notify)
        {
            _changed?.Invoke(_index);
        }
    }

    public int Index => _index;
}
