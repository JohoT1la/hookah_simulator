using UnityEngine;

/// <summary>
/// Деталь кальяна. Может быть в трёх состояниях: лежит в мире, находится
/// в руке игрока (ICarryable), присоединена как дочерняя деталь к другой
/// HookahPart через один из её AssemblySlot.
/// Одновременно сама предлагает свои слоты (slots) для дальнейшей сборки —
/// так основание принимает трубку, а трубка потом принимает коннектор чаши,
/// одним и тем же механизмом.
/// </summary>
[RequireComponent(typeof(Collider))]
public class HookahPart : MonoBehaviour, ICarryable, IInteractable, IHighlightable
{
    [Header("Тип детали")]
    public HookahPartType partType;

    [Header("Точка удержания в руке")]
    [Tooltip("Должна быть ПРЯМЫМ дочерним объектом этой детали (не внуком) — " +
             "расчёт позиции в руке использует её localPosition/localRotation " +
             "относительно самой детали")]
    [SerializeField] private Transform holdAttachPoint;

    [Header("Точка опоры при свободном размещении (Q на поверхность)")]
    [Tooltip("Отдельно от holdAttachPoint! holdAttachPoint/Pivot детали обычно в " +
             "(0,0,0) под стыковку в сборке — если положить деталь на стол по этой же " +
             "точке, она провалится в столешницу, зависнет в воздухе или ляжет криво " +
             "по повороту. Сюда — child-объект в месте, которым деталь реально касается " +
             "поверхности (нижняя грань меша), ПОВЁРНУТЫЙ так, как деталь должна стоять " +
             "(обычно совпадает с ориентацией самой модели). Должна быть ПРЯМЫМ дочерним " +
             "объектом (не внуком) — и позиция, и поворот считаются относительно самой " +
             "детали. Если не задано — используется сам transform (старое поведение, тот " +
             "самый баг с pivot'ом и поворотом)")]
    [SerializeField] private Transform placementPivot;

    [Header("Слоты, которые ЭТА деталь предлагает для дочерних деталей")]
    public AssemblySlot[] slots = System.Array.Empty<AssemblySlot>();

    [Tooltip("Если включено — как только эта деталь сама куда-то присоединена " +
             "(IsAttached == true), её СОБСТВЕННЫЕ слоты перестают принимать новые " +
             "детали. Пример: включить у Основания — после того как оно установлено " +
             "в колбу, нельзя больше менять шахту (внутреннюю трубку, оболочку и т.д.), " +
             "нужно сначала вынуть основание обратно. У большинства деталей (внутренняя " +
             "трубка и т.д.) должно оставаться выключенным — им продолжать собираться " +
             "после присоединения к родителю нормально.")]
    [SerializeField] private bool locksOwnSlotsWhileAttached;

    [HideInInspector] public HookahPart parentPart;
    [HideInInspector] public AssemblySlot occupyingSlot;

    public bool IsAttached => parentPart != null;

    [Tooltip("Деталь после использования в сессии курения — нужно помыть перед " +
             "повторной сборкой. Ставится вручную для теста или будущей " +
             "механикой сессии курения через MarkUsed()")]
    public bool IsDirty;

    [Header("Только для partType == Flask")]
    [Tooltip("Текущий уровень воды, 0..1. Наполняется через кран (см. Faucet), " +
             "не выставляется мгновенно одним нажатием")]
    [Range(0f, 1f)]
    public float WaterLevel;

    [Tooltip("Диапазон уровня воды, который считается правильным. Недолили или " +
             "перелили — кальян куриться хуже (не куриться вовсе или заливать). " +
             "Используется будущим расчётом качества сессии, само по себе " +
             "сборке не мешает")]
    public float optimalWaterMin = 0.4f;
    public float optimalWaterMax = 0.6f;

    public bool HasWater => WaterLevel > 0f;

    private Collider _collider;
    private Rigidbody _rigidbody; // может отсутствовать — не обязателен

    private AssemblySlot _highlightedSlot;

