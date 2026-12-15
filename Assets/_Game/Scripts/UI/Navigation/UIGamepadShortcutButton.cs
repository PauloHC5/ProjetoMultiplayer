using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>
/// Gamepad shortcut for a button that focus navigation can't reach (e.g. the Credits button,
/// which lives outside the modal menu screens). Pressing the chosen controller button "presses"
/// this Button the same way Submit does (plays the UIButtonScaleAnimator animation and fires OnClick).
///
/// Ignored while a screen with higher priority is on top (e.g. the Credits screen itself is open),
/// and on the frame the button gets enabled, so the press that revealed it doesn't also click it.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIGamepadShortcutButton : MonoBehaviour
{
    [Tooltip("Botão do controle que aciona este botão.")]
    [SerializeField] private GamepadButton gamepadButton = GamepadButton.Select;

    [Tooltip("O atalho só funciona se a tela do topo (UIScreenStack) tiver prioridade menor ou igual a esta.")]
    [SerializeField] private int maxTopScreenPriority = 0;

    private Button _button;
    private int _enabledFrame = -1;

    private void Awake()
    {
        _button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        _enabledFrame = Time.frameCount;
    }

    private void Update()
    {
        if (Time.frameCount == _enabledFrame) return;
        if (!_button.IsActive() || !_button.IsInteractable()) return;

        UIScreen top = UIScreenStack.Top;
        if (top != null && top.Priority > maxTopScreenPriority) return;

        if (!WasPressedThisFrame()) return;

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        ExecuteEvents.Execute(gameObject, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
    }

    private bool WasPressedThisFrame()
    {
        foreach (Gamepad gamepad in Gamepad.all)
        {
            // Virtual gamepads (On-Screen Controls) don't count.
            if (!gamepad.native) continue;

            if (gamepad[gamepadButton].wasPressedThisFrame) return true;
        }

        return false;
    }
}
