using _Game.Scripts.SpaceInvaders;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ícone de um botão do controle (ex.: colocar um "B" no botão Voltar).
///
/// - Escolha o botão no enum (Icon); o sprite vem do GamepadIconSet.
/// - Troca sozinho entre os sprites de Xbox e PlayStation conforme o controle usado.
/// - Com teclado/mouse ou toque o ícone se esconde (a Image é desligada).
///
/// Não roda nada por frame: só reage às trocas de dispositivo do InputDeviceTracker.
/// Para usar: arraste o prefab "Gamepad Button Icon" como filho do botão, ou adicione
/// este componente em qualquer objeto com Image.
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

    // Inscrito no Awake (e não no OnEnable) para continuar recebendo as trocas de dispositivo
    // mesmo que um pai seja desativado/reativado.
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
    /// Ícone de UI não deve ter Z. Ao arrastar o prefab para dentro de um botão num Canvas
    /// "Screen Space - Camera", o Unity mantém a posição no mundo e grava um Z local enorme;
    /// quando o botão cresce (hover/select), esse Z cresce junto e o ícone passa do plano de
    /// corte da câmera, sumindo. Zerar aqui evita o problema em qualquer lugar onde o ícone for usado.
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

    /// <summary>Atualiza sprite e visibilidade conforme o controle atual.</summary>
    public void Refresh()
    {
        if (Image == null) return;

        // No Editor (fora do Play Mode) mostra sempre o ícone de Xbox, para dar pra montar a UI.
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
    // Ao adicionar o componente, já liga o asset padrão e preserva a proporção do sprite.
    private void Reset()
    {
        iconSet = GamepadIconSet.Default;
        Image.preserveAspect = true;
        Refresh();
    }

    // Trocar o enum no Inspector já mostra o sprite novo.
    private void OnValidate()
    {
        // delayCall: mexer na Image dentro do OnValidate gera avisos do Unity.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled) Refresh();
        };
    }
#endif
}
