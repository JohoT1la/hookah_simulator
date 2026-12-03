using UnityEngine;

/// <summary>
/// Что делает элемент интерфейса. Компонент живёт в префабе, поэтому
/// поведение кнопки сохраняется без пересборки вёрстки из кода.
/// </summary>
public enum MenuActionId
{
    None,
    Screen,
    Continue,
    ExitOpen,
    ExitConfirm,
    ExitCancel,
    SelectMode,
    SelectLounge,
    SelectPreset,
    SettingsTab,
    ResetSettings,
    StartShift,
    LoadingBack
}

/// <summary>
/// Данные нажатия: что именно должен сделать контроллер меню.
/// В сцене и префабе это обычные сериализуемые поля.
/// </summary>
public sealed class MenuAction : MonoBehaviour
{
    public MenuActionId Id;
    public MenuScreen Screen;
    public int Index;
}
