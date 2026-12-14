using _Game.Scripts.SpaceInvaders;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Icon of a controller button (e.g. putting a "B" on the Back button).
///
/// - Pick the button in the enum (Icon); the sprite comes from the GamepadIconSet.
/// - Switches automatically between the Xbox and PlayStation sprites depending on the controller used.
/// - With keyboard/mouse or touch the icon hides (the Image is disabled).
///
/// Doesn't run anything per frame: only reacts to InputDeviceTracker device changes.
/// To use it: drag the "Gamepad Button Icon" prefab as a child of the button, or add
/// this component to any object with an Image.
/// </summary>
[RequireComponent(typeof(Image))]
[ExecuteAlways]
public class UIGamepadButtonIcon : MonoBehaviour
{
    [Tooltip("Botão do controle mostrado (pela posição: South = A no Xbox e ✕ no PlayStation).")]
    [SerializeField] private GamepadIcon icon = GamepadIcon.ButtonSouth;

    [Tooltip("Tabela de sprites. Vazio = usa o asset padrão (Resources/UI/Gamepad Icon Set).")]
    [SerializeField] private GamepadIconSet iconSet;

    [Tooltip("Esconde o ícone quando o jogador não está usando um gamepad.")]
    [SerializeField] private bool hideWhenNotGamepad = true;

    private Image _image;
    private InputDeviceTracker _tracker;

    public GamepadIcon Icon
    {
        get => icon;
        set
        {
            icon = value;
            Refresh();
        }
    }

    private GamepadIconSet IconSet => iconSet != null ? iconSet : GamepadIconSet.Default;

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
    /// A UI icon shouldn't have Z. When dragging the prefab into a button on a
    /// "Screen Space - Camera" Canvas, Unity keeps the world position and stores a huge local Z;
    /// when the button grows (hover/select), that Z grows with it and the icon goes past the camera's
    /// clipping plane and disappears. Zeroing it here avoids the problem wherever the icon is used.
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

    /// <summary>Updates the sprite and visibility according to the current controller.</summary>
    public void Refresh()
    {
        if (Image == null) return;

        // In the Editor (outside Play Mode) always show the Xbox icon, so the UI can be built.
        if (!Application.isPlaying)
        {
            var preview = IconSet != null ? IconSet.GetSprite(icon, GamepadStyle.Xbox) : null;
            if (preview != null) Image.sprite = preview;
            return;
        }

        InputDeviceType device;
        GamepadStyle style;

        if (_tracker != null)
        {
            device = _tracker.CurrentDevice;
            style = _tracker.CurrentGamepadStyle;
        }
        else
        {
            device = InputDeviceTracker.GuessCurrentDevice(out style);
        }

        bool isGamepad = device == InputDeviceType.Gamepad;
        Image.enabled = isGamepad || !hideWhenNotGamepad;

        var sprite = IconSet != null ? IconSet.GetSprite(icon, style) : null;
        if (sprite != null) Image.sprite = sprite;
    }

#if UNITY_EDITOR
    // When the component is added, hook up the default asset and preserve the sprite's aspect ratio.
    private void Reset()
    {
        iconSet = GamepadIconSet.Default;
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
