using UnityEngine;
using UnityEngine.InputSystem;

public class UICursorDotFollow : MonoBehaviour
{
    [SerializeField] private RectTransform dotRectTransform;
    [SerializeField] private Canvas parentCanvas;

    private void Awake()
    {
        if (dotRectTransform == null)
            dotRectTransform = GetComponent<RectTransform>();

        if (parentCanvas == null)
            parentCanvas = GetComponentInParent<Canvas>();
    }

    private void Update()
    {
        if (Pointer.current == null || dotRectTransform == null)
            return;

        Vector2 screenPos = Pointer.current.position.ReadValue();

        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            Camera cam = parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main;
            if (cam != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentCanvas.transform as RectTransform, screenPos, cam, out Vector2 localPoint))
            {
                dotRectTransform.localPosition = localPoint;
                return;
            }
        }

        // En Screen Space - Overlay, la posición en pantalla coincide directamente con la posición del RectTransform
        dotRectTransform.position = screenPos;
    }
}
