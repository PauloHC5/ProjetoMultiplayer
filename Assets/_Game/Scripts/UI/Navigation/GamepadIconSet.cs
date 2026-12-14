using _Game.Scripts.SpaceInvaders;
using AYellowpaper.SerializedCollections;
using UnityEngine;

/// <summary>
/// Controller buttons by POSITION (Input System convention), not by letter:
/// "South" is A on Xbox and ✕ on PlayStation. That way the same value works on both controllers.
/// The numeric values are fixed so as not to mess up what's already saved in scenes/prefabs.
/// </summary>
public enum GamepadIcon
{
    [InspectorName("Face/South  (A / Cross)")] ButtonSouth = 0,
    [InspectorName("Face/East  (B / Circle)")] ButtonEast = 1,
    [InspectorName("Face/West  (X / Square)")] ButtonWest = 2,
    [InspectorName("Face/North  (Y / Triangle)")] ButtonNorth = 3,

    [InspectorName("Shoulders/LB - L1")] LeftShoulder = 10,
    [InspectorName("Shoulders/RB - R1")] RightShoulder = 11,
    [InspectorName("Shoulders/LT - L2")] LeftTrigger = 12,
    [InspectorName("Shoulders/RT - R2")] RightTrigger = 13,

    [InspectorName("System/Select  (View / Share)")] Select = 20,
    [InspectorName("System/Start  (Menu / Options)")] Start = 21,
    [InspectorName("System/Home  (Xbox / PS)")] Home = 22,

    [InspectorName("D-Pad/D-Pad")] Dpad = 30,
    [InspectorName("D-Pad/Up")] DpadUp = 31,
    [InspectorName("D-Pad/Down")] DpadDown = 32,
    [InspectorName("D-Pad/Left")] DpadLeft = 33,
    [InspectorName("D-Pad/Right")] DpadRight = 34,

    [InspectorName("Left Stick/Left Stick")] LeftStick = 40,
    [InspectorName("Left Stick/Up")] LeftStickUp = 41,
    [InspectorName("Left Stick/Down")] LeftStickDown = 42,
    [InspectorName("Left Stick/Left")] LeftStickLeft = 43,
    [InspectorName("Left Stick/Right")] LeftStickRight = 44,
    [InspectorName("Left Stick/Press  (L3)")] LeftStickPress = 45,

    [InspectorName("Right Stick/Right Stick")] RightStick = 50,
    [InspectorName("Right Stick/Up")] RightStickUp = 51,
    [InspectorName("Right Stick/Down")] RightStickDown = 52,
    [InspectorName("Right Stick/Left")] RightStickLeft = 53,
    [InspectorName("Right Stick/Right")] RightStickRight = 54,
    [InspectorName("Right Stick/Press  (R3)")] RightStickPress = 55,
}

/// <summary>
/// "Controller button -> sprite" table for each controller style (Xbox and PlayStation).
/// Configured only once; every UIGamepadButtonIcon uses the default asset
/// (Resources/UI/Gamepad Icon Set) if no other one is set on the component.
/// </summary>
[CreateAssetMenu(fileName = "Gamepad Icon Set", menuName = "UI/Gamepad Icon Set")]
public class GamepadIconSet : ScriptableObject
{
    public const string DefaultResourcePath = "UI/Gamepad Icon Set";

    [SerializeField] private SerializedDictionary<GamepadIcon, Sprite> xboxIcons = new SerializedDictionary<GamepadIcon, Sprite>();
    [SerializeField] private SerializedDictionary<GamepadIcon, Sprite> playStationIcons = new SerializedDictionary<GamepadIcon, Sprite>();

    private static GamepadIconSet _default;

    /// <summary>Default asset at Resources/UI/Gamepad Icon Set.</summary>
    public static GamepadIconSet Default
    {
        get
        {
            if (_default == null) _default = Resources.Load<GamepadIconSet>(DefaultResourcePath);
            return _default;
        }
    }

    /// <summary>Button sprite in the requested style. If missing for PlayStation, uses the Xbox one.</summary>
    public Sprite GetSprite(GamepadIcon icon, GamepadStyle style)
    {
        if (style == GamepadStyle.PlayStation && playStationIcons.TryGetValue(icon, out Sprite psSprite) && psSprite != null)
            return psSprite;

        return xboxIcons.TryGetValue(icon, out Sprite xboxSprite) ? xboxSprite : null;
    }
}
