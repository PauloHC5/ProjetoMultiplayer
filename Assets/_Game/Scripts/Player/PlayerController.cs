using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Game.Scripts.SpaceInvaders
{
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerController : MonoBehaviour
    {
        // Every client finds its own controller this way - since this class
        // never exists on remote machines, there's no risk of pointing at
        // someone else's controller.
        public static PlayerController Local { get; private set; }

        /// <summary>
        /// Disparado quando o jogador local aperta Pause (Esc / Start / botão na tela).
        /// Quem escuta é o UI_PauseMenu.
        /// </summary>
        public static event Action OnPausePressed;

        /// <summary>
        /// Disparado quando o jogador local aperta Chat (Select no gamepad).
        /// Quem escuta é o UI_Chat, que abre/fecha o chat.
        /// </summary>
        public static event Action OnChatPressed;

        [SerializeField]
        private PlayerCharacter possessedPlayerCharacter;

        public bool HasPossessedPlayer => possessedPlayerCharacter != null;

        private PlayerInput _playerInput;
        private InputAction _moveAction;
        private InputAction _attackAction;
        private Canvas _virtualJoystickCanvas;

        private void Awake()
        {
            Local = this;

            _playerInput = GetComponent<PlayerInput>();
            _moveAction = _playerInput.actions["Move"];
            _attackAction = _playerInput.actions["Attack"];
            _virtualJoystickCanvas = GetComponentInChildren<Canvas>();
        }

        private void Start()
        {
            _virtualJoystickCanvas.worldCamera = Camera.main;
        }

        private void OnDestroy()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        public void Possess(PlayerCharacter playerCharacter)
        {
            possessedPlayerCharacter = playerCharacter;
        }

        public void UnPossess()
        {
            possessedPlayerCharacter = null;
        }

        private void Update()
        {
            // Tiro contínuo: lido a cada frame enquanto o botão estiver pressionado
            // (o cooldown fica a cargo do PlayerCharacter.TryShoot).
            if (possessedPlayerCharacter != null && !UI_PauseMenu.IsOpen && _attackAction.IsPressed())
            {
                possessedPlayerCharacter.TryShoot();
            }
        }

        private void FixedUpdate()
        {
            if (possessedPlayerCharacter == null || possessedPlayerCharacter.bBotMode) return;

            // Com o menu de pause aberto (online o jogo segue rodando) o personagem fica parado.
            Vector2 direction = UI_PauseMenu.IsOpen ? Vector2.zero : _moveAction.ReadValue<Vector2>();

            EightWayMovement(direction);
            //FourWayMovement(direction);
        }

        // Mensagem enviada pelo PlayerInput (Behavior = Send Messages) para a action "Pause".
        private void OnPause()
        {
            OnPausePressed?.Invoke();
        }

        // Mensagem enviada pelo PlayerInput para a action "Chat". Com o pause aberto, não faz nada.
        private void OnChat()
        {
            if (UI_PauseMenu.IsOpen) return;
            OnChatPressed?.Invoke();
        }

        private void EightWayMovement(Vector2 direction)
        {
            // ClampMagnitude em vez de normalized: teclado continua com velocidade cheia
            // (o composite já vem normalizado) e o analógico permite andar mais devagar.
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
