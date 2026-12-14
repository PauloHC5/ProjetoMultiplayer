using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Arranges the Status Bar UI according to the screen aspect ratio:
/// - "normal" screens (16:10, 16:9...): Horizontal Layout Group (as configured in the scene);
/// - ultrawide screens (21:9): Vertical Layout Group, panels stacked in a column.
///
/// Unity doesn't allow Horizontal and Vertical Layout Groups on the same object ([DisallowMultipleComponent] on
/// LayoutGroup), so this component swaps one for the other at runtime. The vertical one copies the settings of the
/// scene's horizontal one (padding, alignment, child control); only the spacing is its own.
/// The position (RectTransform) doesn't change: the column grows from the same corner as the horizontal bar.
/// If there's a ContentSizeFitter, in vertical mode it also starts fitting the height.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class StatusBarLayoutSwitcher : MonoBehaviour
{
    [Tooltip("A partir desta proporção (largura / altura) a barra vira vertical. 16:9 = 1.78, 20:9 = 2.22, 21:9 = 2.33.")]
    [SerializeField, Min(1f)] private float verticalAspectThreshold = 2.2f;

    [Tooltip("Espaço entre os painéis no modo vertical.")]
    [SerializeField] private float verticalSpacing = 0f;

    private RectTransform _rectTransform;
    private ContentSizeFitter _sizeFitter;
    private LayoutGroup _currentGroup;

    // Horizontal settings, copied from the scene in Awake.
    private RectOffset _padding;
    private TextAnchor _childAlignment;
    private float _horizontalSpacing;
    private bool _controlWidth, _controlHeight, _expandWidth, _expandHeight, _scaleWidth, _scaleHeight, _reverse;
    private ContentSizeFitter.FitMode _fitterVerticalFit;

    private bool? _isVertical;
    private int _lastScreenWidth, _lastScreenHeight;

    public bool IsVertical => _isVertical == true;

    private RectDimensionsChangeNotifier _canvasNotifier;

    // Awake runs even with the component disabled (the GameObject just needs to be active), and this script has
    // no Update: it can keep "enabled" off without losing anything.
    private void Awake()
    {
        _rectTransform = (RectTransform)transform;
        _sizeFitter = GetComponent<ContentSizeFitter>();
        if (_sizeFitter != null) _fitterVerticalFit = _sizeFitter.verticalFit;

        CaptureHorizontalSetup();
        Refresh();
        ListenToCanvasResize();
    }

    private void OnDestroy()
    {
        if (_canvasNotifier != null)
            _canvasNotifier.DimensionsChanged -= Refresh;
    }

    /// <summary>
    /// The screen can change size while the game is running (window, Editor Game view, monitor switch).
    /// Instead of checking every frame, it listens to the root Canvas, which only changes size when the screen does.
    /// </summary>
    private void ListenToCanvasResize()
    {
        var canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null) return;

        var root = canvas.rootCanvas.gameObject;
        if (!root.TryGetComponent(out _canvasNotifier))
            _canvasNotifier = root.AddComponent<RectDimensionsChangeNotifier>();

        _canvasNotifier.DimensionsChanged += Refresh;
    }

    private void CaptureHorizontalSetup()
    {
        var horizontal = GetComponent<HorizontalLayoutGroup>();
        if (horizontal == null)
        {
            _padding = new RectOffset();
            _childAlignment = TextAnchor.UpperLeft;
            return;
        }

        _currentGroup = horizontal;
        _padding = new RectOffset(horizontal.padding.left, horizontal.padding.right, horizontal.padding.top, horizontal.padding.bottom);
        _childAlignment = horizontal.childAlignment;
        _horizontalSpacing = horizontal.spacing;
        _controlWidth = horizontal.childControlWidth;
        _controlHeight = horizontal.childControlHeight;
        _expandWidth = horizontal.childForceExpandWidth;
        _expandHeight = horizontal.childForceExpandHeight;
        _scaleWidth = horizontal.childScaleWidth;
        _scaleHeight = horizontal.childScaleHeight;
        _reverse = horizontal.reverseArrangement;
    }

    private void Refresh()
    {
        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
        if (_lastScreenHeight <= 0) return;

        bool vertical = (float)_lastScreenWidth / _lastScreenHeight >= verticalAspectThreshold;
        if (_isVertical == vertical) return;
        _isVertical = vertical;

        if (vertical)
        {
            var group = ReplaceGroup<VerticalLayoutGroup>();
            ApplyCommonSettings(group);
            group.spacing = verticalSpacing;

            // The column must grow downwards as players join.
            if (_sizeFitter != null) _sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        else
        {
            var group = ReplaceGroup<HorizontalLayoutGroup>();
            ApplyCommonSettings(group);
            group.spacing = _horizontalSpacing;

            if (_sizeFitter != null) _sizeFitter.verticalFit = _fitterVerticalFit;
        }

        LayoutRebuilder.MarkLayoutForRebuild(_rectTransform);
    }

    private void ApplyCommonSettings(HorizontalOrVerticalLayoutGroup group)
    {
        group.padding = new RectOffset(_padding.left, _padding.right, _padding.top, _padding.bottom);
        group.childAlignment = _childAlignment;
        group.childControlWidth = _controlWidth;
        group.childControlHeight = _controlHeight;
        group.childForceExpandWidth = _expandWidth;
        group.childForceExpandHeight = _expandHeight;
        group.childScaleWidth = _scaleWidth;
        group.childScaleHeight = _scaleHeight;
        group.reverseArrangement = _reverse;
    }

    /// <summary>Removes the current layout group (if it's the other type) and returns one of the requested type.</summary>
    private T ReplaceGroup<T>() where T : LayoutGroup
    {
        if (_currentGroup is T same) return same;

        if (_currentGroup == null) _currentGroup = GetComponent<LayoutGroup>();
        if (_currentGroup != null && !(_currentGroup is T))
        {
            // DestroyImmediate: regular Destroy only removes at the end of the frame and the AddComponent below would fail.
            DestroyImmediate(_currentGroup);
            _currentGroup = null;
        }

        var group = GetComponent<T>();
        if (group == null) group = gameObject.AddComponent<T>();
        _currentGroup = group;
        return group;
    }
}
