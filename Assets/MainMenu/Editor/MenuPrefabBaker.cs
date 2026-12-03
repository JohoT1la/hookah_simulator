using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Собирает интерфейс меню в префаб Assets/MainMenu/Resources/MainMenuCanvas.prefab.
/// Вёрстка после этого правится в префабе, а код только связывает кнопки и данные.
/// </summary>
[InitializeOnLoad]
public static class MenuPrefabBaker
{
    public const string PrefabPath = "Assets/MainMenu/Resources/MainMenuCanvas.prefab";

    private const string BrokenPrefabPath = "Assets/MainMenu/Resources/MainMenuCanvas.broken.prefab";

    private const string AutoBakeKey = "Hookah.MainMenu.AutoBake";

    static MenuPrefabBaker()
    {
        EditorApplication.delayCall += AutoBakeOnce;
    }

    [MenuItem("Hookah/Меню/Собрать префаб интерфейса")]
    public static void BakeMenuPrefab()
    {
        if (File.Exists(PrefabPath) &&
            !EditorUtility.DisplayDialog(
                "Пересобрать префаб?",
                "MainMenuCanvas.prefab уже существует. Новый префаб перезапишет его, и правки вёрстки пропадут.",
                "Пересобрать",
                "Отмена"))
        {
            return;
        }

        if (Bake())
        {
            EditorUtility.DisplayDialog("Готово", "Префаб меню собран:\n" + PrefabPath, "Ок");
        }
    }

    private static void AutoBakeOnce()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBakeOnce;
            return;
        }

        string key = AutoBakeKey + Application.dataPath;
        bool exists = File.Exists(PrefabPath);
        if (exists && PrefabLooksValid())
        {
            return;
        }

        if (!exists && EditorPrefs.GetBool(key, false))
        {
            return;
        }

        if (exists)
        {
            Debug.LogWarning("[MenuPrefabBaker] Префаб меню собран без компонентов интерфейса и будет пересобран.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(BrokenPrefabPath);
                AssetDatabase.CopyAsset(PrefabPath, BrokenPrefabPath);
            }
        }

        if (Bake())
        {
            EditorPrefs.SetBool(key, true);
        }
    }

    /// <summary>Вызов из командной строки: Unity -batchmode -executeMethod MenuPrefabBaker.BakeFromCommandLine.</summary>
    public static void BakeFromCommandLine()
    {
        bool ok = Bake();
        if (!ok)
        {
            EditorApplication.Exit(1);
        }
    }

    /// <summary>В префабе должны быть сами компоненты кнопок, а не одни голые объекты.</summary>
    private static bool PrefabLooksValid()
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        return asset != null &&
               asset.GetComponentsInChildren<MenuButtonView>(true).Length > 0 &&
               asset.GetComponentsInChildren<MenuAction>(true).Length > 0;
    }

    private static bool Bake()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject root = null;
        try
        {
            root = new GameObject("MenuBakeRoot");
            SceneManager.MoveGameObjectToScene(root, scene);

            MainMenuController controller = root.AddComponent<MainMenuController>();
            Canvas canvas = controller.BuildCanvas(root.transform);
            canvas.gameObject.name = "MainMenuCanvas";

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(canvas.gameObject, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[MenuPrefabBaker] Префаб меню собран: " + PrefabPath);
            return true;
        }
        catch (System.Exception error)
        {
            Debug.LogError("[MenuPrefabBaker] Не удалось собрать префаб меню: " + error);
            return false;
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
