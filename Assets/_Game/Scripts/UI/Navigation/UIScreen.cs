using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Marca um painel/janela como uma "tela" navegável por gamepad/teclado.
///
/// Não precisa chamar nada por código: a tela entra na pilha (UIScreenStack) quando o
/// GameObject é ativado e sai quando é desativado. Funciona com SetActive, com eventos do
/// Inspector e com o UIPanelScaleAnimator (se houver um no mesmo objeto, a tela já sai
/// da pilha no começo da animação de esconder).
///
/// O foco em si é aplicado pelo UIFocusKeeper: com gamepad a tela já abre com o botão
/// selecionado; com mouse/toque nada fica destacado, e no teclado o primeiro
/// direcional seleciona o botão.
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

    /// <summary>True se esta é a tela do topo (a que tem o foco e recebe o Voltar).</summary>
    public bool IsTop => UIScreenStack.Top == this;

    /// <summary>True quando a tela acabou de virar topo e ainda não recebeu o foco.</summary>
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

    // Saindo da tela: não faz sentido continuar navegando nela durante a animação.
    private void OnPanelBeginHide() => UIScreenStack.Remove(this);

    // Show() chamado no meio de um Hide (o objeto continua ativo, então OnEnable não roda).
    private void OnPanelBeginShow() => UIScreenStack.Push(this);

    /// <summary>Ação de voltar: aperta o Back Button (se houver) ou dispara o onBack.</summary>
    public void Back()
    {
        if (backButton != null)
        {
            if (backButton.IsActive() && backButton.IsInteractable() && EventSystem.current != null)
            {
                // Submit em vez de onClick.Invoke(): também toca a animação do UIButtonScaleAnimator.
                ExecuteEvents.Execute(backButton.gameObject, new BaseEventData(EventSystem.current),
                    ExecuteEvents.submitHandler);
            }
            return;
        }

        onBack?.Invoke();
    }

    /// <summary>Pede para o UIFocusKeeper aplicar o foco desta tela de novo.</summary>
    public void RequestFocus() => FocusRequested = true;

    public bool Contains(GameObject go) => go != null && go.transform.IsChildOf(transform);

    internal void Remember(GameObject selected)
    {
        if (rememberSelection) _lastSelected = selected;
    }

    internal void ResetMemory() => _lastSelected = null;

    /// <summary>Qual objeto deve receber o foco agora.</summary>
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
            if (selectable is Scrollbar) continue; // barra de rolagem não é um bom foco inicial
            if (UINavigationUtility.IsSelectable(selectable.gameObject)) return selectable.gameObject;
        }

        return null;
    }
}
