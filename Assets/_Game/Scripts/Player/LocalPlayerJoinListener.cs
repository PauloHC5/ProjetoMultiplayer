using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts.SpaceInvaders
{
    /// <summary>
    /// Multiplayer local (só offline): detecta dispositivos livres (sem jogador) e, quando um deles aperta
    /// "Start" (Start no gamepad, Enter no teclado), pede ao GameMode para criar um jogador local para ele.
    ///
    /// Fica separado dos PlayerControllers porque precisa continuar funcionando mesmo que o P1 saia da partida
    /// (aí o teclado fica livre e pode entrar de novo). O GameMode adiciona este componente no offline.
    ///
    /// Só dá pra entrar no GameState.WaitingForPlayers: senão quem perdeu todas as vidas poderia sair e
    /// entrar de novo no meio da wave com as vidas cheias.
    /// </summary>
    public class LocalPlayerJoinListener : MonoBehaviour
    {
        /// <summary>
        /// Disparado quando o aviso "Press Start to join" deve aparecer/sumir.
        /// O bool do teclado diz se o teclado também está livre para entrar (texto "Start / Enter").
        /// </summary>
        public static event Action<bool, bool> JoinPromptChanged;

        /// <summary>Estado atual do aviso (para quem começar a escutar depois).</summary>
        public static bool IsJoinPromptVisible { get; private set; }
        public static bool IsKeyboardJoinable { get; private set; }

        /// <summary>Frame em que o último jogador entrou (-1 = ninguém ainda).</summary>
        public static int LastJoinFrame { get; private set; } = -1;

        /// <summary>
        /// True no frame em que alguém entrou e no seguinte. O mesmo Start/Enter que fez o jogador entrar
        /// também chega na UI como "Submit" (e no PlayerInput como "Pause"); quem reage a eles usa isto para
        /// ignorar esse aperto (ex.: o botão Start Wave).
        /// </summary>
        public static bool JoinedThisFrame => LastJoinFrame >= 0 && Time.frameCount - LastJoinFrame <= 1;

        private IDisposable _anyButtonListener;

        // Submit da UI desligado enquanto o Start/Enter do join estiver pressionado (ver BlockUISubmitUntilReleased).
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
            // Soltou o botão do join (ou o controle sumiu): a UI volta a aceitar Submit.
            if (_blockedSubmitAction != null &&
                (_joinControl == null || !_joinControl.device.added || !_joinControl.IsPressed()))
            {
                RestoreUISubmit();
            }

            // Barato (no máximo alguns dispositivos) e cobre tudo o que muda a condição: estado do jogo,
            // controles conectados/desconectados, jogadores entrando/saindo, pause...
            bool canJoin = CanJoinNow();
            bool keyboardJoinable = canJoin && IsJoinableKeyboard(Keyboard.current);
            bool anyGamepadJoinable = canJoin && FindFreePhysicalGamepad() != null;

            SetPrompt(keyboardJoinable || anyGamepadJoinable, keyboardJoinable);
        }

        /// <summary>True se este controle é o "Start" de um dispositivo livre, ou seja, se apertá-lo agora faz alguém entrar.</summary>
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
        /// O Start/Enter do join também é "Submit" para a UI: clicaria (e animaria) o botão selecionado,
        /// ex.: o Start Wave. Este callback roda antes de o Input System aplicar o aperto, então desligar a
        /// action Submit do InputSystemUIInputModule aqui faz a UI nem ver esse aperto. Volta ao soltar o botão.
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

            // Com o pause aberto o Start/Enter é do menu.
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
