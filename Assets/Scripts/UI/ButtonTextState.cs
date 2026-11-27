using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonTextState : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler,
    ISelectHandler,
    IDeselectHandler
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private bool clearSelectionOnClick = true;
    [SerializeField] private bool bringTextToFront = true;

    [Header("Colors")]
    [SerializeField]
    private Color normalColor =
        new Color32(0xF3, 0xF5, 0xFA, 0xFF);

    [SerializeField]
    private Color hoverColor =
        new Color32(0xFF, 0x8A, 0x2B, 0xFF);

    [SerializeField]
    private Color pressedColor =
        new Color32(0xFF, 0x8A, 0x2B, 0xFF);

    [SerializeField]
    private Color disabledColor =
        new Color32(0x6C, 0x75, 0x8E, 0xFF);

    [Header("Press Offset (Local Position)")]
    [SerializeField] private float pressDropY = 2f;

    private Button button;
    private Vector3 baseLocalPos;
    private bool isHovered;
    private bool isPressed;

    private void Awake()
    {
        button = GetComponent<Button>();

        if (label == null)
            label = GetComponentInChildren<TMP_Text>(true);

        if (label != null)
        {
            baseLocalPos = label.rectTransform.localPosition;

            if (bringTextToFront)
                label.rectTransform.SetAsLastSibling();
        }

        if (clearSelectionOnClick && button != null)
            button.onClick.AddListener(ClearSelection);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(ClearSelection);
    }

    private void OnEnable()
    {
        isHovered = false;
        isPressed = false;

        if (label != null && bringTextToFront)
            label.rectTransform.SetAsLastSibling();

        RefreshVisual();
    }

    private void OnDisable()
    {
        isPressed = false;

        if (label != null)
            label.rectTransform.localPosition = baseLocalPos;
    }

    private void ClearSelection()
    {
        if (EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        RefreshVisual();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        isPressed = false;
        RefreshVisual();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (button != null && button.interactable)
        {
            isPressed = true;
            RefreshVisual();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        RefreshVisual();
    }

    public void OnSelect(BaseEventData eventData)
    {
        isHovered = true;
        RefreshVisual();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        isHovered = false;
        isPressed = false;
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (label == null)
            return;

        if (bringTextToFront)
            label.rectTransform.SetAsLastSibling();

        if (button != null && !button.interactable)
        {
            label.color = disabledColor;
            label.rectTransform.localPosition = baseLocalPos;
            return;
        }

        if (isPressed)
        {
            label.color = pressedColor;
            label.rectTransform.localPosition =
                baseLocalPos - new Vector3(0f, pressDropY, 0f);
        }
        else if (isHovered)
        {
            label.color = hoverColor;
            label.rectTransform.localPosition = baseLocalPos;
        }
        else
        {
            label.color = normalColor;
            label.rectTransform.localPosition = baseLocalPos;
        }
    }
}