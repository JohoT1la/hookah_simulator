using UnityEngine;

/// <summary>
/// Кран над мойкой. E — включить/выключить. Пока включён, каждый кадр
/// повышает WaterLevel у колбы, которая сейчас стоит в привязанном
/// FlaskSinkSlot. Если колбу убрали, пока льётся вода — кран сам
/// выключается, а не льёт в пустоту.
/// </summary>
public class Faucet : MonoBehaviour, IInteractable
{
    [SerializeField] private FlaskSinkSlot sink;

    [Tooltip("Доля объёма колбы (0..1) в секунду — настраивайте под желаемое время налива. 0.3 ~ 3-4 секунды на полную колбу")]
    [SerializeField] private float fillRatePerSecond = 0.3f;

    [Tooltip("Необязательно: поток воды/партиклы, вкл/выкл вместе с краном")]
    [SerializeField] private GameObject waterStreamVfx;

    public bool IsOn { get; private set; }

    private void Start()
    {
        SetOn(false);
    }

    private void Update()
    {
        if (IsOn == false)
        { return; }

        var flask = sink != null ? sink.PlacedFlask : null;

        if (flask == null)
        {
            SetOn(false); // колбу убрали — не льём в пустую мойку
            return;
        }

        flask.WaterLevel = Mathf.Clamp01(flask.WaterLevel + fillRatePerSecond * Time.deltaTime);
    }

    public string GetPrompt(GameObject interactor)
    { return IsOn ? "E — выключить кран" : "E — включить кран"; }

    public bool CanInteract(GameObject interactor) => true;

    public void Interact(GameObject interactor)
    {
        SetOn(!IsOn);
    }

    private void SetOn(bool on)
    {
        IsOn = on;
        if (waterStreamVfx != null)
        {
            waterStreamVfx.SetActive(on);
            if (sink.PlacedFlask != null)
            { sink.GetComponentInChildren<LogicWaterIndicatorController>().IsSinkAttach = on; }
        }
    }
}
