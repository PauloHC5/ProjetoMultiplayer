using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Funções de apoio usadas pelas peças de navegação (UIScreen, UIScreenStack, UIFocusKeeper).
/// As actions de UI (Navigate, Cancel...) vêm do InputSystemUIInputModule do EventSystem da cena,
/// então a navegação usa exatamente os mesmos bindings que o uGUI já usa.
/// </summary>
public static class UINavigationUtility
{
    public static InputSystemUIInputModule CurrentModule =>
        EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;

    /// <summary>Action "Cancel" do mapa de UI (B / Círculo no gamepad, Esc no teclado).</summary>
    public static InputAction CancelAction
    {
        get
        {
            var module = CurrentModule;
            return module != null && module.cancel != null ? module.cancel.action : null;
        }
    }

    /// <summary>Action "Navigate" do mapa de UI (analógico, D-pad, setas, WASD).</summary>
    public static InputAction NavigateAction
    {
        get
        {
            var module = CurrentModule;
            return module != null && module.move != null ? module.move.action : null;
        }
    }

    /// <summary>True se o objeto pode receber foco agora: ativo, com Selectable habilitado e interagível.</summary>
    public static bool IsSelectable(GameObject go)
    {
        if (go == null || !go.activeInHierarchy) return false;
        return go.TryGetComponent(out Selectable selectable) && selectable.IsActive() && selectable.IsInteractable();
    }

    /// <summary>True para campos de texto (TMP ou legado).</summary>
    public static bool IsTextInput(GameObject go)
    {
        return go != null && (go.TryGetComponent(out TMP_InputField _) || go.TryGetComponent(out InputField _));
    }

    /// <summary>True enquanto o jogador está digitando em um campo de texto selecionado.</summary>
    public static bool IsEditingText()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return false;

        if (selected.TryGetComponent(out TMP_InputField tmp)) return tmp.isFocused;
        if (selected.TryGetComponent(out InputField legacy)) return legacy.isFocused;
        return false;
    }
}
