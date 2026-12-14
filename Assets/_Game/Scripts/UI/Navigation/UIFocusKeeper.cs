using System;
using _Game.Scripts.SpaceInvaders;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Guarda o foco da UI (EventSystem.currentSelectedGameObject) para a navegação nunca "travar".
///
/// Modo navegação (gamepad, ou teclado depois de usar um direcional):
///  - sempre há um item selecionado na tela do topo; se o foco se perder (clique no vazio,
///    botão desativado/destruído, sala sumiu da lista...), ele volta para a tela;
///  - em telas modais o foco não sai da tela.
/// Modo ponteiro (mouse ou toque):
///  - nada fica selecionado (só campos de texto), para não ficar botão destacado "preso"
///    e para Espaço/Enter não apertarem um botão clicado antes.
/// Sem nenhuma tela aberta (gameplay), a seleção é limpa e o componente fica desligado
/// (enabled = false, sem custo por frame). Quem liga/desliga é o UIScreenStack.
///
/// Fica no prefab do GameManager (persistente) e vale para todas as cenas.
/// </summary>
[DefaultExecutionOrder(100)]
public class UIFocusKeeper : MonoBehaviour
{
    /// <summary>True quando o jogador está navegando por gamepad/teclado (o foco fica visível).</summary>
    public static bool NavigationMode { get; private set; }

    public static event Action<bool> OnNavigationModeChanged;

    [Tooltip("Quanto o mouse precisa se mover (pixels por frame) para sair do modo navegação.")]
    [SerializeField] private float mouseMoveThreshold = 3f;

    private static UIFocusKeeper _instance;

    // Último objeto que recebeu o feedback de seleção (sfx de hover etc.).
    private static GameObject _lastFeedbackTarget;

    /// <summary>
    /// Diz se um objeto que acabou de ser selecionado pela navegação deve tocar o feedback (sfx).
    /// Evita repetir o som quando o foco "escapa" de uma tela modal (ex.: tela com um único botão)
    /// e o LateUpdate o devolve para o mesmo botão no mesmo frame.
    /// </summary>
    public static bool ShouldPlaySelectFeedback(GameObject go)
    {
        UIScreen top = UIScreenStack.Top;

        // Foco saiu da tela modal: vai ser devolvido neste frame, então não conta como seleção.
        if (top != null && top.IsModal && !top.Contains(go)) return false;

        // Voltou para o mesmo item que já estava destacado.
        if (go == _lastFeedbackTarget) return false;

        _lastFeedbackTarget = go;
        return true;
    }

    private void Awake()
    {
        // Só uma instância roda (o GameManager é persistente; cópias duplicadas são destruídas).
        if (_instance != null && _instance != this)
        {
            enabled = false;
            return;
        }

        _instance = this;
        enabled = UIScreenStack.Count > 0;
    }

    /// <summary>Chamado pelo UIScreenStack: liga quando a primeira tela abre, desliga quando a última fecha.</summary>
    internal static void SetRunning(bool running)
    {
        if (_instance == null || _instance.enabled == running) return;

        _instance.enabled = running;

        if (running)
        {
            // Gamepad já abre a tela com o foco visível; teclado espera o primeiro direcional.
            var tracker = InputDeviceTracker.Local;
            SetNavigationMode(tracker != null && tracker.CurrentDevice == InputDeviceType.Gamepad);
        }
        else
        {
            // Voltando ao gameplay: nada selecionado (senão A/Espaço apertariam um botão do menu).
            ClearSelection();
        }
    }

    private static void ClearSelection()
    {
        _lastFeedbackTarget = null;

        var eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        var selected = eventSystem.currentSelectedGameObject;
        if (selected != null && !UINavigationUtility.IsTextInput(selected))
            eventSystem.SetSelectedGameObject(null);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _lastFeedbackTarget = null;
        NavigationMode = false;
        OnNavigationModeChanged = null;
    }

    // LateUpdate: roda depois do EventSystem processar o input do frame, então um
    // direcional que "acorda" a navegação não move o foco duas vezes.
    private void LateUpdate()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        // Digitando num campo de texto (ex.: chat): WASD/setas são texto, não navegação, e o foco
        // não pode ser devolvido para a tela do topo (ex.: o botão Start Wave, que é modal).
        if (UINavigationUtility.IsEditingText()) return;

        SetNavigationMode(ComputeNavigationMode());

        GameObject selected = eventSystem.currentSelectedGameObject;
        UIScreen top = UIScreenStack.Top;

        // Mouse/toque: nada selecionado além de campos de texto.
        if (top == null || !NavigationMode)
        {
            ClearSelection();
            return;
        }

        bool selectionIsValid = UINavigationUtility.IsSelectable(selected) &&
                                (!top.IsModal || top.Contains(selected));

        if (!selectionIsValid || top.FocusRequested)
        {
            top.FocusRequested = false;

            GameObject target = top.GetFocusTarget();
            if (target != null && target != selected)
                eventSystem.SetSelectedGameObject(target);

            selected = target;
        }

        if (selected != null && top.Contains(selected))
            top.Remember(selected);
    }

    private bool ComputeNavigationMode()
    {
        var tracker = InputDeviceTracker.Local;
        var device = tracker != null ? tracker.CurrentDevice : InputDeviceType.KeyboardMouse;

        switch (device)
        {
            case InputDeviceType.Gamepad:
                return true;

            case InputDeviceType.Touch:
                return false;

            default:
                bool mode = NavigationMode;

                var navigate = UINavigationUtility.NavigateAction;
                if (navigate != null && navigate.WasPerformedThisFrame()) mode = true;
                if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) mode = true;

                var mouse = Mouse.current;
                if (mouse != null && mouse.enabled &&
                    (mouse.delta.ReadValue().sqrMagnitude > mouseMoveThreshold * mouseMoveThreshold ||
                     mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                {
                    mode = false;
                }

                return mode;
        }
    }

    private static void SetNavigationMode(bool value)
    {
        if (NavigationMode == value) return;

        NavigationMode = value;
        OnNavigationModeChanged?.Invoke(value);
    }
}
