using UnityEngine;

/// <summary>
/// Место в мойке, куда ставится колба перед набором воды. Не часть дерева
/// сборки кальяна (AssemblySlot/HookahPart) — это отдельная фиксированная
/// "розетка" в мире, принимающая конкретно Flask. Faucet читает PlacedFlask
/// отсюда, чтобы знать, во что лить воду.
/// </summary>
public class FlaskSinkSlot : MonoBehaviour, IInteractable, IHighlightable
{
    [Tooltip("Точка в мойке, где физически стоит колба")]
    [SerializeField] private Transform attachPoint;

    [Tooltip("Необязательно: подсветка места в мойке, когда в руке подходящая колба")]
    [SerializeField] private GameObject highlightObject;

    public HookahPart PlacedFlask { get; private set; }
    public bool HasFlask => PlacedFlask != null;

    public string GetPrompt(GameObject interactor)
    {
        if (PlacedFlask == null)
        { return CanPlace(interactor) ? "E — поставить колбу в мойку" : null; }

        return HandIsEmpty(interactor) ? "E — забрать колбу" : null;
    }

    public bool CanInteract(GameObject interactor)
    {
        return CanPlace(interactor) || (PlacedFlask != null && HandIsEmpty(interactor));
    }

    public void Interact(GameObject interactor)
    {
        var hand = interactor.GetComponent<HeldItemSlot>();

        if (hand == null) 
        { return; }

        if (PlacedFlask == null && hand.Current is HookahPart flask && flask.partType == HookahPartType.Flask)
        {
            PlaceFlask(flask);
            PlacedFlask.GetComponentInChildren<LogicWaterIndicatorController>().ShowMenu();
            hand.ConsumeCurrent();
            return;
        }

        if (PlacedFlask != null && hand.Current == null)
        {
            PlacedFlask.GetComponentInChildren<LogicWaterIndicatorController>().HideMenu();
            flask = PlacedFlask;
            PlacedFlask = null;
            flask.transform.SetParent(null);
            hand.Hold(flask);
        }
    }

    public void RefreshHighlight(GameObject interactor)
    {
        if (highlightObject != null) highlightObject.SetActive(PlacedFlask == null && CanPlace(interactor));
    }

    public void ClearHighlight()
    {
        if (highlightObject != null) highlightObject.SetActive(false);
    }

    private bool CanPlace(GameObject interactor)
    {
        if (PlacedFlask != null) return false;
        var hand = interactor != null ? interactor.GetComponent<HeldItemSlot>() : null;
        return hand != null && hand.Current is HookahPart flask && flask.partType == HookahPartType.Flask;
    }

    private static bool HandIsEmpty(GameObject interactor)
    {
        var hand = interactor != null ? interactor.GetComponent<HeldItemSlot>() : null;
        return hand != null && hand.Current == null;
    }

    private void PlaceFlask(HookahPart flask)
    {
        PlacedFlask = flask;

        // Выравниваем так же, как HeldItemSlot.PlaceAt — через PlacementPivot,
        // а не сырой transform, чтобы колба не "утопала" или не стояла криво
        // в держателе мойки из-за pivot'а, заточенного под сборку.
        Transform t = flask.transform;
        Transform pivot = flask.PlacementPivot;

        Vector3 pivotLocalPos = pivot == t ? Vector3.zero : pivot.localPosition;
        Quaternion pivotLocalRot = pivot == t ? Quaternion.identity : pivot.localRotation;

        t.SetParent(attachPoint, false);
        t.localRotation = Quaternion.Inverse(pivotLocalRot);
        t.localPosition = -(t.localRotation * pivotLocalPos);

        flask.OnDropped(); // возвращаем коллайдер — колбу снова видно детектору
    }
}
