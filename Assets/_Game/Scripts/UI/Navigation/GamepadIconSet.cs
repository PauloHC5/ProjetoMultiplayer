using _Game.Scripts.SpaceInvaders;
using AYellowpaper.SerializedCollections;
using UnityEngine;

/// <summary>
/// Botões do controle pela POSIÇÃO (padrão do Input System), não pela letra:
/// "South" é o A no Xbox e o ✕ no PlayStation. Assim o mesmo valor funciona nos dois controles.
/// Os valores numéricos são fixos para não bagunçar o que já foi salvo em cenas/prefabs.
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
/// Tabela "botão do controle -> sprite" para cada estilo de controle (Xbox e PlayStation).
/// Configurada uma vez só; todos os UIGamepadButtonIcon usam o asset padrão
/// (Resources/UI/Gamepad Icon Set) se nenhum outro for definido no componente.
/// </summary>
[CreateAssetMenu(fileName = "Gamepad Icon Set", menuName = "UI/Gamepad Icon Set")]
public class GamepadIconSet : ScriptableObject
{
    public const string DefaultResourcePath = "UI/Gamepad Icon Set";

    [SerializeField] private SerializedDictionary<GamepadIcon, Sprite> xboxIcons = new SerializedDictionary<GamepadIcon, Sprite>();
    [SerializeField] private SerializedDictionary<GamepadIcon, Sprite> playStationIcons = new SerializedDictionary<GamepadIcon, Sprite>();

    private static GamepadIconSet _default;

    /// <summary>Asset padrão em Resources/UI/Gamepad Icon Set.</summary>
    public static GamepadIconSet Default
    {
        get
        {
            if (_default == null) _default = Resources.Load<GamepadIconSet>(DefaultResourcePath);
            return _default;
        }
    }

    /// <summary>Sprite do botão no estilo pedido. Se faltar no PlayStation, usa o do Xbox.</summary>
    public Sprite GetSprite(GamepadIcon icon, GamepadStyle style)
    {
        if (style == GamepadStyle.PlayStation && playStationIcons.TryGetValue(icon, out Sprite psSprite) && psSprite != null)
            return psSprite;

        return xboxIcons.TryGetValue(icon, out Sprite xboxSprite) ? xboxSprite : null;
    }
}
