using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Точка входа сцены MainMenu: применяет настройки, гарантирует EventSystem
/// и запускает контроллер интерфейса. Сцену и камеру не создаёт — они уже есть.
/// Запускается сама при открытии сцены MainMenu, даже если объекта в сцене нет.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class MainMenuBootstrap : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        if (SceneManager.GetActiveScene().name != "MainMenu" || FindFirstObjectByType<MainMenuBootstrap>() != null)
        {
            return;
        }

        new GameObject("MainMenuBootstrap").AddComponent<MainMenuBootstrap>();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        MenuSettings.Load();
        MenuSettings.ApplyAll();

        EnsureEventSystem();

        GameObject menuObject = new GameObject("MainMenu");
        MainMenuController controller = menuObject.AddComponent<MainMenuController>();
        controller.Initialize();

        MenuGuests.Populate();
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
