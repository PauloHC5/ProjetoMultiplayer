using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

/// <summary>
/// Analógico flutuante: ao tocar em qualquer ponto desta área (ex.: metade esquerda da tela),
/// o "Stick Background" é movido para o ponto do toque e o toque é repassado ao OnScreenStick,
/// que continua alimentando as Input Actions normalmente (&lt;Gamepad&gt;/leftStick).
/// Ao soltar, o analógico permanece visível na última posição.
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
        // O OnScreenControl já zera o valor do stick quando é desativado; só esquecemos o dedo ativo.
        _activePointerId = NoPointer;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        // Ignora um segundo dedo na mesma área enquanto o primeiro está controlando o analógico.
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
        // A base não volta para a posição original: fica onde o jogador tocou por último.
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

        // A base tem pivot no centro, então posicioná-la pelo mundo funciona independentemente dos anchors.
        stickBackground.position = _area.TransformPoint(local);
    }

    private static float ClampCentered(float value, float min, float max)
    {
        return min > max ? (min + max) / 2f : Mathf.Clamp(value, min, max);
    }
}
