using System.Collections.Generic;
using _Game.Scripts;
using PixeLadder.EasyTransition;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum CursorType
{
    Default,
    Hover,
    Pressed,
    Interact,
    Crosshair,
    Wait,
    Forbidden,
    Loading
}

/// <summary>
/// Custom hardware mouse cursor with the game's theme.
/// Created automatically before the first scene (no need to place it in any scene) and persists across scenes.
///
/// Automatic behaviour:
/// - Over an interactable UI element (Button, Toggle, Slider...): Hover; while the left button is held: Pressed.
/// - Over a non-interactable UI element: Forbidden.
/// - During a scene transition: Wait.
/// - Anywhere else: Default.
///
/// Any script can force a cursor with <see cref="SetOverride"/> (e.g. Crosshair, Interact, Loading)
/// and give control back with <see cref="ClearOverride"/>.
///
/// Textures live in Assets/Resources/Cursors (texture type "Cursor", 48x48, cropped from
/// _Game/Sprites/UI/Mouse Cursor Sprites.png).
/// </summary>
public class CursorManager : MonoBehaviour
{
    private const string ResourcesFolder = "Cursors/Cursor_";

    // Hotspot (click point) of each texture, in pixels from the top-left corner.
    private static readonly Dictionary<CursorType, Vector2> Hotspots = new()
    {
        { CursorType.Default,   new Vector2(4, 2) },
        { CursorType.Hover,     new Vector2(4, 9) },
        { CursorType.Pressed,   new Vector2(4, 9) },
        { CursorType.Interact,  new Vector2(4, 2) },
        { CursorType.Crosshair, new Vector2(24, 24) },
        { CursorType.Wait,      new Vector2(4, 1) },
        { CursorType.Forbidden, new Vector2(4, 2) },
        { CursorType.Loading,   new Vector2(24, 24) },
    };

    public static CursorManager Instance { get; private set; }

    private readonly Dictionary<CursorType, Texture2D> _textures = new();
    private readonly List<RaycastResult> _raycastResults = new();
    private PointerEventData _pointerData;
    private EventSystem _pointerDataOwner;

    private CursorType? _override;
    private CursorType? _current;
    private SceneTransitioner _transitioner;
    private bool _hiddenDuringGameplay;
    private bool? _visible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        var go = new GameObject("[CursorManager]");
        DontDestroyOnLoad(go);
        go.AddComponent<CursorManager>();
    }

    /// <summary>
    /// True while a wave is being played: the cursor hides, but still shows up whenever a menu
    /// (any UIScreen), the pause or the chat is open. Reset automatically when a scene loads.
    /// </summary>
    public static void SetHiddenDuringGameplay(bool hidden)
    {
        if (Instance != null) Instance._hiddenDuringGameplay = hidden;
    }

    /// <summary>Forces a cursor until <see cref="ClearOverride"/> is called.</summary>
    public static void SetOverride(CursorType type)
    {
        if (Instance != null) Instance._override = type;
    }

    /// <summary>Returns to the automatic cursor (Default / Hover / Pressed / Forbidden / Wait).</summary>
    public static void ClearOverride()
    {
        if (Instance != null) Instance._override = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        foreach (CursorType type in System.Enum.GetValues(typeof(CursorType)))
        {
            var texture = Resources.Load<Texture2D>(ResourcesFolder + type);
            if (texture != null)
                _textures[type] = texture;
            else
                Debug.LogWarning($"[CursorManager] Cursor texture not found: Resources/{ResourcesFolder}{type}");
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(CursorType.Default);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Some platforms (WebGL, alt-tab on Windows) reset the cursor when focus comes back.
        if (!hasFocus) return;

        _current = null;
        _visible = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _transitioner = null;
        _pointerData = null;
        _hiddenDuringGameplay = false;
    }

    private void Update()
    {
        ApplyVisibility(ResolveVisibility());
        Apply(ResolveCursor());
    }

    /// <summary>
    /// The cursor is hidden while:
    /// - a physical gamepad is in use; or
    /// - a wave is being played (<see cref="SetHiddenDuringGameplay"/>) and no menu is open
    ///   (pause, options, tutorial, game over, continue, Start Wave button... = any UIScreen) nor the chat.
    /// </summary>
    private bool ResolveVisibility()
    {
        InputDeviceTracker tracker = InputDeviceTracker.Local;
        if (tracker != null && tracker.CurrentDevice == InputDeviceType.Gamepad) return false;

        if (!_hiddenDuringGameplay) return true;

        return UIScreenStack.Count > 0 || UI_PauseMenu.IsOpen || UI_Chat.IsOpen;
    }

    private void ApplyVisibility(bool visible)
    {
        if (_visible == visible) return;

        Cursor.visible = visible;
        _visible = visible;
    }

    private CursorType ResolveCursor()
    {
        if (_override.HasValue) return _override.Value;

        if (IsTransitioning()) return CursorType.Wait;

        Mouse mouse = Mouse.current;
        if (mouse == null) return CursorType.Default;

        Selectable selectable = GetSelectableUnderPointer(mouse.position.ReadValue());
        if (selectable == null) return CursorType.Default;

        if (!selectable.IsInteractable()) return CursorType.Forbidden;

        return mouse.leftButton.isPressed ? CursorType.Pressed : CursorType.Hover;
    }

    private bool IsTransitioning()
    {
        // Doesn't use SceneTransitioner.Instance on purpose: that getter instantiates the singleton if it doesn't exist.
        if (_transitioner == null)
            _transitioner = FindAnyObjectByType<SceneTransitioner>();

        return _transitioner != null && _transitioner.IsTransitioning;
    }

    private Selectable GetSelectableUnderPointer(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return null;

        if (_pointerData == null || _pointerDataOwner != eventSystem)
        {
            _pointerData = new PointerEventData(eventSystem);
            _pointerDataOwner = eventSystem;
        }

        _pointerData.position = screenPosition;
        _raycastResults.Clear();
        eventSystem.RaycastAll(_pointerData, _raycastResults);

        if (_raycastResults.Count == 0) return null;

        // Only the topmost element counts (a panel on top of a button blocks it).
        GameObject top = _raycastResults[0].gameObject;
        return top != null ? top.GetComponentInParent<Selectable>() : null;
    }

    private void Apply(CursorType type)
    {
        if (_current == type) return;

        if (!_textures.TryGetValue(type, out Texture2D texture))
        {
            if (type == CursorType.Default) return;
            type = CursorType.Default;
            if (_current == type || !_textures.TryGetValue(type, out texture)) return;
        }

        Cursor.SetCursor(texture, Hotspots[type], CursorMode.Auto);
        _current = type;
    }
}
