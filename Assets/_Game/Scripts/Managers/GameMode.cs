using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using _Game.Scripts.Enemies;
using _Game.Scripts.SpaceInvaders;
using AYellowpaper.SerializedCollections;
using Photon.Pun;
using Photon.Realtime;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public enum PlayerTypes
{
    Player1,
    Player2,
    Player3
}

namespace _Game.Scripts
{
    [RequireComponent(typeof(PhotonView))]
    public class GameMode : SceneSingleton<GameMode>
    {
        [Serializable]
        private struct PickupSpawnSettings
        {
            public float MinSpawnInterval;
            public float MaxSpawnInterval;
            public int OneUpSpawnChance;
            public int MedkitSpawnChance;
            public int ToolboxSpawnChance;
        }

        [Serializable]
        private struct DengueSourceSpawnSettings
        {
            public float MinSpawnInterval;
            public float MaxSpawnInterval;
            public int MaxDengueSourcesInScene;
        }

        public enum GameState
        {
            WaitingForPlayers,
            Countdown,
            InProgress,
            GameOver,
            /// <summary>Would be Game Over, but the team still has continues: "Continue?" with an on-screen countdown.</summary>
            ContinuePrompt
        }

        public enum GameOverReason
        {
            AllPlayersDied,
            MosquitosReachedLimit,
        }

        private struct DebugPlayerCheck
        {
            public Vector2 pos;
            public float checkRadius;
            public bool isPlayerAround;
            public float timeLimit;
        }

        [Header("Game Mode")] [SerializeField] private int startGameDelay = 3;
        [SerializeField] private int startingLives = 3;
        [SerializeField] private int hordesPerWave = 3;
        [SerializeField] private float intervalBetweenHordes = 2.0f;
        public float playerDeathCooldown = 3.0f;
        [SerializeField] private LayerMask playerAndDengueSourceLayerMask;
        [SerializeField] private SerializedDictionary<PlayerType, Transform> playerSpawnLocations;
        [SerializeField] private SerializedDictionary<PlayerType, Color> playerColors;

        [Header("Prefabs")] [SerializeField] private PlayerController playerControllerPrefab;
        [SerializeField] private MosquitosHorde mosquitosHordePrefab;
        [SerializeField] private PlayerCharacter[] playerCharacterPrefabs = new PlayerCharacter[3];
        [SerializeField] private Pickup[] pickupPrefabs = new Pickup[6];
        [SerializeField] private DengueSource[] dengueSourcePrefabs;
        [SerializeField] private MosquitoQueen mosquitoQueenPrefab;

        [Header("Pickups")] [SerializeField] private BoxCollider2D pickupsSpawnArea;
        [SerializeField] private PickupSpawnSettings pickupSpawnSettingsWith1CharacterAlive;
        [SerializeField] private PickupSpawnSettings pickupSpawnSettingsWith2CharactersAlive;
        [SerializeField] private PickupSpawnSettings pickupSpawnSettingsWith3CharactersAlive;
        [SerializeField] private float radiusCheckPlayerPickup = 5.0f;

        [Header("Dengue Source")] [SerializeField]
        private BoxCollider2D dengueSourceSpawnArea;

        [SerializeField] private DengueSourceSpawnSettings dengueSourceSpawnSettingsWith1CharacterAlive;
        [SerializeField] private DengueSourceSpawnSettings dengueSourceSpawnSettingsWith2CharactersAlive;
        [SerializeField] private DengueSourceSpawnSettings dengueSourceSpawnSettingsWith3CharactersAlive;
        [SerializeField] private float radiusCheckPlayerDengueSource = 5.0f;

        [Header("Continue")]
        [Tooltip("Continues do time na partida inteira (não se recuperam).")]
        [SerializeField] private int startingContinues = 3;
        [Tooltip("Segundos da contagem do 'Continue?' (de N até 0) antes de virar Game Over.")]
        [SerializeField] private int continueCountdownDuration = 10;

        [Header("Musics")]
        public AudioClip awaitingPlayersMusic;
        public AudioClip battleMusic;
        public AudioClip gameOverMusic;

        [Header("Debug")] public bool bDebugMode = false;
        public float playerAroundCheckDebugTime = 3.0f;
        public Color colorWhenPlayerAround = Color.green;
        public Color colorWhenPlayerNotAround = Color.red;


        private GameState _currentGameState;
        private PhotonView _photonView;
        private int _gameCountdown;
        private int _playerCharactersAlive;
        private MosquitosHorde _mosquitosHordeInTheScene;
        private MosquitoQueen _mosquitoQueenInTheScene;
        private int _currentWave = 1;
        private int _dengueSourcesInScene = 0;
        private int _hordesSpawnedInCurrentWave = 0;
        private Dictionary<PlayerType, PlayerCharacter> _playerCharacters;
        private int _continuesLeft;
        private int _continueCountdown;
        private GameOverReason _pendingGameOverReason;
        private Coroutine _continueCountdownRoutine;

        /// <summary>Players on this machine. Always 1 online; offline there can be several (local multiplayer).</summary>
        private readonly List<LocalPlayerSlot> _localPlayers = new List<LocalPlayerSlot>();

        /// <summary>The player registered with the master when the room is ready (the client's "owner").</summary>
        private LocalPlayerSlot _primaryLocalPlayer;

        public IReadOnlyList<LocalPlayerSlot> LocalPlayers => _localPlayers;

        public int CurrentWave => _currentWave;
        public int HordesSpawnedInCurrentWave => _hordesSpawnedInCurrentWave;
        public GameState CurrentGameState => _currentGameState;
        public MosquitosHorde MosquitosHordeInTheScene => _mosquitosHordeInTheScene;
        public int ContinuesLeft => _continuesLeft;
        public bool CanContinue => _currentGameState == GameState.ContinuePrompt && _continuesLeft > 0;

        private List<DebugPlayerCheck> _debugCheckPlayerAround;
        
        private Pickup.PickupType _lastPickupTypeSpawned = Pickup.PickupType.Default;

        public static readonly string PlayerTypeKey = "AvailablePlayerTypes";
        public static readonly string PlayerScoreKey = "PlayerScore";
        public static readonly string PlayerOutOfLivesKey = "PlayerOutOfLives";

        public int StartingLives => startingLives;
        public int StartGameDelay => startGameDelay;
        public float HordeProgressPercentage => (_hordesSpawnedInCurrentWave / (float)hordesPerWave) * 100f;

        public static Action<int> OnGameCooldownChanged;
        /// <summary>A local player's lives changed (slot.Lives already holds the new value).</summary>
        public static Action<LocalPlayerSlot> OnLivesChanged;
        public static Action OnScoreChanged;
        public static Action<int> WaveStartedEvent;
        public static Action<int> WaveCompletedEvent;
        public static Action<GameOverReason> GameOverEvent;
        /// <summary>A local player's character spawned or was revived (slot.Character).</summary>
        public static Action<LocalPlayerSlot> OnPlayerCharacterSpawned;
        /// <summary>A local player left the match (local multiplayer, "Leave Game" in the pause menu).</summary>
        public static Action<LocalPlayerSlot> OnLocalPlayerRemoved;
        public static Action RoomReady;
        public static Action<float> OnHordeProgressChanged;
        public static Action<List<PlayerCharacter>> OnPlayerOutOfLives;
        public static Action<int, int> OnAddScoreToPlayer;
        /// <summary>The "Continue?" opened: (initial countdown, remaining continues).</summary>
        public static Action<int, int> OnContinuePromptStarted;
        public static Action<int> OnContinueCountdownChanged;
        /// <summary>The "Continue?" closed without Game Over (someone continued, or the wave ended while it was open).</summary>
        public static Action OnContinuePromptClosed;


