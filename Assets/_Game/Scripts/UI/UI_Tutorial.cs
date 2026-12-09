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
    private UIPanelScaleAnimator _tutorialPanel;

    private void Awake()
    {
        _currentInput = GuessInput();

        if (tutorialAnimator == null && tutorialWindow != null)
            tutorialAnimator = tutorialWindow.GetComponentInChildren<Animator>(true);

        // O Animator fica no painel do tutorial, que é desativado ao fechar. Um Animator
        // reativado volta os parâmetros ao padrão (InputType = 0 = teclado), então o input
        // precisa ser reaplicado toda vez que o painel abre (inclusive reabrindo pelo pause).
        if (tutorialAnimator != null && tutorialAnimator.TryGetComponent(out _tutorialPanel))
            _tutorialPanel.beginShow.AddListener(ReapplyInput);

        // O InputDeviceTracker é global (GameManager); o evento cobre o caso de ele ainda não existir.
        // (Evento em vez de Update: este componente fica desabilitado na cena.)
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
        if (_tutorialPanel != null) _tutorialPanel.beginShow.RemoveListener(ReapplyInput);
    }

    private void ReapplyInput()
    {
        ApplyInput(_tracker != null ? FromTracker(_tracker) : _currentInput, force: true);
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

        ApplyTexts(input);

        // Só dá pra trocar o estado com o Animator ativo. Se ainda não estiver (painel fechado),
        // NÃO marca como aplicado: o painel reaplica ao abrir (beginShow -> ReapplyInput).
        if (tutorialWindow == null || !tutorialWindow.activeInHierarchy) return;
        if (tutorialAnimator == null || !tutorialAnimator.isActiveAndEnabled) return;

        _hasAppliedInput = true;

        // As transições (Any State -> estado de cada input) ficam no Animator Controller.
        tutorialAnimator.SetInteger(_inputTypeParameter, (int)input);
    }

    private void ApplyTexts(TutorialInput input)
    {
        if (movementTutorialText == null || shootingTutorialText == null) return;

        switch (input)
        {
            case TutorialInput.Touch:
                movementTutorialText.text = movementTutorialTouch;
                shootingTutorialText.text = shootingTutorialTouch;
                break;
            case TutorialInput.Xbox:
                movementTutorialText.text = movementTutorialXbox;
                shootingTutorialText.text = shootingTutorialXbox;
                break;
            case TutorialInput.PlayStation:
                movementTutorialText.text = movementTutorialPlayStation;
                shootingTutorialText.text = shootingTutorialPlayStation;
                break;
            default:
                movementTutorialText.text = movementTutorialKeyboardMouse;
                shootingTutorialText.text = shootingTutorialKeyboardMouse;
                break;
        }
    }

    private TutorialInput FromTracker(InputDeviceTracker tracker)
    {
        switch (tracker.CurrentDevice)
        {
            case InputDeviceType.Touch:
                return TutorialInput.Touch;
            case InputDeviceType.Gamepad:
                return tracker.CurrentGamepadStyle == GamepadStyle.PlayStation
                    ? TutorialInput.PlayStation
                    : TutorialInput.Xbox;
            default:
                return TutorialInput.KeyboardMouse;
        }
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
