using System;
using System.Collections;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Button scale animation. Reacts to mouse/touch (hover and click) and also to
/// gamepad/keyboard navigation: grows when the button is selected (only in the UIFocusKeeper's
/// navigation mode) and plays the click animation on Submit (A / Enter).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIButtonScaleAnimator : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
    IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler, ISubmitHandler
{
    [Serializable]
    private enum ButtonOnClickAction
    {
        None,
        ShrinkButton,
        Pulse
    }
    
    [Header("Scale")]
    [SerializeField] private Vector3 normalScale = Vector3.one;
    [SerializeField] private Vector3 hoverScale = new Vector3(1.15f, 1.15f, 1f);

    [Header("Animation")]
    [SerializeField] private ButtonOnClickAction onClickAction = ButtonOnClickAction.ShrinkButton;
    [ShowIf("onClickAction", ButtonOnClickAction.Pulse)]
    [SerializeField] private Vector3 pulseScale = new Vector3(1.2f, 1.2f, 1f);
    [SerializeField] private float hoverDuration = 0.15f;
    [SerializeField] private float clickDuration = 0.2f;
    [SerializeField] private AnimationCurve curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private bool ignoreTimeScale = true;
    
    [Header("Pressed")]
    [Tooltip("Mantém o botão no Pressed Scale enquanto o mouse/dedo estiver pressionado sobre ele.")]
    [ShowIf("onClickAction", ButtonOnClickAction.Pulse)]
    [SerializeField] private bool usePressedScale = false;
    [ShowIf("usePressedScale")]
    [SerializeField] private Vector3 pressedScale = new Vector3(0.9f, 0.9f, 1f);
    [ShowIf("usePressedScale")]
    [SerializeField] private float pressDuration = 0.08f;
    
    [Header("Scale on Enable")]
    [SerializeField] private bool scaleUpOnEnable = true;
    [SerializeField] private float scaleUpDuration = 0.3f;

    [Header("Events")]
    
    [Tooltip("Invoked when the pointer enters the button or it gets selected by gamepad/keyboard.")]
    public UnityEvent onPointerEnter;
    
    [Tooltip("Invoked when the scale down to zero finishes.")]
    public UnityEvent onClickAnimationFinished;
    
    [Tooltip("Invoked when the scale up to normal scale starts.")]
    public UnityEvent onScaleUpStarted;
    
    [Tooltip("Invoked when the scale up to normal scale finishes.")]
    public UnityEvent onScaleUpFinished;

    private RectTransform _rectTransform;
    private Coroutine _currentRoutine;
    private bool _clicked;
    private bool _hovered;
    private bool _selected;
    private bool _pressed;
    private Selectable _selectable;

    private bool Interactable => _selectable == null || _selectable.IsInteractable();

    // Highlighted = mouse over it OR selected by navigation (gamepad/keyboard).
    private bool Highlighted => _hovered || (_selected && UIFocusKeeper.NavigationMode);

    // Pressed with the pointer still over it (dragging out visually "releases" it).
    private bool Pressed => usePressedScale && _pressed && _hovered;

    private Vector3 RestingScale
    {
        get
        {
            if (!Interactable) return normalScale;
            if (Pressed) return pressedScale;
            return Highlighted ? hoverScale : normalScale;
        }
    }

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        TryGetComponent(out _selectable);
    }

    private void OnEnable()
    {
        _clicked = false;
        _hovered = false;
        _selected = false;
        _pressed = false;
        _rectTransform.localScale = scaleUpOnEnable ? Vector3.zero : normalScale;
        
        if(scaleUpOnEnable)
        {
            onScaleUpStarted?.Invoke();
            ScaleTo(normalScale, scaleUpDuration, () => onScaleUpFinished?.Invoke());
        }
    }

    private void OnDisable()
    {
        _currentRoutine = null;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
        if (_clicked || !Interactable) return;
        RefreshHighlight();
        onPointerEnter?.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        _pressed = true;
        // On touch there's no hover before the touch, so make sure of the state here.
        _hovered = true;
        if (_clicked || !Interactable || !usePressedScale) return;
        ScaleTo(pressedScale, pressDuration);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        _pressed = false;
        if (_clicked) return;
        // If released over the button, OnPointerClick comes right after and plays the Pulse/Shrink.
        RefreshHighlight();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
        if (_clicked) return;
        RefreshHighlight();
    }

    public void OnSelect(BaseEventData eventData)
    {
        _selected = true;
        if (_clicked || !Interactable || !UIFocusKeeper.NavigationMode) return;
        ScaleTo(hoverScale, hoverDuration);

        // Don't repeat the sfx when the focus just "bounced" back to this same button.
        if (UIFocusKeeper.ShouldPlaySelectFeedback(gameObject))
            onPointerEnter?.Invoke();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        _selected = false;
        if (_clicked) return;
        RefreshHighlight();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        PlayClickAnimation();
    }

    // A (gamepad) / Enter (keyboard) on the selected button = click.
    public void OnSubmit(BaseEventData eventData)
    {
        PlayClickAnimation();
    }

    private void RefreshHighlight()
    {
        ScaleTo(RestingScale, Pressed ? pressDuration : hoverDuration);
    }

    private void PlayClickAnimation()
    {
        if (_clicked || !gameObject.activeInHierarchy) return;

        switch (onClickAction)
        {
            case ButtonOnClickAction.ShrinkButton:
                ShrinkButton();
                break;
            case ButtonOnClickAction.Pulse:
                if(!Interactable) return;
                // Stop any press/hover animation that may still be running.
                if (_currentRoutine != null) StopCoroutine(_currentRoutine);
                _currentRoutine = StartCoroutine(PulseAnimation());
                break;
        }
    }

    /// <summary>Resets the button to its normal scale (e.g. when reopening a menu).</summary>
    public void ResetButton()
    {
        _clicked = false;
        RefreshHighlight();
    }
    
    public void ShrinkButton()
    {
        _clicked = true;
        ScaleTo(Vector3.zero, clickDuration, onClickAnimationFinished.Invoke);
    }

    private void ScaleTo(Vector3 target, float duration, System.Action onComplete = null)
    {
        if(!gameObject.activeInHierarchy) return;
        
        if (_currentRoutine != null) StopCoroutine(_currentRoutine);
        _currentRoutine = StartCoroutine(ScaleRoutine(target, duration, onComplete));
    }

    private IEnumerator ScaleRoutine(Vector3 target, float duration, System.Action onComplete)
    {
        Vector3 start = _rectTransform.localScale;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _rectTransform.localScale = Vector3.LerpUnclamped(start, target, curve.Evaluate(t));
            yield return null;
        }

        _rectTransform.localScale = target;
        _currentRoutine = null;
        onComplete?.Invoke();
    }
    
    private IEnumerator PulseAnimation()
    {
        _clicked = true;
        float halfDuration = clickDuration / 2f;

        // Scale up (starting from the current scale, e.g. pressed)
        yield return ScaleRoutine(pulseScale, halfDuration, null);

        // Return to the resting scale (hover if still highlighted, otherwise normal).
        // Doesn't use the initial scale because it could be the pressed one.
        yield return ScaleRoutine(RestingScale, halfDuration, null);

        _clicked = false;
        _currentRoutine = null;

        // The state may have changed during the pulse (e.g. mouse left or pressed again).
        if (_rectTransform.localScale != RestingScale) RefreshHighlight();
    }
}