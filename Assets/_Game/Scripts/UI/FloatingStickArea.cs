using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

/// <summary>
/// Floating analog stick: when touching anywhere in this area (e.g. the left half of the screen),
/// the "Stick Background" is moved to the touch point and the touch is forwarded to the OnScreenStick,
/// which keeps feeding the Input Actions as usual (&lt;Gamepad&gt;/leftStick).
/// When released, the stick stays visible at its last position.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FloatingStickArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private const int NoPointer = int.MinValue;

    [Tooltip("RectTransform da base do analógico (pai do OnScreenStick). É reposicionado no ponto do toque.")]
    [SerializeField] private RectTransform stickBackground;

    [Tooltip("OnScreenStick que recebe os eventos de toque repassados por esta área.")]
    [SerializeField] private OnScreenStick stick;

    [Tooltip("Mantém a base do analógico inteira dentro desta área (não corta na borda da tela).")]
    [SerializeField] private bool clampInsideArea = true;

    private RectTransform _area;
    private int _activePointerId = NoPointer;

    private void Awake()
    {
        _area = (RectTransform)transform;
    }

    private void OnDisable()
    {
        // OnScreenControl already resets the stick value when it's disabled; we just forget the active finger.
        _activePointerId = NoPointer;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        // Ignore a second finger in the same area while the first one is controlling the stick.
        if (_activePointerId != NoPointer || stick == null || stickBackground == null) return;
        _activePointerId = eventData.pointerId;

        MoveBackgroundTo(eventData.position, eventData.pressEventCamera);
        ExecuteEvents.Execute(stick.gameObject, eventData, ExecuteEvents.pointerDownHandler);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId || stick == null) return;
        ExecuteEvents.Execute(stick.gameObject, eventData, ExecuteEvents.dragHandler);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId) return;
        _activePointerId = NoPointer;

        if (stick != null)
            ExecuteEvents.Execute(stick.gameObject, eventData, ExecuteEvents.pointerUpHandler);
        // The base doesn't return to its original position: it stays where the player last touched.
    }

    private void MoveBackgroundTo(Vector2 screenPosition, Camera eventCamera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screenPosition, eventCamera, out var local))
            return;

        if (clampInsideArea)
        {
            Rect areaRect = _area.rect;
            Vector2 half = Vector2.Scale(stickBackground.rect.size, stickBackground.lossyScale) / 2f;
            Vector3 areaScale = _area.lossyScale;
            if (areaScale.x != 0f) half.x /= areaScale.x;
            if (areaScale.y != 0f) half.y /= areaScale.y;

            local.x = ClampCentered(local.x, areaRect.xMin + half.x, areaRect.xMax - half.x);
            local.y = ClampCentered(local.y, areaRect.yMin + half.y, areaRect.yMax - half.y);
        }

        // The base has its pivot at the center, so positioning it in world space works regardless of the anchors.
        stickBackground.position = _area.TransformPoint(local);
    }

    private static float ClampCentered(float value, float min, float max)
    {
        return min > max ? (min + max) / 2f : Mathf.Clamp(value, min, max);
    }
}
