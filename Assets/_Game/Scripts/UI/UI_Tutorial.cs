using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;

/// <summary>
/// Tutorial window. Switches the animation (and the controller icons) according to the input
/// the player is using: Keyboard/Mouse, Xbox, PlayStation or Touch.
/// The input type comes from the local player's InputDeviceTracker.
/// </summary>
public class UI_Tutorial : MonoBehaviour
{
    // The values match the Movement Tutorial Animator's "InputType" int parameter.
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

        // The Animator lives on the tutorial panel, which is deactivated when closed. A reactivated
        // Animator resets its parameters to default (InputType = 0 = keyboard), so the input
        // must be reapplied every time the panel opens (including reopening from pause).
        if (tutorialAnimator != null && tutorialAnimator.TryGetComponent(out _tutorialPanel))
            _tutorialPanel.beginShow.AddListener(ReapplyInput);

        // The InputDeviceTracker is global (GameManager); the event covers the case where it doesn't exist yet.
        // (Event instead of Update: this component stays disabled in the scene.)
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

    // The tutorial is reopened by the pause menu (UI_PauseMenu).
    public void ShowTutorial()
    {
        tutorialWindow.gameObject.SetActive(true);

        // Always reapply on open: the Animator returns to its default state when reactivated.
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

        // The state can only be changed with the Animator active. If it isn't yet (panel closed),
        // DON'T mark it as applied: the panel reapplies on open (beginShow -> ReapplyInput).
        if (tutorialWindow == null || !tutorialWindow.activeInHierarchy) return;
        if (tutorialAnimator == null || !tutorialAnimator.isActiveAndEnabled) return;

        _hasAppliedInput = true;

        // The transitions (Any State -> each input's state) live in the Animator Controller.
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
        // Before the local player exists: same guess as the tracker (controller connected,
        // phone or keyboard), without waiting for a button press.
        InputDeviceType device = InputDeviceTracker.GuessCurrentDevice(out GamepadStyle style);
        return device switch
        {
            InputDeviceType.Touch => TutorialInput.Touch,
            InputDeviceType.Gamepad => style == GamepadStyle.PlayStation ? TutorialInput.PlayStation : TutorialInput.Xbox,
            _ => TutorialInput.KeyboardMouse
        };
    }
}
