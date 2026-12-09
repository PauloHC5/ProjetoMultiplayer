using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Coloque no mesmo objeto de um ScrollRect: quando o foco (gamepad/teclado) vai para um
/// item da lista que está fora da área visível, a lista rola até ele.
/// </summary>
[RequireComponent(typeof(ScrollRect))]
public class UIScrollToSelected : MonoBehaviour
{
    [Tooltip("Espaço extra (em pixels) deixado entre o item e a borda da área visível.")]
    [SerializeField] private float padding = 10f;

    private ScrollRect _scrollRect;
    private GameObject _lastSelected;

    private void Awake()
    {
        _scrollRect = GetComponent<ScrollRect>();
    }

    private void LateUpdate()
    {
        if (!UIFocusKeeper.NavigationMode || EventSystem.current == null || _scrollRect.content == null) return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == _lastSelected) return;
        _lastSelected = selected;

        if (selected == null || !selected.transform.IsChildOf(_scrollRect.content)) return;

        var viewport = _scrollRect.viewport != null ? _scrollRect.viewport : (RectTransform)_scrollRect.transform;
        Bounds item = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
        Rect view = viewport.rect;

        Vector2 offset = Vector2.zero;

        if (_scrollRect.vertical)
        {
            if (item.max.y + padding > view.yMax) offset.y = item.max.y + padding - view.yMax;
            else if (item.min.y - padding < view.yMin) offset.y = item.min.y - padding - view.yMin;
        }

        if (_scrollRect.horizontal)
        {
            if (item.max.x + padding > view.xMax) offset.x = item.max.x + padding - view.xMax;
            else if (item.min.x - padding < view.xMin) offset.x = item.min.x - padding - view.xMin;
        }

        if (offset == Vector2.zero) return;

        _scrollRect.StopMovement();
        _scrollRect.content.anchoredPosition -= offset;
    }
}
