using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;

/// <summary>
/// Gamepad-friendly text field (there's no virtual keyboard on PC).
/// With a gamepad and an empty field, fills in a default text ("Agente1234") and confirms the
/// field (fires OnEndEdit), so the confirm button shows up right away and the player just presses A.
/// With keyboard/touch the field stays empty and works as before.
/// </summary>
[RequireComponent(typeof(TMP_InputField))]
public class UIGamepadDefaultText : MonoBehaviour
{
    [Tooltip("Começo do texto padrão; o resto são 4 números aleatórios.")]
    [SerializeField] private string prefix = "Agente";

    [Tooltip("Tamanho máximo do texto gerado (0 = usa o Character Limit do campo).")]
    [SerializeField] private int maxLength = 0;

    private TMP_InputField _inputField;
    private InputDeviceTracker _tracker;

    private void Awake()
    {
        _inputField = GetComponent<TMP_InputField>();
    }

    private void OnEnable()
    {
        _tracker = InputDeviceTracker.Local;
        if (_tracker != null) _tracker.OnDeviceChanged += OnDeviceChanged;

        FillIfGamepad();
    }

    private void OnDisable()
    {
        if (_tracker != null) _tracker.OnDeviceChanged -= OnDeviceChanged;
        _tracker = null;
    }

    private void OnDeviceChanged(InputDeviceType _) => FillIfGamepad();

    /// <summary>
    /// To use instead of TMP_InputField.ActivateInputField in Inspector events:
    /// opens typing only with keyboard/touch. With a gamepad, activating the field would steal the focus
    /// from the confirm button.
    /// </summary>
    public void ActivateIfNotGamepad()
    {
        if (IsGamepad) return;
        _inputField.ActivateInputField();
    }

    private bool IsGamepad => _tracker != null && _tracker.CurrentDevice == InputDeviceType.Gamepad;

    private void FillIfGamepad()
    {
        if (!IsGamepad || !string.IsNullOrEmpty(_inputField.text)) return;

        string digits = Random.Range(1000, 10000).ToString();
        int limit = maxLength > 0 ? maxLength : _inputField.characterLimit;

        string start = prefix;
        if (limit > 0 && start.Length + digits.Length > limit)
            start = start.Substring(0, Mathf.Max(0, limit - digits.Length));

        string text = start + digits;

        // Without notifying OnValueChanged (which plays the typing sound);
        // OnEndEdit is what validates the text in the Login/Lobby scripts.
        _inputField.SetTextWithoutNotify(text);
        _inputField.onEndEdit.Invoke(text);
    }
}
