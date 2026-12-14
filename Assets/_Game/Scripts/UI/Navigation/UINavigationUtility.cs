using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Helper functions used by the navigation pieces (UIScreen, UIScreenStack, UIFocusKeeper).
/// The UI actions (Navigate, Cancel...) come from the scene EventSystem's InputSystemUIInputModule,
/// so navigation uses exactly the same bindings uGUI already uses.
/// </summary>
public static class UINavigationUtility
{
    public static InputSystemUIInputModule CurrentModule =>
        EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;

    /// <summary>"Cancel" action of the UI map (B / Circle on gamepad, Esc on keyboard).</summary>
    public static InputAction CancelAction
    {
        get
        {
            var module = CurrentModule;
            return module != null && module.cancel != null ? module.cancel.action : null;
        }
    }

    /// <summary>"Navigate" action of the UI map (analog stick, D-pad, arrows, WASD).</summary>
    public static InputAction NavigateAction
    {
        get
        {
            var module = CurrentModule;
            return module != null && module.move != null ? module.move.action : null;
        }
    }

    /// <summary>True if the object can receive focus now: active, with an enabled and interactable Selectable.</summary>
    public static bool IsSelectable(GameObject go)
    {
        if (go == null || !go.activeInHierarchy) return false;
        return go.TryGetComponent(out Selectable selectable) && selectable.IsActive() && selectable.IsInteractable();
    }

    /// <summary>True for text fields (TMP or legacy).</summary>
    public static bool IsTextInput(GameObject go)
    {
        return go != null && (go.TryGetComponent(out TMP_InputField _) || go.TryGetComponent(out InputField _));
    }

    /// <summary>True while the player is typing in a selected text field.</summary>
    public static bool IsEditingText()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return false;

        if (selected.TryGetComponent(out TMP_InputField tmp)) return tmp.isFocused;
        if (selected.TryGetComponent(out InputField legacy)) return legacy.isFocused;
        return false;
    }
}
