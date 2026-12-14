using _Game.Scripts;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Icon of a keyboard key (e.g. putting an "Esc" on the Back button).
/// Keyboard counterpart of UIGamepadButtonIcon.
///
/// - Pick the key in the enum (Icon); the sprite comes from the KeyboardIconSet.
/// - With a gamepad or touch the icon hides (the Image is disabled).
///
/// Doesn't run anything per frame: only reacts to InputDeviceTracker device changes.
/// To use it: drag the "Keyboard Button Icon" prefab as a child of the button, or add
/// this component to any object with an Image. It can sit next to a Gamepad Button Icon
/// in the same spot: only one of them is visible at a time.
/// </summary>
[RequireComponent(typeof(Image))]
[ExecuteAlways]
public class UIKeyboardButtonIcon : MonoBehaviour
{
    [Tooltip("Tecla do teclado mostrada.")]
    [SerializeField] private KeyboardIcon icon = KeyboardIcon.Enter;

    [Tooltip("Tabela de sprites. Vazio = usa o asset padrão (Resources/UI/Keyboard Icon Set).")]
    [SerializeField] private KeyboardIconSet iconSet;

    [Tooltip("Esconde o ícone quando o jogador não está usando teclado/mouse.")]
    [SerializeField] private bool hideWhenNotKeyboard = true;

    private Image _image;
    private InputDeviceTracker _tracker;

    public KeyboardIcon Icon
    {
        get => icon;
        set
        {
            icon = value;
            Refresh();
        }
    }

    private KeyboardIconSet IconSet => iconSet != null ? iconSet : KeyboardIconSet.Default;

    private Image Image => _image != null ? _image : _image = GetComponent<Image>();

    // Subscribed in Awake (and not in OnEnable) to keep receiving device changes
    // even if a parent is deactivated/reactivated.
    private void Awake()
    {
        if (!Application.isPlaying) return;

        _tracker = InputDeviceTracker.Local;
        if (_tracker != null) _tracker.OnDeviceChanged += OnDeviceChanged;
    }

    private void OnDestroy()
    {
        if (_tracker != null) _tracker.OnDeviceChanged -= OnDeviceChanged;
    }

    private void OnEnable()
    {
        ResetDepth();
        Refresh();
    }

    /// <summary>
    /// A UI icon shouldn't have Z (same fix as UIGamepadButtonIcon): on a "Screen Space - Camera"
    /// Canvas, a dragged-in prefab keeps a huge local Z and may end up past the camera's clipping plane.
    /// </summary>
    private void ResetDepth()
    {
        var rectTransform = (RectTransform)transform;
        Vector3 position = rectTransform.localPosition;
        if (Mathf.Approximately(position.z, 0f)) return;

        position.z = 0f;
        rectTransform.localPosition = position;

#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(rectTransform);
#endif
    }

    private void OnDeviceChanged(InputDeviceType _) => Refresh();

    /// <summary>Updates the sprite and visibility according to the current device.</summary>
    public void Refresh()
    {
        if (Image == null) return;

        var sprite = IconSet != null ? IconSet.GetSprite(icon) : null;
        if (sprite != null) Image.sprite = sprite;

        // In the Editor (outside Play Mode) always show the icon, so the UI can be built.
        if (!Application.isPlaying) return;

        InputDeviceType device = _tracker != null
            ? _tracker.CurrentDevice
            : InputDeviceTracker.GuessCurrentDevice(out _);

        bool isKeyboard = device == InputDeviceType.KeyboardMouse;
        Image.enabled = isKeyboard || !hideWhenNotKeyboard;
    }

#if UNITY_EDITOR
    // When the component is added, hook up the default asset and preserve the sprite's aspect ratio.
    private void Reset()
    {
        iconSet = KeyboardIconSet.Default;
        Image.preserveAspect = true;
        Refresh();
    }

    // Changing the enum in the Inspector shows the new sprite right away.
    private void OnValidate()
    {
        // delayCall: touching the Image inside OnValidate generates Unity warnings.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled) Refresh();
        };
    }
#endif
}
