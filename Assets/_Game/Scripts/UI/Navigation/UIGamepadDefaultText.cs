using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;

/// <summary>
/// Campo de texto amigável para gamepad (não existe teclado virtual no PC).
/// Com gamepad e o campo vazio, preenche um texto padrão ("Agente1234") e confirma o
/// campo (dispara o OnEndEdit), assim o botão de confirmar já aparece e o jogador só aperta A.
/// Com teclado/toque o campo continua vazio e funciona como antes.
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
    /// Para usar no lugar de TMP_InputField.ActivateInputField em eventos do Inspector:
    /// abre a digitação só com teclado/toque. Com gamepad, ativar o campo roubaria o foco
    /// do botão de confirmar.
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

        // Sem notificar o OnValueChanged (que toca o som de digitação);
        // o OnEndEdit é quem valida o texto nos scripts de Login/Lobby.
        _inputField.SetTextWithoutNotify(text);
        _inputField.onEndEdit.Invoke(text);
    }
}
