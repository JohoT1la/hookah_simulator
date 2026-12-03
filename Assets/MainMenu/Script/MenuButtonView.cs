using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Кнопка меню с плавной подсветкой и рамкой. Одна и та же для пунктов,
/// режимов, заведений и пресетов персонажа.
/// </summary>
public sealed class MenuButtonView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Button Button;
    public Image Background;
    public Image Border;
    public TextMeshProUGUI Label;

    [SerializeField] private Color _idle;
    [SerializeField] private Color _accent;
    [SerializeField] private bool _selected;
    [SerializeField] private bool _hovered;
    [SerializeField] private bool _interactable = true;
    [SerializeField] private float _scale = 1f;
    [SerializeField] private float _hoverScale = 1.012f;

    public void Configure(Image background, Image border, TextMeshProUGUI label, Color idle, Color accent, float hoverScale = 1.012f)
    {
        Background = background;
        Border = border;
        Label = label;
        _idle = idle;
        _accent = accent;
        _hoverScale = hoverScale;
        Refresh(true);
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
    }

    public void SetInteractable(bool interactable)
    {
        _interactable = interactable;
        if (Button != null)
        {
            Button.interactable = interactable;
        }

        if (Label != null)
        {
            Label.color = interactable ? new Color(0.96f, 0.95f, 0.93f) : new Color(0.55f, 0.54f, 0.52f, 0.7f);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _scale = 0.985f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _scale = 1f;
    }

    private void Update()
    {
        Refresh(false);
        float hover = _hovered && _interactable ? _hoverScale : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (_scale * hover), Time.unscaledDeltaTime * 14f);
    }

    private void Refresh(bool instant)
    {
        if (!_interactable)
        {
            if (Background != null)
            {
                Background.color = new Color(_idle.r, _idle.g, _idle.b, 0.25f);
            }

            if (Border != null)
            {
                Border.color = new Color(_accent.r, _accent.g, _accent.b, 0.05f);
            }

            return;
        }

        float target = _selected ? 0.34f : _hovered ? 0.18f : 0f;
        Color wanted = new Color(_idle.r + (_accent.r - _idle.r) * target,
                                 _idle.g + (_accent.g - _idle.g) * target,
                                 _idle.b + (_accent.b - _idle.b) * target,
                                 _idle.a);
        if (Background != null)
        {
            Background.color = instant ? wanted : Color.Lerp(Background.color, wanted, Time.unscaledDeltaTime * 12f);
        }

        if (Border != null)
        {
            Color borderWanted = new Color(_accent.r, _accent.g, _accent.b, _selected ? 0.9f : _hovered ? 0.45f : 0.12f);
            Border.color = instant ? borderWanted : Color.Lerp(Border.color, borderWanted, Time.unscaledDeltaTime * 12f);
        }
    }
}
