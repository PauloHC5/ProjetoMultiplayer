using AYellowpaper.SerializedCollections;
using UnityEngine;

/// <summary>
/// Keyboard keys that have an icon in the keyboard sprite sheet.
/// The numeric values are fixed so as not to mess up what's already saved in scenes/prefabs
/// (new keys must get new values, never reuse/renumber existing ones).
/// </summary>
public enum KeyboardIcon
{
    [InspectorName("Letters/A")] A = 0,
    [InspectorName("Letters/B")] B = 1,
    [InspectorName("Letters/C")] C = 2,
    [InspectorName("Letters/D")] D = 3,
    [InspectorName("Letters/E")] E = 4,
    [InspectorName("Letters/F")] F = 5,
    [InspectorName("Letters/G")] G = 6,
    [InspectorName("Letters/H")] H = 7,
    [InspectorName("Letters/I")] I = 8,
    [InspectorName("Letters/J")] J = 9,
    [InspectorName("Letters/K")] K = 10,
    [InspectorName("Letters/L")] L = 11,
    [InspectorName("Letters/M")] M = 12,
    [InspectorName("Letters/N")] N = 13,
    [InspectorName("Letters/O")] O = 14,
    [InspectorName("Letters/P")] P = 15,
    [InspectorName("Letters/Q")] Q = 16,
    [InspectorName("Letters/R")] R = 17,
    [InspectorName("Letters/S")] S = 18,
    [InspectorName("Letters/T")] T = 19,
    [InspectorName("Letters/U")] U = 20,
    [InspectorName("Letters/V")] V = 21,
    [InspectorName("Letters/W")] W = 22,
    [InspectorName("Letters/X")] X = 23,
    [InspectorName("Letters/Y")] Y = 24,
    [InspectorName("Letters/Z")] Z = 25,

    [InspectorName("Special/Enter")] Enter = 100,
    [InspectorName("Special/Esc")] Escape = 101,
}

/// <summary>
/// "Keyboard key -> sprite" table. Configured only once; every UIKeyboardButtonIcon uses the
/// default asset (Resources/UI/Keyboard Icon Set) if no other one is set on the component.
/// </summary>
[CreateAssetMenu(fileName = "Keyboard Icon Set", menuName = "UI/Keyboard Icon Set")]
public class KeyboardIconSet : ScriptableObject
{
    public const string DefaultResourcePath = "UI/Keyboard Icon Set";

    [SerializeField] private SerializedDictionary<KeyboardIcon, Sprite> icons = new SerializedDictionary<KeyboardIcon, Sprite>();

    private static KeyboardIconSet _default;

    /// <summary>Default asset at Resources/UI/Keyboard Icon Set.</summary>
    public static KeyboardIconSet Default
    {
        get
        {
            if (_default == null) _default = Resources.Load<KeyboardIconSet>(DefaultResourcePath);
            return _default;
        }
    }

    /// <summary>Key sprite, or null if the key has no sprite in the table.</summary>
    public Sprite GetSprite(KeyboardIcon icon) => icons.TryGetValue(icon, out Sprite sprite) ? sprite : null;
}