        protected override void Awake()
        {
            base.Awake();

            _photonView = GetComponent<PhotonView>();

            _continuesLeft = startingContinues;

            _playerCharacters = new Dictionary<PlayerType, PlayerCharacter>
            {
                { PlayerType.Player1, playerCharacterPrefabs[0] },
                { PlayerType.Player2, playerCharacterPrefabs[1] },
                { PlayerType.Player3, playerCharacterPrefabs[2] }
            };

            if (bDebugMode)
                _debugCheckPlayerAround = new List<DebugPlayerCheck>();
        }

        private void Start()
        {
            if (bDebugMode)
                Debug.Log("GameMode.Start");

            _currentGameState = GameState.WaitingForPlayers;

            MosquitosLimit.OnMosquitosReachedLimit += OnMosquitosReachedLimit;

            StartCoroutine(WaitForRoomBeReady());
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (Keyboard.current.leftShiftKey.isPressed && Keyboard.current.mKey.wasPressedThisFrame)
                GameManager.Instance.AudioManager.MuteMusicMixer();
        }
#endif

        private IEnumerator WaitForRoomBeReady()
        {
            yield return new WaitUntil(() => PhotonNetwork.InRoom);

            RoomReady?.Invoke();

            // The PlayerType is only known once the master replies (RpcSpawnPlayerCharacter).
            _primaryLocalPlayer = CreateLocalPlayer(PlayerType.None);
            _primaryLocalPlayer.Controller = SpawnPlayerController(_primaryLocalPlayer, isPrimary: true, FindPrimaryGamepad());

            _photonView.RPC(nameof(RpcRegisterPlayer), RpcTarget.MasterClient,
                PhotonNetwork.LocalPlayer.ActorNumber);

            // Local multiplayer only exists offline.
            if (PhotonHandlers.IsOffline && GetComponent<LocalPlayerJoinListener>() == null)
                gameObject.AddComponent<LocalPlayerJoinListener>();
        }

        private LocalPlayerSlot CreateLocalPlayer(PlayerType playerType)
        {
            var localPlayer = new LocalPlayerSlot(playerType);
            _localPlayers.Add(localPlayer);

            SetLives(localPlayer, startingLives);

            return localPlayer;
        }

        /// <summary>Player on this machine with this PlayerType (null if there is none).</summary>
        public LocalPlayerSlot GetLocalPlayer(PlayerType playerType)
        {
            if (playerType == PlayerType.None) return null;

            return _localPlayers.Find(localPlayer => localPlayer.PlayerType == playerType);
        }

