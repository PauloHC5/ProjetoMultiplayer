using System;
using System.Collections;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Animação de escala dos botões. Reage ao mouse/toque (hover e clique) e também à
/// navegação por gamepad/teclado: cresce quando o botão é selecionado (só no modo
/// navegação do UIFocusKeeper) e toca a animação de clique no Submit (A / Enter).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIButtonScaleAnimator : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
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
    private Selectable _selectable;

    private bool Interactable => _selectable == null || _selectable.IsInteractable();

    // Destacado = mouse em cima OU selecionado pela navegação (gamepad/teclado).
    private bool Highlighted => _hovered || (_selected && UIFocusKeeper.NavigationMode);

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
        ScaleTo(hoverScale, hoverDuration);
        onPointerEnter?.Invoke();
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

        // Não repete o sfx quando o foco só "quicou" de volta para este mesmo botão.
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

    // A (gamepad) / Enter (teclado) no botão selecionado = clique.
    public void OnSubmit(BaseEventData eventData)
    {
        PlayClickAnimation();
    }

    private void RefreshHighlight()
    {
        ScaleTo(Highlighted && Interactable ? hoverScale : normalScale, hoverDuration);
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
        Vector3 originalScale = _rectTransform.localScale;
        Vector3 targetScale = pulseScale;
        float halfDuration = clickDuration / 2f;

        // Scale up
        yield return ScaleRoutine(targetScale, halfDuration, null);
        
        // Scale back down
        yield return ScaleRoutine(originalScale, halfDuration, () =>
        {
            _clicked = false; // Reset clicked state after pulse animation
        });

        // Continua destacado se ainda estiver selecionado/com o mouse em cima.
        if (Highlighted) ScaleTo(hoverScale, hoverDuration);
    }
}