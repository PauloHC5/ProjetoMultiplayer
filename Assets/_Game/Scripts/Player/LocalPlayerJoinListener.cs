using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts.SpaceInvaders
{
    /// <summary>
    /// Local multiplayer (offline only): detects free devices (without a player) and, when one of them presses
    /// "Start" (Start on the gamepad, Enter on the keyboard), asks the GameMode to create a local player for it.
    ///
    /// Kept separate from the PlayerControllers because it must keep working even if P1 leaves the match
    /// (then the keyboard becomes free and can join again). The GameMode adds this component when offline.
    ///
    /// Joining is only allowed in GameState.WaitingForPlayers: otherwise someone who lost all their lives could leave and
    /// join again mid-wave with full lives.
    /// </summary>
    public class LocalPlayerJoinListener : MonoBehaviour
    {
        /// <summary>
        /// Fired when the "Press Start to join" prompt should appear/disappear.
        /// The keyboard bool tells whether the keyboard is also free to join ("Start / Enter" text).
        /// </summary>
        public static event Action<bool, bool> JoinPromptChanged;

        /// <summary>Current state of the prompt (for whoever starts listening later).</summary>
        public static bool IsJoinPromptVisible { get; private set; }
        public static bool IsKeyboardJoinable { get; private set; }

        /// <summary>Frame in which the last player joined (-1 = nobody yet).</summary>
        public static int LastJoinFrame { get; private set; } = -1;

        /// <summary>
        /// True on the frame someone joined and on the next one. The same Start/Enter that made the player join
        /// also reaches the UI as "Submit" (and the PlayerInput as "Pause"); whoever reacts to those uses this to
        /// ignore that press (e.g. the Start Wave button).
        /// </summary>
        public static bool JoinedThisFrame => LastJoinFrame >= 0 && Time.frameCount - LastJoinFrame <= 1;

        private IDisposable _anyButtonListener;

        // UI Submit disabled while the join's Start/Enter is held down (see BlockUISubmitUntilReleased).
        private InputAction _blockedSubmitAction;
        private InputControl _joinControl;

        private void OnEnable()
        {
            _anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPressed);
        }

        private void OnDisable()
        {
            _anyButtonListener?.Dispose();
            _anyButtonListener = null;

            RestoreUISubmit();
            SetPrompt(false, false);
        }

        private void Update()
        {
            // Released the join button (or the controller disappeared): the UI accepts Submit again.
            if (_blockedSubmitAction != null &&
                (_joinControl == null || !_joinControl.device.added || !_joinControl.IsPressed()))
            {
                RestoreUISubmit();
            }

            // Cheap (a few devices at most) and covers everything that changes the condition: game state,
            // controllers connected/disconnected, players joining/leaving, pause...
            bool canJoin = CanJoinNow();
            bool keyboardJoinable = canJoin && IsJoinableKeyboard(Keyboard.current);
            bool anyGamepadJoinable = canJoin && FindFreePhysicalGamepad() != null;

            SetPrompt(keyboardJoinable || anyGamepadJoinable, keyboardJoinable);
        }

        /// <summary>True if this control is the "Start" of a free device, i.e. if pressing it now makes someone join.</summary>
        public static bool IsJoinButton(InputControl control)
        {
            if (control == null) return false;

            switch (control.device)
            {
                case Gamepad gamepad:
                    return control == gamepad.startButton &&
                           PlayerController.IsPhysicalGamepad(gamepad) && PlayerController.IsDeviceFree(gamepad);

                case Keyboard keyboard:
                    return (control == keyboard.enterKey || control == keyboard.numpadEnterKey) &&
                           IsJoinableKeyboard(keyboard);

                default:
                    return false;
            }
        }

        private void OnAnyButtonPressed(InputControl control)
        {
            if (!IsJoinButton(control) || !CanJoinNow()) return;

            if (GameMode.Instance.AddLocalPlayer(control.device) != null)
            {
                LastJoinFrame = Time.frameCount;
                BlockUISubmitUntilReleased(control);
            }
        }

        /// <summary>
        /// The join's Start/Enter is also "Submit" for the UI: it would click (and animate) the selected button,
        /// e.g. Start Wave. This callback runs before the Input System applies the press, so disabling the
        /// InputSystemUIInputModule's Submit action here means the UI never sees that press. Re-enabled when the button is released.
        /// </summary>
        private void BlockUISubmitUntilReleased(InputControl joinControl)
        {
            RestoreUISubmit();

            var module = UINavigationUtility.CurrentModule;
            InputAction submit = module != null && module.submit != null ? module.submit.action : null;
            if (submit == null || !submit.enabled) return;

            submit.Disable();
            _blockedSubmitAction = submit;
            _joinControl = joinControl;
        }

        private void RestoreUISubmit()
        {
            if (_blockedSubmitAction != null)
                _blockedSubmitAction.Enable();

            _blockedSubmitAction = null;
            _joinControl = null;
        }

        private static bool CanJoinNow()
        {
            GameMode gameMode = GameMode.Instance;

            // With the pause menu open, Start/Enter belongs to the menu.
            return gameMode != null && gameMode.CanAddLocalPlayer && !UI_PauseMenu.IsOpen;
        }

        private static bool IsJoinableKeyboard(Keyboard keyboard)
        {
            return keyboard != null && keyboard.added && PlayerController.IsDeviceFree(keyboard);
        }

        private static Gamepad FindFreePhysicalGamepad()
        {
            foreach (var gamepad in Gamepad.all)
            {
                if (PlayerController.IsPhysicalGamepad(gamepad) && PlayerController.IsDeviceFree(gamepad))
                    return gamepad;
            }

            return null;
        }

        private static void SetPrompt(bool visible, bool keyboardJoinable)
        {
            if (IsJoinPromptVisible == visible && IsKeyboardJoinable == keyboardJoinable) return;

            IsJoinPromptVisible = visible;
            IsKeyboardJoinable = keyboardJoinable;
            JoinPromptChanged?.Invoke(visible, keyboardJoinable);
        }
    }
}
