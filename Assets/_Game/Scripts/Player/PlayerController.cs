using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.InputSystem.Utilities;

namespace _Game.Scripts.SpaceInvaders
{
    /// <summary>
    /// Controla o personagem de UM jogador local. Online existe um só; no multiplayer local (offline)
    /// existe um por jogador, cada um com seus próprios dispositivos pareados.
    ///
    /// Pareamento de dispositivos (feito aqui, e não pelo Auto-Switch do PlayerInput, porque o Input System
    /// desliga o Auto-Switch quando existe mais de um PlayerInput, e porque o Auto-Switch "roubaria" o controle
    /// de quem está tentando entrar na partida):
    /// - Jogador principal (P1): teclado, mouse, touchscreen, gamepads virtuais (On-Screen Controls)
    ///   e no máximo UM gamepad físico. Enquanto ele joga sozinho, o último gamepad físico usado passa a ser dele.
    /// - Jogadores extras: só o gamepad com que entraram.
    /// As bindings de todos os control schemes ficam ativas (sem binding mask): quem limita é o pareamento.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerController : MonoBehaviour
    {
        /// <summary>
        /// Disparado quando um jogador aperta Pause (Esc / Start / botão na tela). Quem escuta é o UI_PauseMenu.
        /// </summary>
        public static event Action<PlayerController> OnPausePressed;

        /// <summary>
        /// Disparado quando um jogador aperta Chat (Select no gamepad). Quem escuta é o UI_Chat.
        /// </summary>
        public static event Action<PlayerController> OnChatPressed;

        /// <summary>
        /// Um jogador ficou sem NENHUM dispositivo utilizável (ex.: o gamepad de um jogador extra desconectou).
        /// O UI_PauseMenu pausa o jogo em nome dele.
        /// </summary>
        public static event Action<PlayerController> OnAllDevicesLost;

        /// <summary>Um dispositivo perdido voltou (reconectou) para este jogador.</summary>
        public static event Action<PlayerController> OnDevicesRegained;

        /// <summary>Controllers ativos (um por jogador local).</summary>
        public static IReadOnlyList<PlayerController> All => AllControllers;
        private static readonly List<PlayerController> AllControllers = new List<PlayerController>();

        [SerializeField]
        private PlayerCharacter possessedPlayerCharacter;

        public bool HasPossessedPlayer => possessedPlayerCharacter != null;

        /// <summary>Jogador local controlado por este controller.</summary>
        public LocalPlayerSlot LocalPlayer { get; private set; }

        /// <summary>O P1: fica com teclado/mouse/touch e com o virtual gamepad.</summary>
        public bool IsPrimary { get; private set; }

        public PlayerInput PlayerInput => _playerInput;

        /// <summary>Gamepad físico deste jogador (null se não tiver).</summary>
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
        /// Chamado pelo GameMode logo depois de criar o controller.
        /// </summary>
        /// <param name="localPlayer">Jogador local dono deste controller.</param>
        /// <param name="isPrimary">True para o P1 (teclado/mouse/touch + um gamepad opcional).</param>
        /// <param name="gamepad">Gamepad físico do jogador (opcional para o P1, obrigatório para os extras).</param>
        public void Initialize(LocalPlayerSlot localPlayer, bool isPrimary, Gamepad gamepad)
        {
            LocalPlayer = localPlayer;
            IsPrimary = isPrimary;

            // O pareamento é todo manual daqui pra frente.
            _playerInput.neverAutoSwitchControlSchemes = true;

            // Só o P1 usa o virtual gamepad (toque).
            if (!isPrimary && _virtualJoystickCanvas != null)
                _virtualJoystickCanvas.gameObject.SetActive(false);

            RepairDevices(gamepad);

            if (isPrimary)
            {
                // Gamepads virtuais (On-Screen Controls) nascem/somem quando o virtual gamepad aparece/some,
                // e controles físicos podem ser usados a qualquer momento: o P1 precisa acompanhar.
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

        /// <summary>Dispositivos pareados e conectados deste jogador (cópia).</summary>
        public InputDevice[] GetPairedDevices()
        {
            if (!_user.valid) return Array.Empty<InputDevice>();

            var devices = new List<InputDevice>();
            foreach (var device in _user.pairedDevices)
            {
                // Durante a notificação de DeviceLost o dispositivo removido ainda aparece na lista.
                if (device != null && device.added)
                    devices.Add(device);
            }

            return devices.ToArray();
        }

        /// <summary>True se o jogador ainda tem algum dispositivo conectado para jogar.</summary>
        public bool HasUsableDevice => GetPairedDevices().Length > 0;

        // Mensagem do PlayerInput (Send Messages): um dispositivo pareado foi desconectado.
        // O InputUser guarda o dispositivo como "perdido" e o devolve sozinho quando ele reconectar.
        private void OnDeviceLost(PlayerInput playerInput)
        {
            if (!_initialized || HasUsableDevice) return;

            Debug.Log($"PlayerController '{name}': ficou sem dispositivos (controle desconectado).", this);
            OnAllDevicesLost?.Invoke(this);
        }

        // Mensagem do PlayerInput (Send Messages): um dispositivo perdido reconectou.
        private void OnDeviceRegained(PlayerInput playerInput)
        {
            if (!_initialized) return;

            OnDevicesRegained?.Invoke(this);
        }

        /// <summary>
        /// Controller que responde por teclado/mouse/toque (o P1, ou quem entrou pelo teclado depois que ele saiu).
        /// Se não houver, o primeiro controller ativo.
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

        /// <summary>True se o dispositivo está pareado com este jogador.</summary>
        public bool IsPairedWith(InputDevice device)
        {
            if (device == null || !_user.valid) return false;

            return _user.pairedDevices.ContainsReference(device);
        }

        /// <summary>Gamepad físico (não criado pelos On-Screen Controls).</summary>
        public static bool IsPhysicalGamepad(InputDevice device) => device is Gamepad && device.native;

        /// <summary>True se nenhum jogador local tem esse dispositivo pareado.</summary>
        public static bool IsDeviceFree(InputDevice device)
        {
            return device != null && InputUser.FindUserPairedToDevice(device) == null;
        }

        /// <summary>
        /// Refaz o pareamento do zero: o P1 fica com teclado/mouse/touch/gamepads virtuais + o gamepad dado;
        /// um jogador extra fica só com o gamepad dado.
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

            // Se o PlayerInput não tinha user (nenhum dispositivo disponível ao nascer), liga as actions ao user novo.
            if (!wasValid && _user.valid && _playerInput.actions != null)
                _user.AssociateActionsWithUser(_playerInput.actions);
        }

        /// <summary>
        /// Sem control scheme ativo = sem binding mask: todas as bindings valem para os dispositivos pareados
        /// (teclado E gamepad ao mesmo tempo para o P1).
        /// </summary>
        private void ClearControlScheme()
        {
            if (_user.valid)
                _user.ActivateControlScheme(default(InputControlScheme));
        }

        /// <summary>Dispositivos que, quando existem, são sempre do P1 (teclado, mouse, toque e gamepads virtuais).</summary>
        private static bool IsPrimaryOnlyDevice(InputDevice device)
        {
            return device is Keyboard || device is Mouse || device is Touchscreen ||
                   (device is Gamepad && !device.native);
        }

        /// <summary>
        /// O P1 passa a usar este gamepad físico (soltando o que tinha antes).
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

            // Teclado/mouse/touch/virtual gamepad que aparecem depois (ex.: o virtual gamepad é criado quando
            // a UI de toque aparece) são sempre do P1. Gamepads físicos reconectados voltam sozinhos para
            // quem os tinha (o InputUser guarda os "lost devices").
            if (change != InputDeviceChange.Added && change != InputDeviceChange.Reconnected) return;

            if (IsPrimaryOnlyDevice(device) && IsDeviceFree(device))
            {
                PairDevice(device);
                ClearControlScheme();
            }
        }

        /// <summary>
        /// Enquanto o P1 joga sozinho, o último gamepad físico usado passa a ser dele.
        /// Com mais jogadores locais, gamepads livres ficam livres (para outro jogador entrar).
        /// </summary>
        private void OnAnyButtonPressed(InputControl control)
        {
            if (!_initialized || !IsPrimary) return;

            InputDevice device = control.device;
            if (!IsPhysicalGamepad(device) || !IsDeviceFree(device)) return;

            // Start num controle livre é o botão de ENTRAR na partida (LocalPlayerJoinListener), nunca de adotar,
            // senão o P1 "roubaria" o controle de quem quer entrar (inclusive no meio da wave, quando o join
            // ainda não é permitido). Para usar um controle novo, o P1 aperta qualquer outro botão nele.
            if (control == ((Gamepad)device).startButton) return;

            if (AllControllers.Count > 1) return;

            AdoptGamepad((Gamepad)device);
        }

        #endregion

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
            // Quem entra na partida aperta Start, e o controller nasce pareado com o controle no meio desse
            // mesmo evento: a action "Pause" dele já veria o Start e pausaria o jogo junto com o join.
            // (Margem de 1 frame por segurança; ninguém solta e aperta Start de novo tão rápido.)
            if (Time.frameCount - _initializedFrame <= 1) return;

            OnPausePressed?.Invoke(this);
        }

        // Mensagem enviada pelo PlayerInput para a action "Chat". Com o pause aberto, não faz nada.
        private void OnChat()
        {
            if (UI_PauseMenu.IsOpen) return;
            OnChatPressed?.Invoke(this);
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
