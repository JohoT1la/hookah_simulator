using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Выносит все материалы, встроенные в FBX модели бара, в отдельные .mat-ассеты
/// и подменяет их в модели через remap импортёра. Заодно снимает со сцены
/// ручные override материалов, которые после переноса стали бы ссылками в пустоту.
/// </summary>
public static class ModelMaterialExtractor
{
    const string FbxPath = "Assets/Model/BarLounge_Start.fbx";
    const string MatDir = "Assets/Model/Materal/RoomStartMenu";
    const string ScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Hookah/Модель/Вынести материалы модели в Materal")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int reverted = RevertMaterialOverrides();
        var (created, updated) = Extract();
        var (renderers, holes, foreign) = Report();
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[материалы] override снято: {reverted}; " +
                  $"создано .mat: {created}, обновлено: {updated}; " +
                  $"рендереров в сцене: {renderers}, слотов без материала: {holes}");
        foreach (var f in foreign)
            Debug.LogWarning("[материалы] материал вне Assets/Model/Materal: " + f);
    }

    static int RevertMaterialOverrides()
    {
        int reverted = 0;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (source == null || AssetDatabase.GetAssetPath(source) != FbxPath) continue;

                foreach (var r in t.GetComponents<Renderer>())
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(r);
                    if (src == null) continue;
                    if (r.sharedMaterials.SequenceEqual(src.sharedMaterials)) continue;

                    var prop = new SerializedObject(r).FindProperty("m_Materials");
                    if (prop == null) continue;
                    PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
                    reverted++;
                }
            }
        }
        return reverted;
    }

    static (int created, int updated) Extract()
    {
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[материалы] не найден ModelImporter: " + FbxPath);
            return (0, 0);
        }

        AssetDatabase.CreateFolder("Assets/Model/Materal", "RoomStartMenu");
        int created = 0, updated = 0;

        var embedded = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Material>().OrderBy(m => m.name);
        foreach (var src in embedded)
        {
            string dst = MatDir + "/" + src.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(dst);
            if (mat == null)
            {
                mat = new Material(src) { name = src.name };
                AssetDatabase.CreateAsset(mat, dst);
                created++;
            }
            else
            {
                mat.shader = src.shader;
                mat.CopyPropertiesFromMaterial(src);
                mat.shaderKeywords = src.shaderKeywords;
                EditorUtility.SetDirty(mat);
                updated++;
            }
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
        }

        importer.SaveAndReimport();
        AssetDatabase.SaveAssets();
        return (created, updated);
    }

    static (int renderers, int holes, List<string> foreign) Report()
    {
        var foreign = new List<string>();
        int holes = 0;
        var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var r in renderers)
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null)
                {
                    holes++;
                    Debug.LogWarning("[материалы] пустой слот: " + PathOf(r.transform));
                    continue;
                }
                string path = AssetDatabase.GetAssetPath(m);
                if (!path.StartsWith("Assets/Model/Materal"))
                    foreign.Add(path + " — " + PathOf(r.transform));
            }
        }
        return (renderers.Length, holes, foreign);
    }

    static string PathOf(Transform t)
    {
        var s = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }
}
