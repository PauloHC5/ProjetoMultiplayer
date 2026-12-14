using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts
{
    public enum InputDeviceType
    {
        KeyboardMouse,
        Gamepad,
        Touch
    }

    /// <summary>Physical controller style, to show the right icons (A/B/X/Y or ✕/○/□/△).</summary>
    public enum GamepadStyle
    {
        Xbox,
        PlayStation
    }

    /// <summary>
    /// Detects which kind of device the local player is using and notifies whoever
    /// wants to adapt the interface (virtual gamepad, tutorial, UI navigation...).
    /// Lives on the GameManager prefab (persistent), so it exists in every scene.
    ///
    /// Why not just use PlayerInput.currentControlScheme?
    /// The On-Screen Stick/Button work by creating a VIRTUAL Gamepad. When the player
    /// touches the on-screen stick, PlayerInput's Auto-Switch changes the scheme to "Gamepad",
    /// and the touch UI would disappear right when it's needed. Here, virtual gamepads
    /// (device.native == false) are treated as Touch, so touch mode is kept.
    /// </summary>
    public class InputDeviceTracker : MonoBehaviour
    {
        public static InputDeviceTracker Local { get; private set; }

        /// <summary>Fired when the tracker comes into existence (it's born with the GameManager, before the first scene).</summary>
        public static event Action<InputDeviceTracker> OnLocalTrackerReady;

        public InputDeviceType CurrentDevice { get; private set; }

        /// <summary>Last physical gamepad style used (Xbox by default / generic controllers).</summary>
        public GamepadStyle CurrentGamepadStyle { get; private set; } = GamepadStyle.Xbox;

        /// <summary>
        /// Fired when the device type changes OR, with a gamepad, when switching
        /// between an Xbox and a PlayStation controller.
        /// </summary>
        public event Action<InputDeviceType> OnDeviceChanged;

        private IDisposable _anyButtonListener;

        private void Awake()
        {
            // Duplicate copy of the GameManager (e.g. the instance placed in the MenuScene), which is going to be destroyed.
            if (Local != null && Local != this)
            {
                enabled = false;
                return;
            }

            Local = this;
            CurrentDevice = GuessCurrentDevice(out GamepadStyle style);
            CurrentGamepadStyle = style;

            OnLocalTrackerReady?.Invoke(this);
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
        /// Controller connected -> immediately starts showing the gamepad UI (without waiting for a button).
        /// Controller in use disconnected -> falls back to another controller, touch or keyboard.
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

        private void LateUpdate()
        {
            // Redundancy for touch: guarantees detection even if the
            // "any button" event doesn't arrive for the Touchscreen on this platform.
            var touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
            {
                SetDevice(InputDeviceType.Touch);
            }

            // Moving the mouse (not only clicking) brings back keyboard/mouse mode after using a gamepad,
            // so the hidden cursor reappears as soon as the player reaches for the mouse.
            var mouse = Mouse.current;
            if (CurrentDevice == InputDeviceType.Gamepad && mouse != null && !IsTouchSimulationActive() &&
                mouse.delta.ReadValue().sqrMagnitude > MouseMoveThresholdSqr)
            {
                SetDevice(InputDeviceType.KeyboardMouse);
            }
        }

        /// <summary>Minimum mouse movement in one frame (pixels², ~3px) to count as "using the mouse"; ignores jitter.</summary>
        private const float MouseMoveThresholdSqr = 9f;

        private void OnAnyButtonPressed(InputControl control)
        {
            var device = control.device;

            switch (device)
            {
                case Touchscreen:
                    SetDevice(InputDeviceType.Touch);
                    break;

                case Gamepad:
                    // Virtual gamepad = created by the On-Screen Controls -> still counts as touch.
                    if (device.native)
                        SetDevice(InputDeviceType.Gamepad, GetGamepadStyle(device));
                    else
                        SetDevice(InputDeviceType.Touch);
                    break;

                case Mouse:
                    // With "Simulate Touch Input From Mouse" on, the mouse becomes touch;
                    // ignoring the click avoids flip-flopping between the two modes.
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
            OnDeviceChanged?.Invoke(deviceType);
        }

        /// <summary>
        /// DualShock 4 / DualSense are recognized by the Input System layout (DualShockGamepad).
        /// As a fallback (e.g. WebGL, where the controller shows up as a generic gamepad), it also checks
        /// the name/manufacturer reported by the device. Everything else (XInput, Switch, generic) = Xbox.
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
        /// Device guess WITHOUT needing input: physical controller connected -> Gamepad
        /// (already with the Xbox/PlayStation style); phone/tablet -> Touch; otherwise Keyboard/Mouse.
        /// Used on startup and by whoever needs to decide the UI before the local player exists.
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

            // UnityEngine.Device.Application respects the Editor's Device Simulator.
            if (UnityEngine.Device.Application.isMobilePlatform ||
                (Touchscreen.current != null && Keyboard.current == null))
            {
                return InputDeviceType.Touch;
            }

            return InputDeviceType.KeyboardMouse;
        }

        private static Gamepad FindNativeGamepad(InputDevice ignore)
        {
            // Prioritizes the last gamepad used; virtual gamepads (On-Screen Controls) don't count.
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
