using UnityEngine;

/// <summary>
/// Один слот, который деталь (HookahPart) предлагает для присоединения
/// другой детали. Например, у "Основания" таких слотов четыре —
/// под погружную часть, оболочку, внутреннюю трубку и коннектор шланга.
/// Настраивается в инспекторе на префабе детали.
/// </summary>
[System.Serializable]
public class AssemblySlot
{
    [Tooltip("Уникален в пределах ЭТОЙ детали. Используется в " +
             "blockedByOccupiedSlotIds для ссылок на другие слоты, плюс для UI/отладки")]
    public string slotId;

    public HookahPartType acceptedType;

    [Tooltip("slotId других слотов ЭТОЙ ЖЕ детали, которые, если заняты, делают " +
             "этот слот недоступным (например, слот блюдца ссылается на slotId " +
             "коннектора чаши). Если исключение должно быть взаимным — пропишите " +
             "ссылку и на обратной стороне тоже, это не делается автоматически")]
    public string[] blockedByOccupiedSlotIds = System.Array.Empty<string>();

    [Tooltip("Влияет не на возможность собрать, а на то, будет ли кальян " +
             "куриться (например, погружная часть обязательна функционально, " +
             "оболочка — нет). Используется расчётом качества сессии, не сборкой.")]
    public bool functionallyRequired;

    [Tooltip("Точка, в которую визуально встанет дочерняя деталь")]
    public Transform attachPoint;

    [Tooltip("Объект-подсветка/призрак в этой точке. Изначально выключен в сцене, " +
             "включается автоматически, когда игрок держит подходящую деталь")]
    public GameObject highlightObject;

    [System.NonSerialized] public HookahPart current;

    public bool IsEmpty => current == null;
}
