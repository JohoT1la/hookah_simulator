using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Держит текущий предмет в руке игрока. Вешается на корневой объект Player
/// (тот же, что передаётся как interactor в InteractionDetector).
/// </summary>
public class HeldItemSlot : MonoBehaviour
{
    [Tooltip("Точка на руке/камере, куда крепится предмет")]
    [SerializeField] private Transform handAnchor;

    [Header("Прицельное размещение (Q, если целимся в поверхность)")]
    [Tooltip("Камера игрока — откуда считается направление взгляда для размещения")]
    [SerializeField] private Transform aimOrigin;
    [SerializeField] private float placeRange = 3f;
    [Tooltip("Слои, на которые можно класть предметы: стол, полка, пол, ДРУГИЕ " +
             "детали (класть деталь на деталь — нормальное действие, слой " +
             "деталей исключать не нужно)")]
    [SerializeField] private LayerMask placeableSurfaceMask = ~0;

    public ICarryable Current { get; private set; }

    private Transform _originalParent;
    private Vector3 _originalLocalPosition;
    private Quaternion _originalLocalRotation;

    private void Update()
    {
        if (Current == null || Keyboard.current == null) return;

        if (Keyboard.current.qKey.wasPressedThisFrame) PlaceOrReturn();
    }

    public bool TryHold(ICarryable item)
    {
        if (Current != null || item == null) return false;
        Hold(item);
        return true;
    }

    public void Hold(ICarryable item)
    {
        Current = item;

        var t = (item as MonoBehaviour)?.transform;

        // Запоминаем ДО репарентинга — это то самое место в мире (или
        // предыдущий слот сборки), куда нужно будет вернуть предмет по Q.
        if (t != null)
        {
            _originalParent = t.parent;
            _originalLocalPosition = t.localPosition;
            _originalLocalRotation = t.localRotation;
        }

        item.OnPickedUp(gameObject);

        if (t == null || handAnchor == null) return;

        Transform attachPoint = item.AttachPoint;

        // Локальные позицию/поворот AttachPoint относительно самого предмета
        // считаем ДО репарентинга — они не зависят от того, кто родитель
        // предмета, так что это надёжная точка отсчёта (в отличие от
        // "текущей" world/local позиции, которая после SetParent мусорная).
        Vector3 attachLocalPos = attachPoint == t ? Vector3.zero : attachPoint.localPosition;
        Quaternion attachLocalRot = attachPoint == t ? Quaternion.identity : attachPoint.localRotation;

        t.SetParent(handAnchor, false);

        // Решаем уравнение "AttachPoint должен совпасть с handAnchor (0,0,0 / identity)":
        // t.localRotation * attachLocalRot = identity
        // t.localPosition + t.localRotation * attachLocalPos = 0
        t.localRotation = Quaternion.Inverse(attachLocalRot);
        t.localPosition = -(t.localRotation * attachLocalPos);
    }

    /// <summary>
    /// Единственная точка входа по Q. Если игрок сейчас целится в подходящую
    /// поверхность (в пределах placeRange) — кладём предмет именно туда, это
    /// явное намерение "поставить сюда". Если нет — трактуем нажатие как
    /// "просто убрать из рук" и возвращаем предмет туда, откуда взяли.
    /// </summary>
    public void PlaceOrReturn()
    {
        if (Current == null) return;

        if (TryFindPlacementPoint(out Vector3 point))
        {
            PlaceAt(point);
        }
        else
        {
            ReturnToOrigin();
        }
    }

    private void PlaceAt(Vector3 point)
    {
        var item = Current;
        var t = (item as MonoBehaviour)?.transform;

        if (t != null)
        {
            Transform pivot = item.PlacementPivot;

            // Локальные позицию/поворот PlacementPivot относительно самой детали
            // считаем ДО отсоединения от руки — они не зависят от родителя,
            // тот же приём, что и для AttachPoint в Hold().
            Vector3 pivotLocalPos = pivot == t ? Vector3.zero : pivot.localPosition;
            Quaternion pivotLocalRot = pivot == t ? Quaternion.identity : pivot.localRotation;

            t.SetParent(null);

            // Ставим деталь так, чтобы PlacementPivot оказался ровно в точке
            // поверхности с нулевым мировым поворотом — то есть встал именно
            // так, как вы его выставили в редакторе (обычно это и есть "стоит
            // ровно"), а не как деталь была повёрнута в руке.
            t.rotation = Quaternion.Inverse(pivotLocalRot);
            t.position = point - (t.rotation * pivotLocalPos);
        }

        item.OnDropped();
        Current = null;
    }

    private bool TryFindPlacementPoint(out Vector3 point)
    {
        point = default;
        if (aimOrigin == null) return false;

        var ray = new Ray(aimOrigin.position, aimOrigin.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, placeRange, placeableSurfaceMask, QueryTriggerInteraction.Ignore))
            return false;

        // Единственное ограничение — не класть на стены/вертикальные
        // поверхности, физически там ничего не удержится. Класть деталь
        // на другую деталь (основание на основание, блюдце на блюдце) —
        // нормальный случай, отдельно не фильтруется.
        if (Vector3.Dot(hit.normal, Vector3.up) < 0.5f) return false;

        point = hit.point;
        return true;
    }

    /// <summary>
    /// Вернуть предмет туда, откуда его взяли. Вызывается из PlaceOrReturn,
    /// когда игрок не целится ни в какую подходящую поверхность. Если это
    /// деталь, снятая со сборки — она сама переустановится обратно в слот
    /// (см. ICarryable.TryReturnToOrigin). Если предмет просто лежал в мире —
    /// восстанавливаем сохранённые родителя/позицию/поворот.
    /// </summary>
    public void ReturnToOrigin()
    {
        if (Current == null) return;

        var item = Current;
        var t = (item as MonoBehaviour)?.transform;

        bool handledByItem = item.TryReturnToOrigin();

        if (!handledByItem && t != null)
        {
            t.SetParent(_originalParent, false);
            t.localPosition = _originalLocalPosition;
            t.localRotation = _originalLocalRotation;
        }

        item.OnDropped();
        Current = null;
    }

    /// <summary>
    /// Предмет ушёл не "на пол", а в слот сборки (HookahPart.Interact сам
    /// переставил его в мир) — просто освобождаем руку без повторного дропа.
    /// </summary>
    public void ConsumeCurrent()
    {
        Current = null;
    }
}
