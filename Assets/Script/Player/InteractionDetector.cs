using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionDetector : MonoBehaviour
{
    [Header("Настройки каста")]
    [SerializeField] private float interactRange = 2.5f;
    [SerializeField] private float sphereRadius = 0.15f;
    [SerializeField] private LayerMask interactableMask = ~0;

    [Header("Кого считать 'интерактором'")]
    [SerializeField] private GameObject interactor;
    //[SerializeField] private InputActionReference inputActionE;

    public IInteractable CurrentTarget { get; private set; }
    public Action<IInteractable> OnTargetChanged;

    private void Update()
    {
        UpdateTarget();

        if (CurrentTarget is IHighlightable highlightable)
        { highlightable.RefreshHighlight(interactor); }

        if (Input.GetKeyDown(KeyCode.E))
        { TryInteract(); }
    }

    private void UpdateTarget()
    {
        IInteractable found = FindInteractable();

        if (found != CurrentTarget)
        {
            if (CurrentTarget is IHighlightable oldHighlightable)
            { oldHighlightable.ClearHighlight(); }

            CurrentTarget = found;
            OnTargetChanged?.Invoke(CurrentTarget);
        }
    }

    private IInteractable FindInteractable()
    {
        Ray ray = new Ray(transform.position, transform.forward);

        RaycastHit[] hits = Physics.SphereCastAll(ray, sphereRadius, interactRange, interactableMask, QueryTriggerInteraction.Collide);

        if (hits.Length == 0)
        { return null; }

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            var interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && interactable.CanInteract(interactor))
            { return interactable; }
        }

        return null;
    }

    private void TryInteract()
    {
        if (CurrentTarget == null)
        { return; }

        if (!CurrentTarget.CanInteract(interactor))
        { return; }

        CurrentTarget.Interact(interactor);

        UpdateTarget();
    }
}