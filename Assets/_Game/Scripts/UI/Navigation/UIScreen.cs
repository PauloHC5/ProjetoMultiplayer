using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Marks a panel/window as a "screen" navigable by gamepad/keyboard.
///
/// No need to call anything from code: the screen enters the stack (UIScreenStack) when the
/// GameObject is activated and leaves when it's deactivated. Works with SetActive, with Inspector
/// events and with the UIPanelScaleAnimator (if there's one on the same object, the screen leaves
/// the stack at the start of the hide animation).
///
/// The focus itself is applied by the UIFocusKeeper: with a gamepad the screen opens with the button
/// already selected; with mouse/touch nothing is highlighted, and on keyboard the first
/// directional input selects the button.
/// </summary>
[DisallowMultipleComponent]
public class UIScreen : MonoBehaviour
{
    [Header("Focus")]
    [Tooltip("Candidatos ao foco inicial, em ordem de prioridade: vale o primeiro que estiver ativo e interagível.\n" +
             "Se o objeto não tiver um Selectable, usa o primeiro Selectable dentro dele (bom para listas dinâmicas).\n" +
             "Se nenhum servir, usa o primeiro Selectable da tela.")]
    [SerializeField] private GameObject[] firstSelected;

    [Tooltip("Modal: enquanto esta tela estiver no topo, o foco não consegue sair dela " +
             "(ex.: o analógico não 'escapa' para o botão de pause ou para o chat).")]
    [SerializeField] private bool modal = true;

    [Tooltip("Ao voltar para esta tela (ex.: fechando Options), o foco volta para o último item selecionado.")]
    [SerializeField] private bool rememberSelection = true;

    [Tooltip("Camada na pilha: uma tela nunca fica acima de outra com prioridade maior, mesmo abrindo depois.\n" +
             "Ex.: o tutorial (10) continua no topo se o botão Start Wave (0) aparecer enquanto ele está aberto.")]
    [SerializeField] private int priority = 0;

    [Header("Back (B / Círculo / Esc)")]
    [Tooltip("Botão 'apertado' quando o jogador volta (B/Esc). Toca a animação e dispara o OnClick dele.")]
    [SerializeField] private Button backButton;

    [Tooltip("Chamado ao voltar (B/Esc) quando não há Back Button.")]
    public UnityEvent onBack;

    public bool IsModal => modal;

    public int Priority => priority;

    /// <summary>True if this is the top screen (the one with focus that receives Back).</summary>
    public bool IsTop => UIScreenStack.Top == this;

    /// <summary>True when the screen just became the top one and hasn't received focus yet.</summary>
    internal bool FocusRequested { get; set; }

    private GameObject _lastSelected;
    private UIPanelScaleAnimator _panelAnimator;

    private void Awake()
    {
        if (TryGetComponent(out _panelAnimator))
        {
            _panelAnimator.beginHide.AddListener(OnPanelBeginHide);
            _panelAnimator.beginShow.AddListener(OnPanelBeginShow);
        }
    }

    private void OnEnable()
    {
        UIScreenStack.Push(this);
    }

    private void OnDisable()
    {
        UIScreenStack.Remove(this);
    }

    private void OnDestroy()
    {
        if (_panelAnimator != null)
        {
            _panelAnimator.beginHide.RemoveListener(OnPanelBeginHide);
            _panelAnimator.beginShow.RemoveListener(OnPanelBeginShow);
        }
    }

    // Leaving the screen: no point in continuing to navigate it during the animation.
    private void OnPanelBeginHide() => UIScreenStack.Remove(this);

    // Show() called in the middle of a Hide (the object stays active, so OnEnable doesn't run).
    private void OnPanelBeginShow() => UIScreenStack.Push(this);

    /// <summary>Back action: presses the Back Button (if any) or fires onBack.</summary>
    public void Back()
    {
        if (backButton != null)
        {
            if (backButton.IsActive() && backButton.IsInteractable() && EventSystem.current != null)
            {
                // Submit instead of onClick.Invoke(): also plays the UIButtonScaleAnimator animation.
                ExecuteEvents.Execute(backButton.gameObject, new BaseEventData(EventSystem.current),
                    ExecuteEvents.submitHandler);
            }
            return;
        }

        onBack?.Invoke();
    }

    /// <summary>Asks the UIFocusKeeper to apply this screen's focus again.</summary>
    public void RequestFocus() => FocusRequested = true;

    public bool Contains(GameObject go) => go != null && go.transform.IsChildOf(transform);

    internal void Remember(GameObject selected)
    {
        if (rememberSelection) _lastSelected = selected;
    }

    internal void ResetMemory() => _lastSelected = null;

    /// <summary>Which object should receive the focus now.</summary>
    public GameObject GetFocusTarget()
    {
        if (rememberSelection && UINavigationUtility.IsSelectable(_lastSelected) && Contains(_lastSelected))
            return _lastSelected;

        if (firstSelected != null)
        {
            foreach (var candidate in firstSelected)
            {
                var target = FindSelectableIn(candidate);
                if (target != null) return target;
            }
        }

        return FindSelectableIn(gameObject);
    }

    private static GameObject FindSelectableIn(GameObject root)
    {
        if (root == null || !root.activeInHierarchy) return null;

        foreach (var selectable in root.GetComponentsInChildren<Selectable>())
        {
            if (selectable is Scrollbar) continue; // a scrollbar isn't a good initial focus
            if (UINavigationUtility.IsSelectable(selectable.gameObject)) return selectable.gameObject;
        }

        return null;
    }
}
