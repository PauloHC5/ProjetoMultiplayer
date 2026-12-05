using System;
using UnityEngine;
using UnityEngine.InputSystem;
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

        public InputDeviceType CurrentDevice { get; private set; }

        public event Action<InputDeviceType> OnDeviceChanged;

        private IDisposable _anyButtonListener;

        private void Awake()
        {
            Local = this;
            CurrentDevice = GuessInitialDevice();
        }

        private void OnEnable()
        {
            _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPressed);
        }

        private void OnDisable()
        {
            _anyButtonListener?.Dispose();
            _anyButtonListener = null;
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
                    SetDevice(device.native ? InputDeviceType.Gamepad : InputDeviceType.Touch);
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
            if (CurrentDevice == deviceType) return;

            CurrentDevice = deviceType;
            OnDeviceChanged?.Invoke(deviceType);
        }

        private static InputDeviceType GuessInitialDevice()
        {
            if (Application.isMobilePlatform || (Touchscreen.current != null && Keyboard.current == null))
            {
                return InputDeviceType.Touch;
            }

            return InputDeviceType.KeyboardMouse;
        }

        private static bool IsTouchSimulationActive()
        {
            return TouchSimulation.instance != null && TouchSimulation.instance.enabled;
        }
    }
}