    // Куда деталь вернётся по Q, если её взяли, СНЯВ со сборки
    // (а не просто подняв с земли) — см. TryReturnToOrigin
    private HookahPart _pendingReattachParent;
    private AssemblySlot _pendingReattachSlot;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _rigidbody = GetComponent<Rigidbody>();
    }

    // ---------------- ICarryable ----------------

    public Transform AttachPoint => holdAttachPoint != null ? holdAttachPoint : transform;
    public Transform PlacementPivot => placementPivot != null ? placementPivot : transform;

    public void OnPickedUp(GameObject interactor)
    {
        if (_rigidbody != null) _rigidbody.isKinematic = true;
        if (_collider != null) _collider.enabled = false; // не мешаем сферкасту, пока в руке
    }

    public void OnDropped()
    {
        if (_rigidbody != null) _rigidbody.isKinematic = false;
        if (_collider != null) _collider.enabled = true;
    }

    // ---------------- IInteractable ----------------
    // Логика "присоединить ко мне то, что в руке" / "забрать меня обратно в руку"

    public string GetPrompt(GameObject interactor)
    {
        var slot = FindMatchingEmptySlot(interactor);
        if (slot != null) return $"E — установить {GetPartLabel(slot.acceptedType)}";

        if (HandIsEmpty(interactor))
        {
            // Деталь может быть либо уже прикреплена к чему-то (тогда снимаем),
            // либо просто лежать в мире сама по себе (тогда просто поднимаем) —
            // для игрока с пустыми руками это одно и то же нажатие E.
            return IsAttached
                ? $"E — снять {GetPartLabel(partType)}"
                : $"E — поднять {GetPartLabel(partType)}";
        }

        return null;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (FindMatchingEmptySlot(interactor) != null) return true;

        // Пустые руки — деталь всегда можно поднять: снять с родителя,
        // если она прикреплена, либо просто взять, если лежит сама по себе.
        return HandIsEmpty(interactor);
    }

    public void Interact(GameObject interactor)
    {
        var hand = interactor.GetComponent<HeldItemSlot>();
        if (hand == null) return;

        var slot = FindMatchingEmptySlot(interactor);
        if (slot != null && hand.Current is HookahPart heldPart)
        {
            AttachChild(heldPart, slot);
            hand.ConsumeCurrent(); // деталь ушла из руки в слот, не "выброшена" в мир
            return;
        }

        if (hand.Current == null)
        {
            if (IsAttached)
            {
                // Запоминаем, откуда сняли — если по Q вернём обратно,
                // это должно быть настоящее переприсоединение к слоту
                // (обновляет AssemblySlot.current), а не просто перемещение
                // трансформа.
                _pendingReattachParent = parentPart;
                _pendingReattachSlot = occupyingSlot;
                Detach();
            }
            else
            {
                _pendingReattachParent = null;
                _pendingReattachSlot = null;
            }

            hand.Hold(this);
        }
    }

    /// <summary>
    /// Часть ICarryable — см. интерфейс. Если деталь была снята со слота,
    /// пытаемся переустановить её обратно в тот же слот; если слот с тех пор
    /// заняли чем-то другим, возвращаем false, и HeldItemSlot сам решит,
    /// что делать с "голым" перемещением трансформа.
    /// </summary>
    public bool TryReturnToOrigin()
    {
        if (_pendingReattachParent != null && _pendingReattachSlot != null && _pendingReattachSlot.IsEmpty)
        {
            _pendingReattachParent.AttachChild(this, _pendingReattachSlot);
            _pendingReattachParent = null;
            _pendingReattachSlot = null;
            return true;
        }

        _pendingReattachParent = null;
        _pendingReattachSlot = null;
        return false; // деталь просто лежала в мире — восстановление трансформа сделает HeldItemSlot
    }

    // ---------------- IHighlightable ----------------

    public void RefreshHighlight(GameObject interactor)
    {
        var slot = FindMatchingEmptySlot(interactor);
        if (slot == _highlightedSlot) return;

        if (_highlightedSlot != null) SetSlotHighlight(_highlightedSlot, false);
        _highlightedSlot = slot;
        if (_highlightedSlot != null) SetSlotHighlight(_highlightedSlot, true);
    }

    public void ClearHighlight()
    {
        if (_highlightedSlot != null) SetSlotHighlight(_highlightedSlot, false);
        _highlightedSlot = null;
    }

    private static void SetSlotHighlight(AssemblySlot slot, bool on)
    {
        if (slot.highlightObject != null) slot.highlightObject.SetActive(on);
    }

    // ---------------- Внутренняя логика ----------------

    private AssemblySlot FindMatchingEmptySlot(GameObject interactor)
    {
        var hand = interactor != null ? interactor.GetComponent<HeldItemSlot>() : null;
        if (hand == null || !(hand.Current is HookahPart heldPart)) return null;

        foreach (var slot in slots)
        {
            if (slot.acceptedType == heldPart.partType && IsSlotAvailable(slot))
                return slot;
        }
        return null;
    }

    private bool IsSlotAvailable(AssemblySlot slot)
    {
        if (!slot.IsEmpty) return false;

        if (slot.blockedByOccupiedSlotIds != null)
        {
            foreach (var blockerId in slot.blockedByOccupiedSlotIds)
            {
                var blocker = System.Array.Find(slots, s => s.slotId == blockerId);
                if (blocker != null && !blocker.IsEmpty) return false;
            }
        }

        return true;
    }

    private static bool HandIsEmpty(GameObject interactor)
    {
        var hand = interactor != null ? interactor.GetComponent<HeldItemSlot>() : null;
        return hand != null && hand.Current == null;
    }

    private void AttachChild(HookahPart child, AssemblySlot slot)
    {
        slot.current = child;
        child.parentPart = this;
        child.occupyingSlot = slot;

        Transform point = slot.attachPoint != null ? slot.attachPoint : transform;
        child.transform.SetParent(point, false);
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;

        child.OnDropped(); // возвращаем коллайдер — деталь снова видна детектору (для снятия обратно)
    }

    public void Detach()
    {
        if (occupyingSlot != null) occupyingSlot.current = null;
        parentPart = null;
        occupyingSlot = null;
        transform.SetParent(null);
    }

    /// <summary>Вызывается будущей механикой сессии курения, когда гость закончил.</summary>
    public void MarkUsed() => IsDirty = true;

    /// <summary>Вызывается станцией мойки.</summary>
    public void SetClean() => IsDirty = false;

    public static string GetPartLabel(HookahPartType type) => type switch
    {
        HookahPartType.Flask => "колбу",
        HookahPartType.Base => "основание",
        HookahPartType.DownStem => "погружную часть",
        HookahPartType.Shell => "оболочку",
        HookahPartType.InnerTube => "внутреннюю трубку",
        HookahPartType.Saucer => "блюдце",
        HookahPartType.BowlConnector => "коннектор чаши",
        HookahPartType.HoseConnector => "коннектор шланга",
        HookahPartType.Hose => "шланг",
        _ => type.ToString()
    };
}
