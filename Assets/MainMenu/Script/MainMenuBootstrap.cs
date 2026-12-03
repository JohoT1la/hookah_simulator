using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

/// <summary>
/// Точка входа сцены MainMenu: создаёт фон, превью мастера и интерфейс.
/// В самой сцене достаточно одного объекта с этим компонентом.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class MainMenuBootstrap : MonoBehaviour
{
    [Tooltip("Показывать мастера на подиуме на экране создания персонажа.")]
    [SerializeField] private bool showCharacterPreview = true;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        MenuSettings.Load();
        MenuSettings.ApplyAll();

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.24f, 0.23f, 0.22f);

        EnsureEventSystem();

        int loungeIndex = Mathf.Max(0, System.Array.FindIndex(MenuCatalog.Lounges, l => l.Id == MenuSession.Lounge.Id));
        GameObject backdropObject = new GameObject("LoungeBackground");
        MenuBackdrop backdrop = backdropObject.AddComponent<MenuBackdrop>();
        backdrop.Build(MenuCatalog.Lounges[loungeIndex].Palette);

        MenuCharacterPreview preview = null;
        if (showCharacterPreview)
        {
            GameObject previewObject = new GameObject("CharacterPreview");
            previewObject.transform.SetParent(backdropObject.transform, false);
            preview = previewObject.AddComponent<MenuCharacterPreview>();
            preview.Build();
        }

        GameObject menuObject = new GameObject("MainMenu");
        MainMenuController controller = menuObject.AddComponent<MainMenuController>();
        controller.Initialize(backdrop, preview);
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystem.transform.SetParent(null);
    }
}
