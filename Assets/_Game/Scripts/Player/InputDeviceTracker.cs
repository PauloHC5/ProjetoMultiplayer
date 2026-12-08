using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts.SpaceInvaders
{
    public enum InputDeviceType
    {
        KeyboardMouse,
        Gamepad,
        Touch
    }

    /// <summary>Estilo do controle físico, para mostrar os ícones certos (A/B/X/Y ou ✕/○/□/△).</summary>
    public enum GamepadStyle
    {
        Xbox,
        PlayStation
    }

    /// <summary>
    /// Detecta qual tipo de dispositivo o jogador local está usando e avisa quem
    /// quiser adaptar a interface (ex.: mostrar/esconder o virtual gamepad).
    ///
    /// Por que não usar só o PlayerInput.currentControlScheme?
    /// O On-Screen Stick/Button funcionam criando um Gamepad VIRTUAL. Quando o jogador
    /// toca no stick da tela, o Auto-Switch do PlayerInput troca o scheme para "Gamepad",
    /// e a UI de toque sumiria justamente na hora de usar. Aqui, gamepads virtuais
    /// (device.native == false) são tratados como Touch, então o modo toque se mantém.
    /// </summary>
    public class InputDeviceTracker : MonoBehaviour
    {
        public static InputDeviceTracker Local { get; private set; }

        /// <summary>Disparado quando o tracker do jogador local passa a existir (ele nasce com o PlayerController).</summary>
        public static event Action<InputDeviceTracker> OnLocalTrackerReady;

        public InputDeviceType CurrentDevice { get; private set; }

        /// <summary>Último estilo de gamepad físico usado (Xbox por padrão / controles genéricos).</summary>
        public GamepadStyle CurrentGamepadStyle { get; private set; } = GamepadStyle.Xbox;

        /// <summary>
        /// Disparado quando muda o tipo de dispositivo OU, com gamepad, quando troca
        /// entre um controle de Xbox e um de PlayStation.
        /// </summary>
        public event Action<InputDeviceType> OnDeviceChanged;

        [Tooltip("Virtual gamepad (On-Screen Stick/Buttons). Fica visível só quando o input é Touch.")]
        [SerializeField] private GameObject virtualGamepad;

        private IDisposable _anyButtonListener;

        private void Awake()
        {
            Local = this;
            CurrentDevice = GuessCurrentDevice(out GamepadStyle style);
            CurrentGamepadStyle = style;

            OnLocalTrackerReady?.Invoke(this);
        }

        private void Start()
        {
            RefreshVirtualGamepad();
        }

        private void OnEnable()
        {
            _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPressed);
            InputSystem.onDeviceChange += OnInputDeviceChange;
        }

        private void OnDisable()
        {
            _anyButtonListener?.Dispose();
            _anyButtonListener = null;
            InputSystem.onDeviceChange -= OnInputDeviceChange;
        }

        /// <summary>
        /// Controle conectado -> já passa a mostrar a UI de gamepad (sem esperar um botão).
        /// Controle em uso desconectado -> volta para outro controle, toque ou teclado.
        /// </summary>
        private void OnInputDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is not Gamepad || !device.native) return;

            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    SetDevice(InputDeviceType.Gamepad, GetGamepadStyle(device));
                    break;

                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    if (CurrentDevice != InputDeviceType.Gamepad) break;
                    InputDeviceType fallback = GuessCurrentDevice(out GamepadStyle style, ignore: device);
                    SetDevice(fallback, style);
                    break;
            }
        }

        private void OnDestroy()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        private void Update()
        {
            // Redundância para o toque: garante a detecção mesmo que o evento
            // de "any button" não chegue para o Touchscreen nesta plataforma.
            var touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
            {
                SetDevice(InputDeviceType.Touch);
            }
        }

        private void OnAnyButtonPressed(InputControl control)
        {
            var device = control.device;

            switch (device)
            {
                case Touchscreen:
                    SetDevice(InputDeviceType.Touch);
                    break;

                case Gamepad:
                    // Gamepad virtual = criado pelos On-Screen Controls -> continua sendo toque.
                    if (device.native)
                        SetDevice(InputDeviceType.Gamepad, GetGamepadStyle(device));
                    else
                        SetDevice(InputDeviceType.Touch);
                    break;

                case Mouse:
                    // Com "Simulate Touch Input From Mouse" ligado, o mouse vira toque;
                    // ignorar o clique evita ficar alternando entre os dois modos.
                    if (IsTouchSimulationActive()) break;
                    SetDevice(InputDeviceType.KeyboardMouse);
                    break;

                case Keyboard:
                    SetDevice(InputDeviceType.KeyboardMouse);
                    break;
            }
        }

        private void SetDevice(InputDeviceType deviceType)
        {
            SetDevice(deviceType, CurrentGamepadStyle);
        }

        private void SetDevice(InputDeviceType deviceType, GamepadStyle gamepadStyle)
        {
            if (CurrentDevice == deviceType && CurrentGamepadStyle == gamepadStyle) return;

            CurrentDevice = deviceType;
            CurrentGamepadStyle = gamepadStyle;
            RefreshVirtualGamepad();
            OnDeviceChanged?.Invoke(deviceType);
        }

        private void RefreshVirtualGamepad()
        {
            if (virtualGamepad == null) return;

            bool visible = CurrentDevice == InputDeviceType.Touch;
            if (virtualGamepad.activeSelf != visible)
                virtualGamepad.SetActive(visible);
        }

        /// <summary>
        /// DualShock 4 / DualSense são reconhecidos pelo layout do Input System (DualShockGamepad).
        /// Como reforço (ex.: WebGL, onde o controle chega como gamepad genérico), também olha
        /// o nome/fabricante reportado pelo dispositivo. Todo o resto (XInput, Switch, genéricos) = Xbox.
        /// </summary>
        public static GamepadStyle GetGamepadStyle(InputDevice device)
        {
            if (device is DualShockGamepad) return GamepadStyle.PlayStation;

            string info = $"{device.description.manufacturer} {device.description.product} {device.displayName}".ToLowerInvariant();
            if (info.Contains("sony") || info.Contains("playstation") || info.Contains("dualshock") ||
                info.Contains("dualsense") || info.Contains("wireless controller") || info.Contains("054c"))
            {
                return GamepadStyle.PlayStation;
            }

            return GamepadStyle.Xbox;
        }

        /// <summary>
        /// Palpite do dispositivo SEM precisar de input: controle físico conectado -> Gamepad
        /// (já com o estilo Xbox/PlayStation); celular/tablet -> Touch; senão Teclado/Mouse.
        /// Usado ao iniciar e por quem precisa decidir a UI antes do jogador local existir.
        /// </summary>
        public static InputDeviceType GuessCurrentDevice(out GamepadStyle style, InputDevice ignore = null)
        {
            style = GamepadStyle.Xbox;

            Gamepad gamepad = FindNativeGamepad(ignore);
            if (gamepad != null)
            {
                style = GetGamepadStyle(gamepad);
                return InputDeviceType.Gamepad;
            }

            // UnityEngine.Device.Application respeita o Device Simulator do Editor.
            if (UnityEngine.Device.Application.isMobilePlatform ||
                (Touchscreen.current != null && Keyboard.current == null))
            {
                return InputDeviceType.Touch;
            }

            return InputDeviceType.KeyboardMouse;
        }

        private static Gamepad FindNativeGamepad(InputDevice ignore)
        {
            // Prioriza o último gamepad usado; gamepads virtuais (On-Screen Controls) não contam.
            var current = Gamepad.current;
            if (current != null && current.native && current != ignore && current.added) return current;

            foreach (var gamepad in Gamepad.all)
            {
                if (gamepad.native && gamepad != ignore) return gamepad;
            }

            return null;
        }

        private static bool IsTouchSimulationActive()
        {
            return TouchSimulation.instance != null && TouchSimulation.instance.enabled;
        }
    }
}