        private void SetLives(LocalPlayerSlot localPlayer, int lives)
        {
            localPlayer.Lives = lives;
            OnLivesChanged?.Invoke(localPlayer);

            // Online, the other clients (and the master, which decides game over) see the lives through the
            // Custom Property. Offline it would be shared by all local players, so
            // there the check uses the LocalPlayerSlots directly.
            if (PhotonNetwork.InRoom && !PhotonHandlers.IsOffline)
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { PlayerOutOfLivesKey, localPlayer.IsOutOfLives } });
        }

        public override void OnLeftRoom()
        {
            // Remove Player Type and Player Score custom properties when leaving the room
            if (PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(PlayerTypeKey))
            {
                PhotonNetwork.LocalPlayer.CustomProperties.Remove(PlayerTypeKey);
            }

            // Remove Player Score custom property when leaving the room
            if (PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(PlayerScoreKey))
            {
                PhotonNetwork.LocalPlayer.CustomProperties.Remove(PlayerScoreKey);
            }

            // If someone called PhotonNetwork.LeaveRoom() directly while offline, make sure Offline Mode
            // is turned off before returning to the menu (otherwise the menu would think it's still "connected").
            PhotonHandlers.EndOfflineSession();

            GameManager.LoadMainMenu();
        }

        /// <summary>
        /// Creates the PlayerController of a local player already paired with their devices
        /// (see PlayerController.Initialize).
        /// </summary>
        private PlayerController SpawnPlayerController(LocalPlayerSlot localPlayer, bool isPrimary, Gamepad gamepad)
        {
            // PlayerInput.Instantiate already makes the PlayerInput spawn paired with the gamepad (and not with
            // whatever free device it finds).
            PlayerInput playerInput = PlayerInput.Instantiate(playerControllerPrefab.gameObject, pairWithDevice: gamepad);
            var playerController = playerInput.GetComponent<PlayerController>();

            playerController.name = isPrimary
                ? "PlayerController (Primary) for Player: " + PhotonNetwork.NickName
                : "PlayerController (Local) for " + localPlayer.PlayerType + ": " + (gamepad != null ? gamepad.displayName : "none");

            playerController.Initialize(localPlayer, isPrimary, gamepad);

            if (bDebugMode)
                Debug.Log($"GameMode.SpawnPlayerController: {playerController.name} | gamepad: " +
                          (playerController.PairedGamepad != null ? playerController.PairedGamepad.displayName : "none") +
                          $" | gamepads conectados: {string.Join(", ", Gamepad.all.Select(g => $"{g.displayName} (native={g.native}, livre={PlayerController.IsDeviceFree(g)})"))}");

            return playerController;
        }

        /// <summary>
        /// Physical gamepad P1 starts with: only if they WERE playing with a gamepad (e.g. navigated the menu with it).
        /// If they were on keyboard/touch, they start without a gamepad and the connected controllers stay free for other
        /// players to join (P1 can still switch to one of them by pressing any button other than Start).
        /// </summary>
        private static Gamepad FindPrimaryGamepad()
        {
            InputDeviceTracker tracker = InputDeviceTracker.Local;
            bool playingWithGamepad = tracker != null
                ? tracker.CurrentDevice == InputDeviceType.Gamepad
                : InputDeviceTracker.GuessCurrentDevice(out _) == InputDeviceType.Gamepad;

            if (!playingWithGamepad) return null;

            if (PlayerController.IsPhysicalGamepad(Gamepad.current) && PlayerController.IsDeviceFree(Gamepad.current))
                return Gamepad.current;

            foreach (var gamepad in Gamepad.all)
            {
                if (PlayerController.IsPhysicalGamepad(gamepad) && PlayerController.IsDeviceFree(gamepad))
                    return gamepad;
            }

            return null;
        }

        /// <summary>
        /// Whether a new local player can join now: offline only, only between waves (WaitingForPlayers)
        /// and only if there is still a free PlayerType.
        /// </summary>
        public bool CanAddLocalPlayer =>
            PhotonHandlers.IsOffline &&
            _currentGameState == GameState.WaitingForPlayers &&
            // P1 hasn't received their PlayerType yet: no way to know which one is free.
            _primaryLocalPlayer != null && _primaryLocalPlayer.PlayerType != PlayerType.None &&
            GetFreeLocalPlayerType() != PlayerType.None;

        /// <summary>
        /// Local multiplayer (offline only): creates a new local player controlled by the given device
        /// (a physical gamepad, or the keyboard if it's free), with the first free PlayerType,
        /// and spawns their character right away. Called by LocalPlayerJoinListener.
        /// Returns null if not possible (see CanAddLocalPlayer).
        /// </summary>
        public LocalPlayerSlot AddLocalPlayer(InputDevice device)
        {
            if (!CanAddLocalPlayer) return null;
            if (device == null || !PlayerController.IsDeviceFree(device)) return null;

            // Free keyboard = "P1" left: whoever joins with the keyboard becomes the keyboard/mouse/touch owner again.
            bool isKeyboard = device is Keyboard;
            Gamepad gamepad = device as Gamepad;
            if (!isKeyboard && !PlayerController.IsPhysicalGamepad(gamepad)) return null;

            PlayerType playerType = GetFreeLocalPlayerType();

            LocalPlayerSlot localPlayer = CreateLocalPlayer(playerType);
            localPlayer.Controller = SpawnPlayerController(localPlayer, isPrimary: isKeyboard, gamepad);

            SpawnPlayerCharacter(localPlayer);

            if (bDebugMode)
                Debug.Log($"GameMode.AddLocalPlayer: {playerType} joined with {device.displayName}");

            return localPlayer;
        }

        /// <summary>
        /// Local multiplayer: removes a player from the match (character, controller and slot). They lose their score and
        /// disappear from the Game Over screen; their devices become free for someone to join again
        /// (between waves). The caller ensures it isn't the last local player (in that case it's back to the menu).
        /// </summary>
        public void RemoveLocalPlayer(LocalPlayerSlot localPlayer)
        {
            if (localPlayer == null || !_localPlayers.Contains(localPlayer)) return;

            // Alive = controlling a character (dead or waiting for respawn was already subtracted on death).
            bool wasAlive = localPlayer.Controller != null && localPlayer.Controller.HasPossessedPlayer;

            _localPlayers.Remove(localPlayer);

            PlayerCharacter character = localPlayer.Character;
            if (character != null)
            {
                character.OnPlayerDeath -= OnPlayerDestroyed;

                if (character.photonView.IsMine)
                    PhotonNetwork.Destroy(character.gameObject);
            }

            // Destroying the controller disables the PlayerInput, which releases the devices (keyboard/gamepad become free).
            if (localPlayer.Controller != null)
                Destroy(localPlayer.Controller.gameObject);

            localPlayer.Character = null;
            localPlayer.Controller = null;

            if (wasAlive)
                SetPlayerCharactersAlive(_playerCharactersAlive - 1);

            if (bDebugMode)
                Debug.Log($"GameMode.RemoveLocalPlayer: {localPlayer.PlayerType} left the game");

            OnLocalPlayerRemoved?.Invoke(localPlayer);

            // If everyone left is out of lives, it's Game Over now.
            CheckIfAllPlayersAreOutOfLives();
        }

        private PlayerType GetFreeLocalPlayerType()
        {
            foreach (PlayerType playerType in Enum.GetValues(typeof(PlayerType)))
            {
                if (playerType == PlayerType.None) continue;
                if (!playerSpawnLocations.ContainsKey(playerType) || !_playerCharacters.ContainsKey(playerType)) continue;

                if (GetLocalPlayer(playerType) == null)
                    return playerType;
            }

            return PlayerType.None;
        }

        [PunRPC]
        private void RpcRegisterPlayer(int requestingActorNumber)
        {
            if (!PhotonNetwork.IsMasterClient) return;

            var requestingPlayer = PhotonNetwork.CurrentRoom.GetPlayer(requestingActorNumber);

            var playerType = GetAvailablePlayerType(requestingPlayer);

            SetPlayerType(requestingPlayer, playerType);
            SetPlayerScore(requestingPlayer, 0);

            if (bDebugMode)
                Debug.Log("GameMode.RpcRegisterPlayer: assigned 'PlayerType' " + playerType + " to player " +
                          requestingPlayer.NickName);

            _photonView.RPC(nameof(RpcSpawnPlayerCharacter), requestingPlayer, playerType);
        }

        private PlayerType GetAvailablePlayerType(Player requestingPlayer)
        {
            var playersInTheRoom = PhotonNetwork.CurrentRoom.PlayerCount;

            if (playersInTheRoom != 1)
            {
                List<PlayerType> availablePlayerTypes = new List<PlayerType>();

                foreach (var player in PhotonNetwork.CurrentRoom.Players)
                {
                    if (player.Value.ActorNumber == requestingPlayer.ActorNumber) continue;

                    if (player.Value.CustomProperties.TryGetValue(PlayerTypeKey, out var index))
                    {
                        availablePlayerTypes.Add((PlayerType)index);
                    }
                }

                for (int i = 0; i < Enum.GetValues(typeof(PlayerType)).Length; i++)
                {
                    if (!availablePlayerTypes.Contains((PlayerType)i))
                    {
                        return (PlayerType)i;
                    }
                }
            }

            return PlayerType.Player1;
        }

        public static PlayerType GetPlayerType(Player player)
        {
            if (player.CustomProperties.TryGetValue(PlayerTypeKey, out var index))
            {
                return (PlayerType)index;
            }
            else
            {
                return PlayerType.Player1;
            }
        }

        public static Color GetPlayerColorBasedOnPlayerType(Player player)
        {
            if (player == null)
            {
                Debug.LogWarning("GameMode.GetPlayerColorBasedOnPlayerType: Player is null.");
                return Color.white;
            }

            return GetPlayerColor(GetPlayerType(player));
        }

        public static Color GetPlayerColor(PlayerType playerType)
        {
            if (Instance == null) return Color.white;

            return Instance.playerColors.TryGetValue(playerType, out Color color) ? color : Color.white;
        }

        /// <summary>
        /// Name shown for a player. Online it's the Photon Player nickname; offline all local players
        /// share the same Photon Player, so the name is the PlayerType itself ("Player1", "Player2"...).
        /// </summary>
        public static string GetNickname(Player owner, PlayerType playerType)
        {
            if (PhotonHandlers.IsOffline || owner == null) return playerType.ToString();

            return owner.NickName;
        }

        private void SetPlayerType(Player player, PlayerType playerType)
        {
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsConnectedAndReady) return;

            player.SetCustomProperties(new Hashtable { { PlayerTypeKey, playerType } });
        }
        
        public static bool IsPlayerOutOfLives(Player player)
        {
            if (player == null) return false;

            return player.CustomProperties.TryGetValue(PlayerOutOfLivesKey, out var isOutOfLives) && (bool)isOutOfLives;
        }

        /// <summary>
        /// Local character: checks the lives of the local player who owns it.
        /// Remote character (online): checks the owner's Custom Property.
        /// </summary>
        public bool IsOutOfLives(PlayerCharacter playerCharacter)
        {
            if (playerCharacter == null) return false;

            if (playerCharacter.photonView.IsMine)
            {
                LocalPlayerSlot localPlayer = GetLocalPlayer(playerCharacter.PlayerType);
                return localPlayer != null && localPlayer.IsOutOfLives;
            }

            return IsPlayerOutOfLives(playerCharacter.Owner);
        }

        public List<PlayerCharacter> CheckIfIsThereAnyPlayersOutOfLives()
        {
            List<PlayerCharacter> outOfLivesPlayers = new List<PlayerCharacter>();

            PlayerCharacter[] charactersInTheScene = GameObject.FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None);

            for (var i = 0; i < charactersInTheScene.Length; i++)
            {
                if (IsOutOfLives(charactersInTheScene[i]))
                {
                    outOfLivesPlayers.Add(charactersInTheScene[i]);
                }
            }

            return outOfLivesPlayers;
        }

        /// <summary>Master's reply to RpcRegisterPlayer: this client's main player receives their PlayerType.</summary>
        [PunRPC]
        private void RpcSpawnPlayerCharacter(PlayerType playerType)
        {
            if (bDebugMode)
                Debug.Log("GameMode.RpcSpawnPlayerCharacter: received player type " + playerType + " for player " +
                          PhotonNetwork.LocalPlayer.NickName);

            _primaryLocalPlayer.PlayerType = playerType;

            SpawnPlayerCharacter(_primaryLocalPlayer);
        }

        private void SpawnPlayerCharacter(LocalPlayerSlot localPlayer)
        {
            PlayerType playerType = localPlayer.PlayerType;

            Vector3 playerSpawnPosition = playerSpawnLocations[playerType].position;

            // With no lives the body stays in the scene (waiting for the medkit). If it still exists, revive it instead of creating another.
            PlayerCharacter playerCharacter = GameObject.FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None)
                .FirstOrDefault(pc => pc.photonView.IsMine && pc.PlayerType == playerType);

            if (playerCharacter == null)
            {
                // The PlayerType goes in InstantiationData so every client knows whose character it is
                // (in local multiplayer several characters share the same Photon owner).
                object[] instantiationData = { (int)playerType };

                playerCharacter = PhotonNetwork
                    .Instantiate(_playerCharacters[playerType].name, playerSpawnPosition, Quaternion.identity, 0, instantiationData)
                    .GetComponent<PlayerCharacter>();
            }
            else
            {
                playerCharacter.RessurectPlayer();
            }

            localPlayer.Character = playerCharacter;

            if (localPlayer.Controller != null)
                localPlayer.Controller.Possess(playerCharacter);

            OnPlayerCharacterSpawned?.Invoke(localPlayer);

            SetPlayerCharactersAlive(_playerCharactersAlive + 1);

            playerCharacter.OnPlayerDeath += OnPlayerDestroyed;
        }

        private void SetPlayerCharactersAlive(int count)
        {
            _playerCharactersAlive = count;
            _photonView.RPC(nameof(RpcReplicatePlayerCharactersAlive), RpcTarget.All, _playerCharactersAlive);

            UpdateHordePausedWhileNobodyAlive();
        }

        /// <summary>
        /// With a single client in the room (offline or alone online), the horde stops while no character
        /// is alive (waiting for respawn) and moves again when someone spawns. In local multiplayer, it only stops
        /// when ALL local players are dead.
        /// </summary>
        private void UpdateHordePausedWhileNobodyAlive()
        {
            if (!_mosquitosHordeInTheScene || PhotonNetwork.CurrentRoom == null) return;
            if (PhotonNetwork.CurrentRoom.PlayerCount != 1) return;

            // On Game Over the horde stops itself (RpcReplicateGameOver); it must not start moving again.
            // During "Continue?" it stays stopped until the continue (someone may respawn in the meantime).
            if (_currentGameState == GameState.GameOver || _currentGameState == GameState.ContinuePrompt) return;

            _mosquitosHordeInTheScene.stopMovement = _playerCharactersAlive <= 0;
        }

        /// <summary>
        /// How many players take part in the match. Online: players in the room.
        /// Offline: local players (all share the same Photon Player).
        /// </summary>
        private int ParticipantCount
        {
            get
            {
                if (PhotonHandlers.IsOffline)
                    return _localPlayers.Count(localPlayer => localPlayer.PlayerType != PlayerType.None);

                return PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.PlayerCount : 0;
            }
        }

        [PunRPC]
        private void RpcReplicatePlayerCharactersAlive(int count)
        {
            _playerCharactersAlive = count;
        }

        public override void OnPlayerEnteredRoom(Player newPlayer)
        {
            if (!PhotonNetwork.IsMasterClient) return;

            photonView.RPC(nameof(RpcReplicateWaveStatus), newPlayer, _currentWave, _hordesSpawnedInCurrentWave, _continuesLeft);

            photonView.RPC(nameof(RpcReplicatePlayerCharactersAlive), newPlayer, _playerCharactersAlive);
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            // When the master leaves, the new master is already the MasterClient here.
            if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;

            // Whoever left doesn't decrement their own counter, so fix it here:
            // there can't be more living characters than remaining players with lives.
            int playersWithLives = PhotonNetwork.CurrentRoom.Players.Values.Count(p => !IsPlayerOutOfLives(p));
            if (_playerCharactersAlive > playersWithLives)
                SetPlayerCharactersAlive(playersWithLives);

            CheckIfAllPlayersAreOutOfLives();
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            base.OnMasterClientSwitched(newMasterClient);

            // The "Continue?" countdown runs on the master: if it left in the middle of it, the new master continues from where it stopped.
            if (PhotonNetwork.IsMasterClient && _currentGameState == GameState.ContinuePrompt && _continueCountdownRoutine == null)
                _continueCountdownRoutine = StartCoroutine(ContinueCountdownRoutine());
        }

        /// <summary>
        /// Only the master decides. Game over if no player still in the room has lives.
        /// </summary>
        private void CheckIfAllPlayersAreOutOfLives()
        {
            if (!PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return;
            if (_currentGameState != GameState.InProgress) return;

            // Offline all players are local (and share the same Photon Player), so check the slots.
            bool anyPlayerWithLives = PhotonHandlers.IsOffline
                ? _localPlayers.Any(localPlayer => !localPlayer.IsOutOfLives)
                : PhotonNetwork.CurrentRoom.Players.Values.Any(p => !IsPlayerOutOfLives(p));
            if (anyPlayerWithLives) return;

            if (bDebugMode)
                Debug.Log("GameMode.CheckIfAllPlayersAreOutOfLives: no player with lives left in the room -> Game Over");

            RequestGameOver(GameOverReason.AllPlayersDied);
        }

        /// <summary>
        /// Master only. Every Game Over situation goes through here: if the team still has continues,
        /// it opens the "Continue?" instead of ending the match.
        /// </summary>
        private void RequestGameOver(GameOverReason reason)
        {
            if (!PhotonNetwork.IsMasterClient) return;
            // Also prevents a second request (another mosquito touching the limit, someone dying during "Continue?"...).
            if (_currentGameState != GameState.InProgress) return;

            if (_continuesLeft > 0)
                _photonView.RPC(nameof(RpcStartContinuePrompt), RpcTarget.All, reason);
            else
                _photonView.RPC(nameof(RpcGameOver), RpcTarget.All, reason);
        }

        [PunRPC]
        private void RpcStartContinuePrompt(GameOverReason reason)
        {
            _currentGameState = GameState.ContinuePrompt;
            _pendingGameOverReason = reason;
            _continueCountdown = continueCountdownDuration;

            if (bDebugMode)
                Debug.Log($"GameMode.RpcStartContinuePrompt: {reason} | continues left: {_continuesLeft}");

            // The horde stops advancing (and shooting: MosquitoFire ignores it with stopMovement).
            SetAllHordesStopped();

            CancelInvoke(nameof(SpawnPickup));
            CancelInvoke(nameof(SpawnDengueSource));

            OnContinuePromptStarted?.Invoke(_continueCountdown, _continuesLeft);

            if (PhotonNetwork.IsMasterClient)
                _continueCountdownRoutine = StartCoroutine(ContinueCountdownRoutine());
        }

        /// <summary>Master only: counts down to 0 and, if nobody continues, it's Game Over.</summary>
        private IEnumerator ContinueCountdownRoutine()
        {
            while (_continueCountdown > 0)
            {
                yield return new WaitForSeconds(1f);
                _photonView.RPC(nameof(RpcReplicateContinueCountdown), RpcTarget.All, _continueCountdown - 1);
            }

            yield return new WaitForSeconds(1f);

            _continueCountdownRoutine = null;
            _photonView.RPC(nameof(RpcGameOver), RpcTarget.All, _pendingGameOverReason);
        }

        [PunRPC]
        private void RpcReplicateContinueCountdown(int countdown)
        {
            _continueCountdown = countdown;
            OnContinueCountdownChanged?.Invoke(_continueCountdown);
        }

        /// <summary>"Continue" button (any player, from any client). The master decides.</summary>
        public void RequestContinue()
        {
            if (!CanContinue) return;

            _photonView.RPC(nameof(RpcRequestContinue), RpcTarget.MasterClient);
        }

        [PunRPC]
        private void RpcRequestContinue()
        {
            // Two players pressing at the same time, or the request arriving after 0: only the first one counts.
            if (!PhotonNetwork.IsMasterClient || !CanContinue) return;

            StopContinueCountdown();

            _photonView.RPC(nameof(RpcContinue), RpcTarget.All, _continuesLeft - 1);
        }

        [PunRPC]
        private void RpcContinue(int continuesLeft)
        {
            _continuesLeft = continuesLeft;

            // Leave ContinuePrompt right here (blocks another continue); StartWaveCountdown confirms Countdown on everyone.
            _currentGameState = GameState.Countdown;

            if (bDebugMode)
                Debug.Log($"GameMode.RpcContinue: continues left: {_continuesLeft}");

            OnContinuePromptClosed?.Invoke();

            // The wave restarts from zero on the countdown: nothing pending from the previous attempt may fire.
            CancelInvoke(nameof(SpawnHorde));
            CancelInvoke(nameof(SpawnMosquitoQueen));
            CancelInvoke(nameof(SpawnPickup));
            CancelInvoke(nameof(SpawnDengueSource));

            UnsubscribeFromEnemiesInTheScene();

            if (PhotonNetwork.IsMasterClient)
                DiscardEnemiesAndDengueSources();

            // Everyone comes back with the starting lives; the score stays as it is.
            foreach (var localPlayer in _localPlayers.ToList())
            {
                if (localPlayer.PlayerType == PlayerType.None) continue;

                if (localPlayer.IsOutOfLives)
                    RespawnOutOfLivesPlayer(localPlayer); // already comes back with startingLives
                else
                    SetLives(localPlayer, startingLives); // alive, or waiting for respawn (their PlayerDeathCooldown keeps running)
            }

            // Same wave, starting from the horde where it stopped (or the queen), with the usual 3-2-1 countdown.
            if (PhotonNetwork.IsMasterClient)
                StartCoroutine(StartWaveCountdown());
        }

        private void StopContinueCountdown()
        {
            if (_continueCountdownRoutine == null) return;

            StopCoroutine(_continueCountdownRoutine);
            _continueCountdownRoutine = null;
        }

        private static void SetAllHordesStopped()
        {
            foreach (var horde in FindObjectsByType<MosquitosHorde>(FindObjectsSortMode.None))
                horde.stopMovement = true;
        }

        private void UnsubscribeFromEnemiesInTheScene()
        {
            if (_mosquitosHordeInTheScene)
            {
                _mosquitosHordeInTheScene.AllMosquitosDestroyedEvent -= HordeKilled;
                _mosquitosHordeInTheScene.OnMosquitoKilled -= MosquitoKilled;
            }

            if (_mosquitoQueenInTheScene)
            {
                _mosquitoQueenInTheScene.MosquitoQueenDeathEvent -= WaveCompleted;
                _mosquitoQueenInTheScene.OnMosquitoKilled -= MosquitoKilled;
            }

            _mosquitosHordeInTheScene = null;
            _mosquitoQueenInTheScene = null;
        }

        /// <summary>
        /// Master only. Continue: gets rid of the hordes, queen and dengue breeding sites from the previous attempt,
        /// without awarding points or playing the "dead" sounds.
        /// </summary>
        private void DiscardEnemiesAndDengueSources()
        {
            foreach (var horde in FindObjectsByType<MosquitosHorde>(FindObjectsSortMode.None))
                horde.Discard();

            foreach (var queen in FindObjectsByType<MosquitoQueen>(FindObjectsSortMode.None))
                queen.Discard();

            // The breeding sites point to the old horde (they spawn mosquitoes into it), so they go too.
            foreach (var dengueSource in FindObjectsByType<DengueSource>(FindObjectsSortMode.None))
            {
                dengueSource.OnDengueSourceDestroyed -= OnDengueSourceDestroyed;
                dengueSource.Discard();
            }

            _dengueSourcesInScene = 0;
        }

        [PunRPC]
        private void RpcReplicateWaveStatus(int waveNumber, int hordesSpawned, int continuesLeft)
        {
            _currentWave = waveNumber;
            _hordesSpawnedInCurrentWave = hordesSpawned;
            _continuesLeft = continuesLeft;
        }

        public void StartWave()
        {
            if (!PhotonNetwork.IsMasterClient || _currentGameState != GameState.WaitingForPlayers) return;

            PhotonNetwork.CurrentRoom.IsOpen = false;

            StartCoroutine(StartWaveCountdown());
        }

        private IEnumerator StartWaveCountdown()
        {
            _gameCountdown = startGameDelay + 1;

            OnGameCooldownChanged?.Invoke(_gameCountdown);
            while (_gameCountdown > -1)
            {
                photonView.RPC(nameof(RpcReplicateGameCooldown), RpcTarget.All, --_gameCountdown);
                yield return new WaitForSeconds(1.0f);
            }

            SpawnWaveEnemies();
        }

        /// <summary>
        /// Start of the wave: the first horde. After a continue: the horde where the team stopped,
        /// or the queen if all the wave's hordes had already been defeated.
        /// </summary>
        private void SpawnWaveEnemies()
        {
            if (_hordesSpawnedInCurrentWave >= hordesPerWave)
                SpawnMosquitoQueen();
            else
                SpawnHorde();
        }

        [PunRPC]
        private void RpcReplicateGameCooldown(int countdown)
        {
            _gameCountdown = countdown;

            if (_gameCountdown > -1)
            {
                _currentGameState = GameState.Countdown;

                GameManager.Instance.AudioManager.MusicFadeOut(_gameCountdown);

                OnGameCooldownChanged?.Invoke(_gameCountdown);

                if (bDebugMode)
                    Debug.Log($"GameMode.StartGameContdown: {_gameCountdown}");

                return;
            }

            if (bDebugMode)
                Debug.Log("GameMode.StartGameContdown: Game Started");

            _currentGameState = GameState.InProgress;

            WaveStartedEvent?.Invoke(_currentWave);
            
            GameManager.Instance.AudioManager.PlayMusic(battleMusic, bLoop: true, 1f, 0.8f);

            InvokePickupSpawn();
            InvokeDengueSourceSpawn();
        }

        private void SpawnHorde()
        {
            if (!PhotonNetwork.IsMasterClient) return;
            // Horde defeated during "Continue?": the next one only spawns after the continue (SpawnWaveEnemies).
            if (_currentGameState == GameState.ContinuePrompt) return;

            _mosquitosHordeInTheScene = PhotonNetwork
                .InstantiateRoomObject(mosquitosHordePrefab.name, mosquitosHordePrefab.transform.position,
                    Quaternion.identity).GetComponent<MosquitosHorde>();
            _photonView.RPC(nameof(RpcSubscribeToMosquitosHordeEvents), RpcTarget.All);
        }

        public MosquitosHorde QueenSpawnHorde(MosquitoQueen mosquitoQueen)
        {
            if (!PhotonNetwork.IsMasterClient) return null;

            _mosquitosHordeInTheScene = PhotonNetwork
                .InstantiateRoomObject(mosquitosHordePrefab.name, mosquitoQueen.transform.position,
                    Quaternion.identity).GetComponent<MosquitosHorde>();

            _photonView.RPC(nameof(RpcSubscribeToMosquitosHordeEvents), RpcTarget.All);

            return _mosquitosHordeInTheScene;
        }

        [PunRPC]
        private void RpcSubscribeToMosquitosHordeEvents()
        {
            if (!_mosquitosHordeInTheScene)
                _mosquitosHordeInTheScene = FindAnyObjectByType<MosquitosHorde>();

            _mosquitosHordeInTheScene.AllMosquitosDestroyedEvent += HordeKilled;
            _mosquitosHordeInTheScene.OnMosquitoKilled += MosquitoKilled;

            // Queen's horde spawning during "Continue?": it spawns already stopped.
            if (_currentGameState == GameState.ContinuePrompt)
                _mosquitosHordeInTheScene.stopMovement = true;

            // New horde spawning while everyone waits for respawn: it spawns already stopped.
            UpdateHordePausedWhileNobodyAlive();
        }

        private void MosquitoKilled(int playerID, int points)
        {
            AddScoreToPlayer(playerID, points);
        }

        private void OnDengueSourceDestroyed(DengueSource dengueSource, int playerID, int points)
        {
            dengueSource.OnDengueSourceDestroyed -= OnDengueSourceDestroyed;
            _dengueSourcesInScene--;

            AddScoreToPlayer(playerID, points);

            //restart dengue source spawn timer
            CancelInvoke(nameof(SpawnDengueSource));
            InvokeDengueSourceSpawn();
        }

        private void AddScoreToPlayer(int playerID, int points)
        {
            OnAddScoreToPlayer?.Invoke(playerID, points);
            
            if (!PhotonNetwork.IsMasterClient || playerID == -1) return;

            if (bDebugMode)
                Debug.Log($"GameMode.MosquitoKilled: Player {playerID} killed an invader for {points} points");

            if (PhotonHandlers.IsOffline)
            {
                LocalPlayerSlot localPlayer = GetLocalPlayer(PlayerIds.TypeOf(playerID));
                if (localPlayer == null) return;

                localPlayer.Score += points;
                OnScoreChanged?.Invoke();
                return;
            }

            Player player = PhotonNetwork.CurrentRoom.GetPlayer(PlayerIds.ActorOf(playerID));
            if (player == null) return;

            var playerScore = GetPlayerScore(player) + points;
            SetPlayerScore(player, playerScore);
        }

        public void AddScoreToAllPlayers(int points)
        {
            if (!PhotonNetwork.IsMasterClient) return;

            if (PhotonHandlers.IsOffline)
            {
                foreach (var localPlayer in _localPlayers)
                {
                    localPlayer.Score += points;
                    OnAddScoreToPlayer?.Invoke(localPlayer.PlayerId, points);
                }

                OnScoreChanged?.Invoke();
                return;
            }

            foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
            {
                var playerScore = GetPlayerScore(player) + points;
                SetPlayerScore(player, playerScore);
                OnAddScoreToPlayer?.Invoke(PlayerIds.Make(player.ActorNumber, GetPlayerType(player)), points);
            }
        }

        public readonly struct ScoreboardEntry
        {
            public readonly string Nickname;
            public readonly PlayerType PlayerType;
            public readonly int Score;

            public ScoreboardEntry(string nickname, PlayerType playerType, int score)
            {
                Nickname = nickname;
                PlayerType = playerType;
                Score = score;
            }
        }

        /// <summary>All players in the match with their scores (unsorted). Used on the Game Over screen.</summary>
        public List<ScoreboardEntry> GetScoreboard()
        {
            var entries = new List<ScoreboardEntry>();

            if (PhotonHandlers.IsOffline)
            {
                foreach (var localPlayer in _localPlayers)
                    entries.Add(new ScoreboardEntry(localPlayer.Nickname, localPlayer.PlayerType, localPlayer.Score));

                return entries;
            }

            foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
                entries.Add(new ScoreboardEntry(player.NickName, GetPlayerType(player), GetPlayerScore(player)));

            return entries;
        }

        public static int GetPlayerScore(Player player)
        {
            if (player.CustomProperties.TryGetValue(PlayerScoreKey, out var index))
            {
                return (int)index;
            }

            Debug.LogError("GameMode.GetPlayerScore: Player " + player.NickName +
                           " does not have a PlayerScore custom property. This should not happen.");
            return 0;
        }

        private void SetPlayerScore(Player player, int score)
        {
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsConnectedAndReady) return;

            player.SetCustomProperties(new Hashtable { { PlayerScoreKey, score } });
        }

        private void HordeKilled()
        {
            if (bDebugMode)
                Debug.Log("GameMode.HordeKilled");

            if (_hordesSpawnedInCurrentWave == hordesPerWave) return;

            _hordesSpawnedInCurrentWave++;
            OnHordeProgressChanged?.Invoke(HordeProgressPercentage);

            if (_hordesSpawnedInCurrentWave >= hordesPerWave)
            {
                Invoke(nameof(SpawnMosquitoQueen), 3f);
            }
            else
            {
                Invoke(nameof(SpawnHorde), intervalBetweenHordes);
            }
        }

        private void SpawnMosquitoQueen()
        {
            if (!PhotonNetwork.IsMasterClient) return;
            if (_currentGameState == GameState.ContinuePrompt) return;

            var mosquitoQueen = PhotonNetwork
                .InstantiateRoomObject(mosquitoQueenPrefab.name, mosquitoQueenPrefab.transform.position,
                    Quaternion.identity).GetComponent<MosquitoQueen>();

            _mosquitoQueenInTheScene = mosquitoQueen;

            _photonView.RPC(nameof(RpcSubscribeToQueenDeathEvent), RpcTarget.All);
        }

        [PunRPC]
        private void RpcSubscribeToQueenDeathEvent()
        {
            if (_mosquitoQueenInTheScene == null)
                _mosquitoQueenInTheScene = FindAnyObjectByType<MosquitoQueen>();

            _mosquitoQueenInTheScene.MosquitoQueenDeathEvent += WaveCompleted;

            _mosquitoQueenInTheScene.OnMosquitoKilled += MosquitoKilled;

            if (bDebugMode)
                Debug.Log("GameMode.RpcSubscribeToQueenDeathEvent: Subscribed to MosquitoQueenDeathEvent");
        }

        private void WaveCompleted()
        {
            if (bDebugMode)
                Debug.Log("GameMode.WaveCompleted");

            _mosquitoQueenInTheScene.MosquitoQueenDeathEvent -= WaveCompleted;
            _mosquitoQueenInTheScene.OnMosquitoKilled -= MosquitoKilled;
            _mosquitoQueenInTheScene = null;

            // A shot already in the air killed the queen with "Continue?" open: the wave was won, no Game Over.
            if (_currentGameState == GameState.ContinuePrompt)
            {
                StopContinueCountdown();
                OnContinuePromptClosed?.Invoke();
            }

            _hordesSpawnedInCurrentWave = 0;

            if(PhotonNetwork.IsMasterClient)
                photonView.RPC(nameof(RpcRespawnDeadPlayer), RpcTarget.All);

            WaveCompletedEvent?.Invoke(_currentWave);

            _currentWave++;

            PhotonNetwork.CurrentRoom.IsOpen = true;

            _currentGameState = GameState.WaitingForPlayers;

            CancelInvoke(nameof(SpawnPickup));
            CancelInvoke(nameof(SpawnDengueSource));
            photonView.RPC(nameof(RpcReplicateUnsubscribeFromMosquitosHordeEvents), RpcTarget.All);
            
            GameManager.Instance.AudioManager.StopMusic();
            GameManager.Instance.AudioManager.PlayMusic(awaitingPlayersMusic, bLoop: true, 3f);
        }

        /// <summary>Medkit: revives the owner of the dead character (out of lives).</summary>
        public void RequestRespawnDeadPlayer(PlayerCharacter deadCharacter)
        {
            if (deadCharacter == null) return;

            if (deadCharacter.photonView.IsMine)
            {
                // Local player (includes offline local multiplayer): revive directly.
                LocalPlayerSlot localPlayer = GetLocalPlayer(deadCharacter.PlayerType);
                if (localPlayer != null)
                    RespawnOutOfLivesPlayer(localPlayer);
            }
            else
            {
                photonView.RPC(nameof(RpcRespawnDeadPlayer), deadCharacter.Owner);
            }
        }

        /// <summary>Revives every player on this client who is out of lives.</summary>
        [PunRPC]
        private void RpcRespawnDeadPlayer()
        {
            // Copy: the spawn fires events that may modify the list in the future.
            foreach (var localPlayer in _localPlayers.ToList())
                RespawnOutOfLivesPlayer(localPlayer);
        }

        private void RespawnOutOfLivesPlayer(LocalPlayerSlot localPlayer)
        {
            if (!localPlayer.IsOutOfLives || localPlayer.PlayerType == PlayerType.None) return;

            SetLives(localPlayer, startingLives);

            SpawnPlayerCharacter(localPlayer);
        }

        [PunRPC]
        private void RpcReplicateUnsubscribeFromMosquitosHordeEvents()
        {
            _mosquitosHordeInTheScene.AllMosquitosDestroyedEvent -= HordeKilled;
            _mosquitosHordeInTheScene.OnMosquitoKilled -= MosquitoKilled;
        }

        public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
        {
            // if the changed property is the PlayerScoreKey, invoke the OnScoreChanged event
            if (changedProps.ContainsKey(PlayerScoreKey))
            {
                // Online, the local player's score is written by the master to the Custom Property; copy it to the slot.
                if (targetPlayer.IsLocal && _primaryLocalPlayer != null && !PhotonHandlers.IsOffline)
                    _primaryLocalPlayer.Score = GetPlayerScore(targetPlayer);

                OnScoreChanged?.Invoke();
            }

            // Someone ran out of lives: the master checks whether anyone still has lives left.
            if (changedProps.ContainsKey(PlayerOutOfLivesKey))
            {
                CheckIfAllPlayersAreOutOfLives();
            }
        }

        private void OnMosquitosReachedLimit()
        {
            if (!PhotonNetwork.IsMasterClient) return;

            if (bDebugMode)
                Debug.Log("GameMode.OnInvadersReachedLimit");

            // Every mosquito that touches the limit fires this; RequestGameOver only accepts the first one.
            RequestGameOver(GameOverReason.MosquitosReachedLimit);
        }

        private void OnPlayerDestroyed(PlayerCharacter playerCharacterDestroyed)
        {
            if (!bIsRunning) return;

            if (bDebugMode)
                Debug.Log("GameMode.OnPlayerDestroyed");

            playerCharacterDestroyed.OnPlayerDeath -= OnPlayerDestroyed;

            LocalPlayerSlot localPlayer = GetLocalPlayer(playerCharacterDestroyed.PlayerType);
            if (localPlayer == null) return;

            if (localPlayer.Controller != null)
                localPlayer.Controller.UnPossess();

            // On Game Over every character dies (PlayerCharacter.OnGameOver): it's not a "real" death,
            // it doesn't take a life or trigger respawn/medkit notices.
            if (_currentGameState == GameState.GameOver) return;

            SetLives(localPlayer, localPlayer.Lives - 1);

            SetPlayerCharactersAlive(_playerCharactersAlive - 1);

            if(localPlayer.IsOutOfLives)
                _photonView.RPC(nameof(RpcOnPlayerOutOfLives), RpcTarget.All);

            // The game over decision belongs to the master (also called in OnPlayerPropertiesUpdate/OnPlayerLeftRoom).
            // SetLives already updated the local player's PlayerOutOfLives property (online) or the slot (offline),
            // so if the local player is the master the check already sees the new value.
            CheckIfAllPlayersAreOutOfLives();

            if (_currentGameState == GameState.GameOver) return;

            StartCoroutine(PlayerDeathCooldown(localPlayer));
        }

        private void SetAllLocalPlayersOutOfLives()
        {
            foreach (var localPlayer in _localPlayers)
                SetLives(localPlayer, 0);
        }

        [PunRPC]
        private void RpcOnPlayerOutOfLives()
        {
            List<PlayerCharacter> outOfLivesPlayers = CheckIfIsThereAnyPlayersOutOfLives();
            
            OnPlayerOutOfLives?.Invoke(outOfLivesPlayers);
        }

        [PunRPC]
        private void RpcGameOver(GameOverReason reason)
        {
            // State first: zeroing the lives fires OnPlayerPropertiesUpdate -> CheckIfAllPlayersAreOutOfLives,
            // which must not trigger a second game over.
            _currentGameState = GameState.GameOver;

            if (bDebugMode)
                Debug.Log("General GameOver. Closing room.");

            if (PhotonNetwork.CurrentRoom.IsOpen)
                PhotonNetwork.CurrentRoom.IsOpen = false;

            MosquitosLimit.OnMosquitosReachedLimit -= OnMosquitosReachedLimit;

            if (_mosquitosHordeInTheScene)
                _mosquitosHordeInTheScene.OnMosquitoKilled -= MosquitoKilled;

            if (reason == GameOverReason.MosquitosReachedLimit)
                OnPlayerCharacterSpawned = null;

            SetAllLocalPlayersOutOfLives();

            StopAllCoroutines();
            _continueCountdownRoutine = null;
            CancelInvoke(nameof(SpawnPickup));
            CancelInvoke(nameof(SpawnDengueSource));
            CancelInvoke(nameof(SpawnHorde));
            CancelInvoke(nameof(SpawnMosquitoQueen));

            GameManager.Instance.AudioManager.StopMusic();
            GameManager.Instance.AudioManager.PlayMusic(gameOverMusic);
            
            GameOverEvent?.Invoke(reason);
        }

        private IEnumerator PlayerDeathCooldown(LocalPlayerSlot localPlayer)
        {
            if (localPlayer.IsOutOfLives)
                yield break;

            yield return new WaitForSeconds(playerDeathCooldown);

            // The player may have left the match during the cooldown.
            if (!_localPlayers.Contains(localPlayer)) yield break;

            SpawnPlayerCharacter(localPlayer);
        }

        /// <summary>1UP: +1 life for the local player who owns the character that picked up the pickup.</summary>
        public void AddExtraLife(PlayerType playerType)
        {
            LocalPlayerSlot localPlayer = GetLocalPlayer(playerType);
            if (localPlayer == null) return;

            SetLives(localPlayer, localPlayer.Lives + 1);
        }

        private void InvokePickupSpawn()
        {
            PickupSpawnSettings spawnSettings = GetCurrentPickupSpawnSettings();

            Invoke(nameof(SpawnPickup),
                UnityEngine.Random.Range(spawnSettings.MinSpawnInterval, spawnSettings.MaxSpawnInterval));
        }

        private PickupSpawnSettings GetCurrentPickupSpawnSettings()
        {
            switch (_playerCharactersAlive)
            {
                case 1:
                    return pickupSpawnSettingsWith1CharacterAlive;
                case 2:
                    return pickupSpawnSettingsWith2CharactersAlive;
                case 3:
                    return pickupSpawnSettingsWith3CharactersAlive;
                default:
                    return pickupSpawnSettingsWith1CharacterAlive;
            }
        }

        private void SpawnPickup()
        {
            // Outside the wave (Continue?, Game Over) the spawn chain stops; the next countdown turns it back on.
            if (_currentGameState != GameState.InProgress) return;

            PickupSpawnSettings spawnSettings = GetCurrentPickupSpawnSettings();

            if (PhotonNetwork.IsMasterClient)
            {
                var randomPickupPrefab = ChooseARandomPickup();

                Vector3 randomPosition;
                do
                {
                    var randomX =
                        UnityEngine.Random.Range(pickupsSpawnArea.bounds.min.x, pickupsSpawnArea.bounds.max.x);
                    var randomY =
                        UnityEngine.Random.Range(pickupsSpawnArea.bounds.min.y, pickupsSpawnArea.bounds.max.y);
                    randomPosition = new Vector3(randomX, randomY, 0f);
                } while (CheckIfPlayerOrDengueSourceIsAround(randomPosition, radiusCheckPlayerPickup));

                PhotonNetwork.InstantiateRoomObject(randomPickupPrefab.name, randomPosition, Quaternion.identity);

                _lastPickupTypeSpawned = randomPickupPrefab.Type;
            }

            InvokePickupSpawn();
        }

        private Pickup ChooseARandomPickup(Pickup.PickupType[] excludedPickupTypes = null)
        {
            Pickup chosenPickupPrefab;
            bool isOfExcludedType;

            do
            {
                var randomPickupIndex = UnityEngine.Random.Range(0, pickupPrefabs.Length);
                chosenPickupPrefab = pickupPrefabs[randomPickupIndex];
                isOfExcludedType = excludedPickupTypes != null && excludedPickupTypes.Contains(chosenPickupPrefab.Type);
            } while (chosenPickupPrefab.Type == _lastPickupTypeSpawned || isOfExcludedType ||
                     !CanSpawnPickup(chosenPickupPrefab.Type));

            return chosenPickupPrefab;
        }

        private bool CanSpawnPickup(Pickup.PickupType pickupType)
        {
            if (pickupType == Pickup.PickupType._1UP)
            {
                var spawnSettings = GetCurrentPickupSpawnSettings();
                var chance = UnityEngine.Random.Range(0, 100);
                return chance < spawnSettings.OneUpSpawnChance;
            }

            if (pickupType == Pickup.PickupType.Medkit)
            {
                // Medkit only makes sense with more than one player (online or local) and with someone dead.
                int participants = ParticipantCount;
                if (participants <= 1)
                    return false;

                bool conditionToSpawnMedkit = _playerCharactersAlive < participants;

                var spawnSettings = GetCurrentPickupSpawnSettings();
                var chance = UnityEngine.Random.Range(0, 100);
                
                return conditionToSpawnMedkit && chance < spawnSettings.MedkitSpawnChance;
            }

            if (pickupType == Pickup.PickupType.Toolbox)
            {
                if (!BarriersManager.IsAnyBarrierDestroyed()) return false;

                var spawnSettings = GetCurrentPickupSpawnSettings();
                var chance = UnityEngine.Random.Range(0, 100);
                return chance < spawnSettings.ToolboxSpawnChance;
            }

            return true;
        }

        private void InvokeDengueSourceSpawn()
        {
            DengueSourceSpawnSettings spawnSettings = GetCurrentDengueSourceSpawnSettings();

            Invoke(nameof(SpawnDengueSource),
                UnityEngine.Random.Range(spawnSettings.MinSpawnInterval, spawnSettings.MaxSpawnInterval));
        }

        private DengueSourceSpawnSettings GetCurrentDengueSourceSpawnSettings()
        {
            switch (_playerCharactersAlive)
            {
                case 1:
                    return dengueSourceSpawnSettingsWith1CharacterAlive;
                case 2:
                    return dengueSourceSpawnSettingsWith2CharactersAlive;
                case 3:
                    return dengueSourceSpawnSettingsWith3CharactersAlive;
                default:
                    return dengueSourceSpawnSettingsWith1CharacterAlive;
            }
        }

        private void SpawnDengueSource()
        {
            if (_currentGameState != GameState.InProgress) return;

            if (_dengueSourcesInScene >= GetCurrentDengueSourceSpawnSettings().MaxDengueSourcesInScene)
            {
                InvokeDengueSourceSpawn();
                return;
            }

            DengueSourceSpawnSettings spawnSettings = GetCurrentDengueSourceSpawnSettings();
            if (PhotonNetwork.IsMasterClient)
            {
                Vector3 randomPosition;

                if (bDebugMode)
                    Debug.Log("GameMode.SpawnDengueSource: Finding random position for dengue source spawn.");
                do
                {
                    var randomX = UnityEngine.Random.Range(dengueSourceSpawnArea.bounds.min.x,
                        dengueSourceSpawnArea.bounds.max.x);
                    var randomY = UnityEngine.Random.Range(dengueSourceSpawnArea.bounds.min.y,
                        dengueSourceSpawnArea.bounds.max.y);
                    randomPosition = new Vector3(randomX, randomY, 0f);
                } while (CheckIfPlayerOrDengueSourceIsAround(randomPosition, radiusCheckPlayerDengueSource));

                if (bDebugMode)
                    Debug.Log(
                        $"GameMode.SpawnDengueSource: Found valid position for dengue source spawn: {randomPosition}");

                int randomIndex = UnityEngine.Random.Range(0, dengueSourcePrefabs.Length);

                DengueSource dengueSource = PhotonNetwork
                    .InstantiateRoomObject(dengueSourcePrefabs[randomIndex].name, randomPosition, Quaternion.identity)
                    .GetComponent<DengueSource>();
                _dengueSourcesInScene++;

                dengueSource.OnDengueSourceDestroyed += OnDengueSourceDestroyed;
            }

            InvokeDengueSourceSpawn();
        }

        private bool CheckIfPlayerOrDengueSourceIsAround(Vector3 position, float checkRadius)
        {
            Collider2D[] colliders = Physics2D.OverlapCircleAll(position, checkRadius, playerAndDengueSourceLayerMask);

            bool isPlayerOrDengueSourceAround = colliders.Length > 0;

            if (bDebugMode)
            {
                _debugCheckPlayerAround.Add(new DebugPlayerCheck
                {
                    pos = position,
                    checkRadius = checkRadius,
                    isPlayerAround = colliders.Length > 0,
                    timeLimit = Time.time + playerAroundCheckDebugTime
                });
            }

            return isPlayerOrDengueSourceAround;
        }

        public override void OnEnable()
        {
            base.OnEnable();
            
            PhotonHandlers.EndSessionEvent += OnEndSession;
        }

        public override void OnDisable()
        {
            base.OnDisable();
            
            PhotonHandlers.EndSessionEvent -= OnEndSession;
        }
        
        private void OnEndSession()
        {
            // Handle end session logic here
            
            StopAllCoroutines();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            MosquitosLimit.OnMosquitosReachedLimit -= OnMosquitosReachedLimit;

            if (_mosquitosHordeInTheScene == null) return;

            _mosquitosHordeInTheScene.AllMosquitosDestroyedEvent -= WaveCompleted;
            _mosquitosHordeInTheScene.OnMosquitoKilled -= MosquitoKilled;
        }

        private void OnDrawGizmos()
        {
            if (!bDebugMode || _debugCheckPlayerAround == null || _debugCheckPlayerAround.Count == 0) return;

            _debugCheckPlayerAround.RemoveAll(check => Time.time > check.timeLimit);

            for (var i = 0; i < _debugCheckPlayerAround.Count; i++)
            {
                Gizmos.color = _debugCheckPlayerAround[i].isPlayerAround
                    ? colorWhenPlayerAround
                    : colorWhenPlayerNotAround;
                Gizmos.DrawWireSphere(_debugCheckPlayerAround[i].pos, _debugCheckPlayerAround[i].checkRadius);
            }
        }
    }
}

