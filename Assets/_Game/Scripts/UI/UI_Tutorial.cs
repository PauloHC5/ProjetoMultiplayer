using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;

/// <summary>
/// Janela de tutorial. Troca a animação (e os ícones de controle) conforme o input
/// que o jogador está usando: Teclado/Mouse, Xbox, PlayStation ou Touch.
/// O tipo de input vem do InputDeviceTracker do jogador local.
/// </summary>
public class UI_Tutorial : MonoBehaviour
{
    // Os valores batem com o parâmetro int "InputType" do Movement Tutorial Animator.
    private enum TutorialInput
    {
        KeyboardMouse = 0,
        Xbox = 1,
        PlayStation = 2,
        Touch = 3
    }

    [Header("References")]
    public GameObject tutorialWindow;
    [Tooltip("Animator com o 'Movement Tutorial Animator'. Se vazio, procura dentro da janela.")]
    [SerializeField] private Animator tutorialAnimator;
    
    [Header("Tutorial Texts")]
    [SerializeField] private TextMeshProUGUI movementTutorialText;
    [SerializeField] private TextMeshProUGUI shootingTutorialText;
    
    [Header("Keyboard/Mouse")]
    [TextArea(3, 10)]
    [SerializeField] private string movementTutorialKeyboardMouse = "Use WASD or Arrow Keys to move.";
    [TextArea(3, 10)]
    [SerializeField] private string shootingTutorialKeyboardMouse = "Press Space or LMB to shoot.";
    
    [Header("Xbox")]
    [TextArea(3, 10)]
    [SerializeField] private string movementTutorialXbox = "Use Left Stick to move.";
    
    [TextArea(3, 10)]
    [SerializeField] private string shootingTutorialXbox = "Press A or RT to shoot.";
    
    [Header("PlayStation")]
    [TextArea(3, 10)]
    [SerializeField] private string movementTutorialPlayStation = "Use Left Stick to move.";
    [TextArea(3, 10)]
    [SerializeField] private string shootingTutorialPlayStation = "Press X or R2 to shoot.";
    
    [Header("Touch")]
    [TextArea(3, 10)]
    [SerializeField] private string movementTutorialTouch = "Use the virtual joystick to move.";
    [TextArea(3, 10)]
    [SerializeField] private string shootingTutorialTouch = "Tap the fire button to shoot.";
    
    private readonly int _inputTypeParameter = Animator.StringToHash("InputType");

    private InputDeviceTracker _tracker;
    private TutorialInput _currentInput;
    private bool _hasAppliedInput;

    private void Awake()
    {
        _currentInput = GuessInput();

        // O InputDeviceTracker fica no PlayerController, que pode nascer depois do tutorial.
        // (Evento estático em vez de Update: este componente fica desabilitado na cena.)
        InputDeviceTracker.OnLocalTrackerReady += BindTracker;
        if (InputDeviceTracker.Local != null) BindTracker(InputDeviceTracker.Local);

        if(GameManager.AlreadyShownTutorial)
        {
            HideTutorial();
        }
        else
        {
            ShowTutorial();
            GameManager.AlreadyShownTutorial = true;
        }
    }

    private void OnDestroy()
    {
        InputDeviceTracker.OnLocalTrackerReady -= BindTracker;
        if (_tracker != null) _tracker.OnDeviceChanged -= OnDeviceChanged;
    }

    // O tutorial é reaberto pelo menu de pause (UI_PauseMenu).
    public void ShowTutorial()
    {
        tutorialWindow.gameObject.SetActive(true);

        // Reaplica sempre ao abrir: o Animator volta para o estado padrão quando é reativado.
        ApplyInput(_currentInput, force: true);
    }

    public void HideTutorial()
    {
        tutorialWindow.gameObject.SetActive(false);
    }

    private void BindTracker(InputDeviceTracker tracker)
    {
        if (tracker == null || tracker == _tracker) return;

        if (_tracker != null) _tracker.OnDeviceChanged -= OnDeviceChanged;

        _tracker = tracker;
        _tracker.OnDeviceChanged += OnDeviceChanged;
        ApplyInput(FromTracker(_tracker));
    }

    private void OnDeviceChanged(InputDeviceType _)
    {
        ApplyInput(FromTracker(_tracker));
    }

    private void ApplyInput(TutorialInput input, bool force = false)
    {
        if (!force && _hasAppliedInput && input == _currentInput) return;

        _currentInput = input;

        // Só dá pra trocar o estado com a janela ativa; ao abrir ela reaplica (ShowTutorial).
        if (tutorialWindow == null || !tutorialWindow.activeInHierarchy) return;

        _hasAppliedInput = true;

        // As transições (Any State -> estado de cada input) ficam no Animator Controller.
        if (tutorialAnimator != null && tutorialAnimator.isActiveAndEnabled)
            tutorialAnimator.SetInteger(_inputTypeParameter, (int)input);
    }

    private TutorialInput FromTracker(InputDeviceTracker tracker)
    {
        switch (tracker.CurrentDevice)
        {
            case InputDeviceType.Touch:
                movementTutorialText.text = movementTutorialTouch;
                shootingTutorialText.text = shootingTutorialTouch;
                return TutorialInput.Touch;
            case InputDeviceType.Gamepad:
                return CheckGamepadType(tracker);
            default:
                return TutorialInput.KeyboardMouse;
        }
    }
    
    private TutorialInput CheckGamepadType(InputDeviceTracker tracker)
    {
        if (tracker.CurrentDevice != InputDeviceType.Gamepad) return TutorialInput.KeyboardMouse;

        TutorialInput input = tracker.CurrentGamepadStyle == GamepadStyle.PlayStation
            ? TutorialInput.PlayStation
            : TutorialInput.Xbox;

        movementTutorialText.text = input == TutorialInput.PlayStation
            ? movementTutorialPlayStation
            : movementTutorialXbox;

        shootingTutorialText.text = input == TutorialInput.PlayStation
            ? shootingTutorialPlayStation
            : shootingTutorialXbox;
        
        return input;
    }

    private static TutorialInput GuessInput()
    {
        // Antes do jogador local existir: mesmo palpite do tracker (controle conectado,
        // celular ou teclado), sem precisar esperar um botão ser apertado.
        InputDeviceType device = InputDeviceTracker.GuessCurrentDevice(out GamepadStyle style);
        return device switch
        {
            InputDeviceType.Touch => TutorialInput.Touch,
            InputDeviceType.Gamepad => style == GamepadStyle.PlayStation ? TutorialInput.PlayStation : TutorialInput.Xbox,
            _ => TutorialInput.KeyboardMouse
        };
    }
}
