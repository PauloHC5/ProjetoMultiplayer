using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts.SpaceInvaders
{
    /// <summary>
    /// Controls the character of ONE local player. Online there is only one; in local multiplayer (offline)
    /// there's one per player, each with its own paired devices.
    ///
    /// Device pairing (done here, and not by PlayerInput's Auto-Switch, because the Input System
    /// disables Auto-Switch when there is more than one PlayerInput, and because Auto-Switch would "steal" the controller
    /// of whoever is trying to join the match):
    /// - Main player (P1): keyboard, mouse, touchscreen, virtual gamepads (On-Screen Controls)
    ///   and at most ONE physical gamepad. While they play alone, the last physical gamepad used becomes theirs.
    /// - Extra players: only the gamepad they joined with.
    /// The bindings of all control schemes stay active (no binding mask): the pairing is what limits them.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerController : MonoBehaviour
    {
        /// <summary>
        /// Fired when a player presses Pause (Esc / Start / on-screen button). UI_PauseMenu listens to it.
        /// </summary>
        public static event Action<PlayerController> OnPausePressed;

        /// <summary>
        /// Fired when a player presses Chat (Select on the gamepad). UI_Chat listens to it.
        /// </summary>
        public static event Action<PlayerController> OnChatPressed;

        /// <summary>
        /// A player was left with NO usable device (e.g. an extra player's gamepad disconnected).
        /// UI_PauseMenu pauses the game on their behalf.
        /// </summary>
        public static event Action<PlayerController> OnAllDevicesLost;

        /// <summary>A lost device came back (reconnected) for this player.</summary>
        public static event Action<PlayerController> OnDevicesRegained;

        /// <summary>Active controllers (one per local player).</summary>
        public static IReadOnlyList<PlayerController> All => AllControllers;
        private static readonly List<PlayerController> AllControllers = new List<PlayerController>();

        [SerializeField]
        private PlayerCharacter possessedPlayerCharacter;

        public bool HasPossessedPlayer => possessedPlayerCharacter != null;

        /// <summary>Local player controlled by this controller.</summary>
        public LocalPlayerSlot LocalPlayer { get; private set; }

        /// <summary>P1: keeps keyboard/mouse/touch and the virtual gamepad.</summary>
        public bool IsPrimary { get; private set; }

        public PlayerInput PlayerInput => _playerInput;

        /// <summary>This player's physical gamepad (null if none).</summary>
        public Gamepad PairedGamepad
        {
            get
            {
                if (!_user.valid) return null;

                foreach (var device in _user.pairedDevices)
                {
                    if (IsPhysicalGamepad(device))
                        return (Gamepad)device;
                }

                return null;
            }
        }

        private PlayerInput _playerInput;
        private InputUser _user;
        private InputAction _moveAction;
        private InputAction _attackAction;
        private Canvas _virtualJoystickCanvas;
        private IDisposable _anyButtonListener;
        private bool _initialized;
        private int _initializedFrame = -1;

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
            _moveAction = _playerInput.actions["Move"];
            _attackAction = _playerInput.actions["Attack"];
            _virtualJoystickCanvas = GetComponentInChildren<Canvas>(true);

            AllControllers.Add(this);
        }

        private void Start()
        {
            if (_virtualJoystickCanvas != null)
                _virtualJoystickCanvas.worldCamera = Camera.main;
        }

        private void OnDestroy()
        {
            AllControllers.Remove(this);

            InputSystem.onDeviceChange -= OnInputDeviceChange;
            _anyButtonListener?.Dispose();
            _anyButtonListener = null;
        }

        /// <summary>
        /// Called by the GameMode right after creating the controller.
        /// </summary>
        /// <param name="localPlayer">Local player who owns this controller.</param>
        /// <param name="isPrimary">True for P1 (keyboard/mouse/touch + an optional gamepad).</param>
        /// <param name="gamepad">The player's physical gamepad (optional for P1, required for the extras).</param>
        public void Initialize(LocalPlayerSlot localPlayer, bool isPrimary, Gamepad gamepad)
        {
            LocalPlayer = localPlayer;
            IsPrimary = isPrimary;

            // Pairing is entirely manual from here on.
            _playerInput.neverAutoSwitchControlSchemes = true;

            // Only P1 uses the virtual gamepad (touch).
            if (!isPrimary && _virtualJoystickCanvas != null)
                _virtualJoystickCanvas.gameObject.SetActive(false);

            RepairDevices(gamepad);

            if (isPrimary)
            {
                // Virtual gamepads (On-Screen Controls) appear/disappear when the virtual gamepad shows/hides,
                // and physical controllers can be used at any time: P1 needs to keep up.
                InputSystem.onDeviceChange += OnInputDeviceChange;
                _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPressed);
            }

            _initialized = true;
            _initializedFrame = Time.frameCount;
        }

        public void Possess(PlayerCharacter playerCharacter)
        {
            possessedPlayerCharacter = playerCharacter;
        }

        public void UnPossess()
        {
            possessedPlayerCharacter = null;
        }

        #region Device pairing

        /// <summary>This player's paired and connected devices (copy).</summary>
        public InputDevice[] GetPairedDevices()
        {
            if (!_user.valid) return Array.Empty<InputDevice>();

            var devices = new List<InputDevice>();
            foreach (var device in _user.pairedDevices)
            {
                // During the DeviceLost notification the removed device still shows up in the list.
                if (device != null && device.added)
                    devices.Add(device);
            }

            return devices.ToArray();
        }

        /// <summary>True if the player still has some connected device to play with.</summary>
        public bool HasUsableDevice => GetPairedDevices().Length > 0;

        // PlayerInput message (Send Messages): a paired device was disconnected.
        // The InputUser keeps the device as "lost" and gives it back on its own when it reconnects.
        private void OnDeviceLost(PlayerInput playerInput)
        {
            if (!_initialized || HasUsableDevice) return;

            Debug.Log($"PlayerController '{name}': ficou sem dispositivos (controle desconectado).", this);
            OnAllDevicesLost?.Invoke(this);
        }

        // PlayerInput message (Send Messages): a lost device reconnected.
        private void OnDeviceRegained(PlayerInput playerInput)
        {
            if (!_initialized) return;

            OnDevicesRegained?.Invoke(this);
        }

        /// <summary>
        /// Controller that handles keyboard/mouse/touch (P1, or whoever joined with the keyboard after they left).
        /// If there is none, the first active controller.
        /// </summary>
        public static PlayerController GetPointerOwner()
        {
            foreach (var controller in AllControllers)
            {
                if (controller != null && controller.IsPrimary)
                    return controller;
            }

            return AllControllers.Count > 0 ? AllControllers[0] : null;
        }

        /// <summary>True if the device is paired with this player.</summary>
        public bool IsPairedWith(InputDevice device)
        {
            if (device == null || !_user.valid) return false;

            return _user.pairedDevices.ContainsReference(device);
        }

        /// <summary>Physical gamepad (not created by the On-Screen Controls).</summary>
        public static bool IsPhysicalGamepad(InputDevice device) => device is Gamepad && device.native;

        /// <summary>True if no local player has this device paired.</summary>
        public static bool IsDeviceFree(InputDevice device)
        {
            return device != null && InputUser.FindUserPairedToDevice(device) == null;
        }

        /// <summary>
        /// Redoes the pairing from scratch: P1 gets keyboard/mouse/touch/virtual gamepads + the given gamepad;
        /// an extra player gets only the given gamepad.
        /// </summary>
        private void RepairDevices(Gamepad gamepad)
        {
            _user = _playerInput.user;

            if (_user.valid)
                _user.UnpairDevices();

            if (IsPrimary)
            {
                foreach (var device in InputSystem.devices)
                {
                    if (IsPrimaryOnlyDevice(device))
                        PairDevice(device);
                }
            }

            if (gamepad != null && gamepad.added && IsDeviceFree(gamepad))
                PairDevice(gamepad);

            ClearControlScheme();

            if (!IsPrimary && PairedGamepad == null)
                Debug.LogWarning($"PlayerController '{name}': jogador extra sem gamepad pareado.", this);
        }

        private void PairDevice(InputDevice device)
        {
            bool wasValid = _user.valid;

            _user = InputUser.PerformPairingWithDevice(device, _user);

            // If the PlayerInput had no user (no device available at spawn), bind the actions to the new user.
            if (!wasValid && _user.valid && _playerInput.actions != null)
                _user.AssociateActionsWithUser(_playerInput.actions);
        }

        /// <summary>
        /// No active control scheme = no binding mask: every binding applies to the paired devices
        /// (keyboard AND gamepad at the same time for P1).
        /// </summary>
        private void ClearControlScheme()
        {
            if (_user.valid)
                _user.ActivateControlScheme(default(InputControlScheme));
        }

        /// <summary>Devices that, when present, always belong to P1 (keyboard, mouse, touch and virtual gamepads).</summary>
        private static bool IsPrimaryOnlyDevice(InputDevice device)
        {
            return device is Keyboard || device is Mouse || device is Touchscreen ||
                   (device is Gamepad && !device.native);
        }

        /// <summary>
        /// P1 switches to this physical gamepad (releasing the one it had before).
        /// </summary>
        public void AdoptGamepad(Gamepad gamepad)
        {
            if (gamepad == null || gamepad == PairedGamepad || !IsDeviceFree(gamepad)) return;

            Gamepad previous = PairedGamepad;
            if (previous != null)
                _user.UnpairDevice(previous);

            PairDevice(gamepad);
            ClearControlScheme();
        }

        private void OnInputDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!_initialized || !IsPrimary) return;

            // Keyboard/mouse/touch/virtual gamepad that show up later (e.g. the virtual gamepad is created when
            // the touch UI appears) always belong to P1. Reconnected physical gamepads go back on their own to
            // whoever had them (the InputUser keeps the "lost devices").
            if (change != InputDeviceChange.Added && change != InputDeviceChange.Reconnected) return;

            if (IsPrimaryOnlyDevice(device) && IsDeviceFree(device))
            {
                PairDevice(device);
                ClearControlScheme();
            }
        }

        /// <summary>
        /// While P1 plays alone, the last physical gamepad used becomes theirs.
        /// With more local players, free gamepads stay free (for another player to join).
        /// </summary>
        private void OnAnyButtonPressed(InputControl control)
        {
            if (!_initialized || !IsPrimary) return;

            InputDevice device = control.device;
            if (!IsPhysicalGamepad(device) || !IsDeviceFree(device)) return;

            // Start on a free controller is the JOIN button (LocalPlayerJoinListener), never an adopt one,
            // otherwise P1 would "steal" the controller from whoever wants to join (even mid-wave, when joining
            // isn't allowed yet). To use a new controller, P1 presses any other button on it.
            if (control == ((Gamepad)device).startButton) return;

            if (AllControllers.Count > 1) return;

            AdoptGamepad((Gamepad)device);
        }

        #endregion

        private void Update()
        {
            // Continuous fire: read every frame while the button is held
            // (the cooldown is handled by PlayerCharacter.TryShoot).
            if (possessedPlayerCharacter != null && !UI_PauseMenu.IsOpen && _attackAction.IsPressed())
            {
                possessedPlayerCharacter.TryShoot();
            }
        }

        private void FixedUpdate()
        {
            if (possessedPlayerCharacter == null || possessedPlayerCharacter.bBotMode) return;

            // With the pause menu open (online the game keeps running) the character stays still.
            Vector2 direction = UI_PauseMenu.IsOpen ? Vector2.zero : _moveAction.ReadValue<Vector2>();

            EightWayMovement(direction);
            //FourWayMovement(direction);
        }

        // Message sent by PlayerInput (Behavior = Send Messages) for the "Pause" action.
        private void OnPause()
        {
            // Whoever joins the match presses Start, and the controller is created paired with the gamepad in the middle of that
            // same event: its "Pause" action would already see the Start and pause the game along with the join.
            // (1-frame margin for safety; nobody releases and presses Start again that fast.)
            if (Time.frameCount - _initializedFrame <= 1) return;

            OnPausePressed?.Invoke(this);
        }

        // Message sent by PlayerInput for the "Chat" action. Does nothing with the pause menu open.
        private void OnChat()
        {
            if (UI_PauseMenu.IsOpen) return;
            OnChatPressed?.Invoke(this);
        }

        private void EightWayMovement(Vector2 direction)
        {
            // ClampMagnitude instead of normalized: keyboard keeps full speed
            // (the composite is already normalized) and the analog stick allows moving slower.
            possessedPlayerCharacter.Move(Vector2.ClampMagnitude(direction, 1f));
        }

        private void FourWayMovement(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
            {
                direction.y = 0f;
            }
            else
            {
                direction.x = 0f;
            }

            possessedPlayerCharacter.Move(Vector2.ClampMagnitude(direction, 1f));
        }
    }
}
