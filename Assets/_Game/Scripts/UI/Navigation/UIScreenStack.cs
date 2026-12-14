using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stack of open screens (UIScreen). The last one opened is the "top": it holds the focus
/// and receives Back (B / Circle / Esc).
///
/// Screens register themselves (OnEnable/OnDisable), so the stack reflects what's
/// on screen without any extra code in the menus. This component lives on the GameManager prefab
/// (persistent), just to read the Back button every frame.
///
/// Performance: with no screen open (gameplay) this component and the UIFocusKeeper stay
/// disabled (enabled = false). They turn themselves on when a screen opens.
/// </summary>
public class UIScreenStack : MonoBehaviour
{
    // If a screen opens right after another one closes, it's a switch between screens (e.g. closing
    // Options and going back to Pause). In that case the returning screen remembers the last button.
    // Opening "from scratch" (e.g. pausing again minutes later) it starts from the first button.
    private const float ReturnWindow = 0.5f;

    private static readonly List<UIScreen> Screens = new List<UIScreen>();
    private static float _lastRemovalTime = float.NegativeInfinity;
    private static int _backConsumedFrame = -1;

    /// <summary>Top screen (where the focus is) or null if no screen is open.</summary>
    public static UIScreen Top => Screens.Count > 0 ? Screens[Screens.Count - 1] : null;

    public static int Count => Screens.Count;

    /// <summary>Fired when the top screen changes (may be null).</summary>
    public static event Action<UIScreen> OnTopChanged;

    private static UIScreenStack _instance;

    private void Awake()
    {
        // Only one instance runs (the GameManager is persistent; duplicate copies are destroyed).
        if (_instance != null && _instance != this)
        {
            enabled = false;
            return;
        }

        _instance = this;
        RefreshRunning();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        Screens.Clear();
        _lastRemovalTime = float.NegativeInfinity;
        _backConsumedFrame = -1;
        OnTopChanged = null;
    }

    internal static void Push(UIScreen screen)
    {
        if (Top == screen) return;

        bool returning = Time.unscaledTime - _lastRemovalTime < ReturnWindow;
        if (!returning) screen.ResetMemory();

        Screens.Remove(screen);

        // Goes above every screen with lower or equal priority, but below the higher-priority ones.
        int index = Screens.Count;
        while (index > 0 && Screens[index - 1].Priority > screen.Priority) index--;
        Screens.Insert(index, screen);

        RefreshRunning();

        // Ended up under a more important screen: the focus stays where it is.
        if (Top != screen) return;

        screen.RequestFocus();
        OnTopChanged?.Invoke(screen);
    }

    internal static void Remove(UIScreen screen)
    {
        int index = Screens.IndexOf(screen);
        if (index < 0) return;

        bool wasTop = index == Screens.Count - 1;
        Screens.RemoveAt(index);
        _lastRemovalTime = Time.unscaledTime;
        RefreshRunning();

        if (!wasTop) return;

        Top?.RequestFocus();
        OnTopChanged?.Invoke(Top);
    }

    /// <summary>Enables the stack and the UIFocusKeeper only while some screen is open.</summary>
    private static void RefreshRunning()
    {
        bool running = Screens.Count > 0;

        if (_instance != null && _instance.enabled != running)
            _instance.enabled = running;

        UIFocusKeeper.SetRunning(running);
    }

    /// <summary>
    /// Ignores Back this frame. Use when the same button was already handled by another system
    /// (e.g. Esc is "Pause" in gameplay and "Cancel" in the UI; UI_PauseMenu calls this so the
    /// menu doesn't close and reopen in the same frame).
    /// </summary>
    public static void ConsumeBackThisFrame() => _backConsumedFrame = Time.frameCount;

    /// <summary>Runs Back on the top screen (same as pressing B / Esc).</summary>
    public static void Back() => Top?.Back();

    private void Update()
    {
        if (Top == null || _backConsumedFrame == Time.frameCount) return;

        var cancel = UINavigationUtility.CancelAction;
        if (cancel == null || !cancel.WasPressedThisFrame()) return;

        // Esc inside a text field only leaves the field.
        if (UINavigationUtility.IsEditingText()) return;

        Back();
    }
}
