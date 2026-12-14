using System;
using _Game.Scripts.SpaceInvaders;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Keeps track of the UI focus (EventSystem.currentSelectedGameObject) so navigation never "gets stuck".
///
/// Navigation mode (gamepad, or keyboard after using a directional key):
///  - there's always an item selected on the top screen; if the focus is lost (click on empty space,
///    button disabled/destroyed, room disappeared from the list...), it goes back to the screen;
///  - on modal screens the focus never leaves the screen.
/// Pointer mode (mouse or touch):
///  - nothing stays selected (only text fields), so no button stays highlighted "stuck"
///    and Space/Enter don't press a previously clicked button.
/// With no screen open (gameplay), the selection is cleared and the component is disabled
/// (enabled = false, no per-frame cost). The UIScreenStack is what turns it on/off.
///
/// Lives on the GameManager prefab (persistent) and applies to every scene.
/// </summary>
[DefaultExecutionOrder(100)]
public class UIFocusKeeper : MonoBehaviour
{
    /// <summary>True when the player is navigating with gamepad/keyboard (the focus is visible).</summary>
    public static bool NavigationMode { get; private set; }

    public static event Action<bool> OnNavigationModeChanged;

    [Tooltip("Quanto o mouse precisa se mover (pixels por frame) para sair do modo navegação.")]
    [SerializeField] private float mouseMoveThreshold = 3f;

    private static UIFocusKeeper _instance;

    // Last object that received the selection feedback (hover sfx etc.).
    private static GameObject _lastFeedbackTarget;

    /// <summary>
    /// Tells whether an object just selected through navigation should play the feedback (sfx).
    /// Avoids repeating the sound when the focus "escapes" a modal screen (e.g. a screen with a single button)
    /// and LateUpdate returns it to the same button in the same frame.
    /// </summary>
    public static bool ShouldPlaySelectFeedback(GameObject go)
    {
        UIScreen top = UIScreenStack.Top;

        // Focus left the modal screen: it will be returned this frame, so it doesn't count as a selection.
        if (top != null && top.IsModal && !top.Contains(go)) return false;

        // Came back to the same item that was already highlighted.
        if (go == _lastFeedbackTarget) return false;

        _lastFeedbackTarget = go;
        return true;
    }

    private void Awake()
    {
        // Only one instance runs (the GameManager is persistent; duplicate copies are destroyed).
        if (_instance != null && _instance != this)
        {
            enabled = false;
            return;
        }

        _instance = this;
        enabled = UIScreenStack.Count > 0;
    }

    /// <summary>Called by the UIScreenStack: enabled when the first screen opens, disabled when the last one closes.</summary>
    internal static void SetRunning(bool running)
    {
        if (_instance == null || _instance.enabled == running) return;

        _instance.enabled = running;

        if (running)
        {
            // Gamepad opens the screen with the focus already visible; keyboard waits for the first directional input.
            var tracker = InputDeviceTracker.Local;
            SetNavigationMode(tracker != null && tracker.CurrentDevice == InputDeviceType.Gamepad);
        }
        else
        {
            // Back to gameplay: nothing selected (otherwise A/Space would press a menu button).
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

    // LateUpdate: runs after the EventSystem processes the frame's input, so a
    // directional input that "wakes up" navigation doesn't move the focus twice.
    private void LateUpdate()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        // Typing in a text field (e.g. chat): WASD/arrows are text, not navigation, and the focus
        // must not be returned to the top screen (e.g. the Start Wave button, which is modal).
        if (UINavigationUtility.IsEditingText()) return;

        SetNavigationMode(ComputeNavigationMode());

        GameObject selected = eventSystem.currentSelectedGameObject;
        UIScreen top = UIScreenStack.Top;

        // Mouse/touch: nothing selected other than text fields.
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
