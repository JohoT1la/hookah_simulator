using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class LogicWaterIndicatorController : MonoBehaviour
{
    [SerializeField] private Slider _levelWaterIndicator;
    [SerializeField] private GameObject _menuIndicator;
    [SerializeField] private bool _isSinkAttach;
    
    private HookahPart _hookahPart;

    public bool IsSinkAttach { get => _isSinkAttach; set => _isSinkAttach = value; }

    private void Start()
    {
        Construct();
    }

    public void Construct()
    {
        _hookahPart = this.GetComponentInParent<HookahPart>();
        HideMenu();
    }

    public void Update()
    {
        LogicIndicatro();
    }

    public void LogicIndicatro()
    {
        if(_hookahPart != null && _isSinkAttach)
        {
            _levelWaterIndicator.value = _hookahPart.WaterLevel;
        }
    }

    public void ShowMenu() => _menuIndicator.SetActive(true);
    public void HideMenu() => _menuIndicator.SetActive(false);
}