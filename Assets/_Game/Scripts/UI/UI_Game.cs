using System.Collections;
using System.Collections.Generic;
using _Game.Scripts;
using AYellowpaper.SerializedCollections;
using Photon.Pun;
using Photon.Realtime;
using PixeLadder.EasyTransition;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public class UI_Game : MonoBehaviour, IInRoomCallbacks, IMatchmakingCallbacks
{
    private struct PlayerUIStatus
    {
        public GameObject PlayerUIStatusObject;
        public Image PlayerIcon;
        public TextMeshProUGUI PlayerNicknameText;
        public TextMeshProUGUI ScoreCounterText;
        public TextMeshProUGUI LivesCounterText;
    }
    
    private struct WaveProgressBar
    {
        public Slider WaveSlider;
        public TextMeshProUGUI WaveProgressText;
    }
    
    private struct MatchPreparationUI
    {
        public Button StartGameButton;
        public Image AwaitingHostText;
    }
    
    [Header("UI Elements")]
    public GameObject gameCountDownOverlay;
    public TextMeshProUGUI gameCountdownText;
    public GameObject outOfLives;
    public GameObject stopInvasionWarning;
    public GameObject queenIncoming;
    public GameObject waveCompleted;
    [Tooltip("Aviso 'Press Start to join the game' do multiplayer local (offline). Controlado pelo LocalPlayerJoinListener.")]
    public TextMeshProUGUI joinPromptText;

    [Header("UI Screens")]
    public GameObject gameOverUIScreen;
    public GameObject matchPreparationUIScreen;

    [Header("Wave UI Elements")] 
    public GameObject waveOverlay;
    public TextMeshProUGUI waveCounterText;
    public GameObject waveProgressBarObj;
    [SerializeField, Min(0f)] private float waveProgressBarTweenDuration = 0.25f;
    [SerializeField, Min(0f)] private float waveProgressOverlayTweenDuration = 0.25f;
    [SerializeField, Min(0f)] private Vector3 waveProgressOverlayScale = new Vector3(1.2f, 1.2f, 1.2f);
    
    [Header("Player Status UI Elements")]
    public GameObject statusBarUI;    
    public SerializedDictionary<PlayerType, Sprite> playerIconSprites;
    public SerializedDictionary<int, Sprite> playerRankIconSprites;
    
    [Header("Game Over UI Elements")]
    public TextMeshProUGUI gameOverReasonText;
    public TextMeshProUGUI wavesReachedText;
    public Transform scoreBoardContent;
    
    [Header("Continue UI Elements")]
    [Tooltip("Tela do 'Continue?' (com UIScreen, para o foco do gamepad cair no botão).")]
    public GameObject continueUIScreen;
    public TextMeshProUGUI continueCountdownText;
    public TextMeshProUGUI continuesLeftText;
    public Button continueButton;

    [Header("UI Prefabs")]
    public GameObject playerStatusPrefab;
    public GameObject playerScoreInfoPrefab;
    
    [Header("Events")]
    public UnityEvent onCountdownChanged;

    /// <summary>One Player Status UI per local player (always 1 online; offline 1 per player in local multiplayer).</summary>
    private readonly Dictionary<LocalPlayerSlot, PlayerUIStatus> _localPlayerStatuses = new Dictionary<LocalPlayerSlot, PlayerUIStatus>();
    private bool _bGameIsRunning = false;
    private WaveProgressBar _waveProgressBar;
    private Coroutine _waveProgressBarRoutine;
    private MatchPreparationUI _matchPreparationUI;
    private UIScreen _startWaveScreen;

    private void Awake()
    {
        gameCountDownOverlay.SetActive(false);
        gameCountdownText.enabled = false;
        stopInvasionWarning.SetActive(false);
        waveOverlay.SetActive(false);
        waveCounterText.gameObject.SetActive(false);
        waveProgressBarObj.SetActive(false);
        outOfLives.SetActive(false);

        if (continueUIScreen != null)
            continueUIScreen.SetActive(false);

        if (continueButton != null)
            continueButton.onClick.AddListener(OnContinueButtonClicked);

        _waveProgressBar = new WaveProgressBar
        {
            WaveSlider = waveProgressBarObj.GetComponentInChildren<Slider>(),
            WaveProgressText = waveProgressBarObj.GetComponentInChildren<TextMeshProUGUI>()
        };

        _matchPreparationUI = new MatchPreparationUI
        {
            StartGameButton = matchPreparationUIScreen.transform.GetChild(0).GetComponent<Button>(),
            AwaitingHostText = matchPreparationUIScreen.transform.GetChild(1).GetComponent<Image>()
        };

        _matchPreparationUI.StartGameButton.onClick.AddListener(StartWave);
        _matchPreparationUI.StartGameButton.TryGetComponent(out _startWaveScreen);
    }

    private void Start()
    {
        _bGameIsRunning = true;                
    }

    public void OnJoinedRoom()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(true);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(false);
        }
        else
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(false);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(true);
        }
    }
    
    public void OnMasterClientSwitched(Player newMasterClient)
    {
#if UNITY_EDITOR
        Debug.Log($"Master client switched to: {newMasterClient.NickName} (ActorNumber: {newMasterClient.ActorNumber})");
#endif
        
        if(GameMode.Instance.CurrentGameState != GameMode.GameState.WaitingForPlayers) return;
        
        if(PhotonNetwork.LocalPlayer.ActorNumber == newMasterClient.ActorNumber)
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(true);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(false);
        }
        else
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(false);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(true);
        }
    }

    private void StartWave()
    {
        // With another screen on top (tutorial, pause...) the button can't start the wave.
        if (_startWaveScreen != null && !_startWaveScreen.IsTop) return;

        // The Start/Enter that made someone join the match also arrives here as "Submit": ignore that press.
        if (LocalPlayerJoinListener.JoinedThisFrame) return;

        GameMode.Instance.StartWave();
    }

    private void OnGameCountdownChanged(int countdown)
    {
        if(PhotonHandlers.CanUseNetwork && !PhotonNetwork.IsMasterClient)
            _matchPreparationUI.AwaitingHostText.GetComponent<UIPanelScaleAnimator>().Hide();

        // The wave is starting (for the host and for the clients): hide the mouse cursor until it ends.
        if (countdown >= 0)
            CursorManager.SetHiddenDuringGameplay(true);

        gameCountdownText.enabled = countdown >= 0;
        gameCountDownOverlay.SetActive(countdown >= 0);
        gameCountdownText.text = countdown.ToString();
        
        if(countdown == 0)
        {
            gameCountDownOverlay.SetActive(false);
            stopInvasionWarning.SetActive(true);
            Invoke(nameof(TurnOffStopInvasionWarning), 3f);
        }
        
        if(countdown != 3 && countdown > 0)
        {
            onCountdownChanged?.Invoke();
        }
    }
    
    private void TurnOffStopInvasionWarning()
    {
        stopInvasionWarning.GetComponent<UIPanelScaleAnimator>().Hide();
    }

    private void OnWaveCompleted(int waveNumber)
    {
        waveCompleted.SetActive(true);

        Invoke(nameof(HideWaveCompleted), 3f);
    }

    private void HideWaveCompleted()
    {
        waveCompleted.GetComponent<UIPanelScaleAnimator>().Hide();
        matchPreparationUIScreen.SetActive(true);
        CursorManager.SetHiddenDuringGameplay(false);
    }

    private void UpdateScore()
    {
        foreach (var (localPlayer, playerStatus) in _localPlayerStatuses)
        {
            if (playerStatus.ScoreCounterText != null)
                playerStatus.ScoreCounterText.text = localPlayer.Score.ToString();
        }
    }

    private void OnLivesChanged(LocalPlayerSlot localPlayer)
    {
        UpdateOutOfLivesWarning();

        if (!_localPlayerStatuses.TryGetValue(localPlayer, out PlayerUIStatus playerStatus) ||
            playerStatus.LivesCounterText == null) return;

        playerStatus.LivesCounterText.text = Mathf.Max(localPlayer.Lives, 0).ToString();
        UpdateOutOfLivesLook(localPlayer, playerStatus);
    }

    [Header("Local Multiplayer")]
    [Tooltip("Transparência do Player Status UI de quem ficou sem vidas.")]
    [SerializeField, Range(0f, 1f)] private float outOfLivesStatusAlpha = 0.4f;

    /// <summary>A player with no lives has their Player Status UI dimmed (the others keep playing).</summary>
    private void UpdateOutOfLivesLook(LocalPlayerSlot localPlayer, PlayerUIStatus playerStatus)
    {
        if (playerStatus.PlayerUIStatusObject == null) return;

        if (!playerStatus.PlayerUIStatusObject.TryGetComponent(out CanvasGroup canvasGroup))
            canvasGroup = playerStatus.PlayerUIStatusObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = localPlayer.IsOutOfLives ? outOfLivesStatusAlpha : 1f;
    }

    /// <summary>Local player left the match: hide their Player Status UI.</summary>
    private void OnLocalPlayerRemoved(LocalPlayerSlot localPlayer)
    {
        if (_localPlayerStatuses.TryGetValue(localPlayer, out PlayerUIStatus playerStatus))
        {
            if (playerStatus.PlayerUIStatusObject != null)
                Destroy(playerStatus.PlayerUIStatusObject);

            _localPlayerStatuses.Remove(localPlayer);
        }

        UpdateOutOfLivesWarning();
    }

    /// <summary>Keeps the Player Status UIs in the order Player1, Player2, Player3 (someone may leave and join again).</summary>
    private void SortPlayerStatuses()
    {
        var statuses = new List<KeyValuePair<LocalPlayerSlot, PlayerUIStatus>>(_localPlayerStatuses);
        statuses.RemoveAll(entry => entry.Value.PlayerUIStatusObject == null);
        if (statuses.Count <= 1) return;

        statuses.Sort((a, b) => ((int)a.Key.PlayerType).CompareTo((int)b.Key.PlayerType));

        int firstIndex = int.MaxValue;
        foreach (var entry in statuses)
            firstIndex = Mathf.Min(firstIndex, entry.Value.PlayerUIStatusObject.transform.GetSiblingIndex());

        for (int i = 0; i < statuses.Count; i++)
            statuses[i].Value.PlayerUIStatusObject.transform.SetSiblingIndex(firstIndex + i);
    }

    /// <summary>The "Out of Lives" notice appears when no player on this machine has lives.</summary>
    private void UpdateOutOfLivesWarning()
    {
        if (GameMode.Instance == null || GameMode.Instance.LocalPlayers.Count == 0) return;

        bool allOutOfLives = true;
        foreach (var localPlayer in GameMode.Instance.LocalPlayers)
        {
            // A player who doesn't have a character yet (waiting for the master) doesn't count.
            if (!_localPlayerStatuses.ContainsKey(localPlayer)) continue;

            if (!localPlayer.IsOutOfLives)
            {
                allOutOfLives = false;
                break;
            }
        }

        outOfLives.SetActive(allOutOfLives && _localPlayerStatuses.Count > 0);
    }

    private void OnPlayerCharacterSpawned(LocalPlayerSlot localPlayer)
    {
        if(localPlayer == null || localPlayer.Character == null) return;

        SpawnPlayerStatusUI(localPlayer);

        if (_localPlayerStatuses.TryGetValue(localPlayer, out PlayerUIStatus playerStatus))
        {
            playerStatus.LivesCounterText.text = localPlayer.Lives.ToString();
            playerStatus.ScoreCounterText.text = localPlayer.Score.ToString();
            UpdateOutOfLivesLook(localPlayer, playerStatus);
        }

        SortPlayerStatuses();
        UpdateOutOfLivesWarning();
    }

    private void SpawnPlayerStatusUI(LocalPlayerSlot localPlayer)
    {
        if (_localPlayerStatuses.ContainsKey(localPlayer)) return;

        GameObject playerStatusGO = Instantiate(playerStatusPrefab, Vector3.zero, Quaternion.identity);

        if(playerStatusGO == null)
        {
            Debug.LogError("Failed to instantiate player status UI for player: " + localPlayer.Nickname);
            return;
        }

        playerStatusGO.transform.SetParent(statusBarUI.transform, false);

        var playerStatusPanel = playerStatusGO.transform.GetChild(0);
        
        var playerIcon = playerStatusPanel.transform.GetChild(0).GetComponent<Image>();
        var livesCounterText = playerStatusPanel.transform.GetChild(1).GetComponent<TextMeshProUGUI>();
        var scoreCounterText = playerStatusPanel.transform.GetChild(3).GetComponent<TextMeshProUGUI>();
        var nicknameText = playerStatusPanel.transform.GetChild(5).GetComponent<TextMeshProUGUI>();
        
        PlayerUIStatus playerStatus = new PlayerUIStatus
        {
            PlayerUIStatusObject = playerStatusGO,
            PlayerIcon = playerIcon,
            PlayerNicknameText = nicknameText,
            ScoreCounterText = scoreCounterText,
            LivesCounterText = livesCounterText
        };

        playerIcon.sprite = playerIconSprites[localPlayer.PlayerType];
        playerStatus.PlayerNicknameText.text = TextSanitizer.NicknameForDisplay(localPlayer.Nickname);
        playerStatus.ScoreCounterText.text = localPlayer.Score.ToString();
        playerStatus.LivesCounterText.text = localPlayer.Lives.ToString();

        _localPlayerStatuses.Add(localPlayer, playerStatus);
    }

    private void OnJoinPromptChanged(bool visible, bool keyboardJoinable)
    {
        if (joinPromptText == null) return;

        // Without P1 the keyboard can also join (Enter).
        joinPromptText.text = keyboardJoinable
            ? "Press Start / Enter to join the game"
            : "Press Start to join the game";

        joinPromptText.gameObject.SetActive(visible);
    }

    private void OnContinuePromptStarted(int countdown, int continuesLeft)
    {
        if (continueUIScreen == null) return;

        outOfLives.SetActive(false);

        OnContinueCountdownChanged(countdown);

        if (continuesLeftText != null)
            continuesLeftText.text = $"Continues: {continuesLeft}";

        if (continueButton != null)
            continueButton.interactable = true;

        continueUIScreen.SetActive(true);
    }

    private void OnContinueCountdownChanged(int countdown)
    {
        if (continueCountdownText != null)
            continueCountdownText.text = countdown.ToString();
    }

    private void OnContinueButtonClicked()
    {
        if (GameMode.Instance == null || !GameMode.Instance.CanContinue) return;

        // Avoid sending several requests while the master's reply hasn't arrived.
        continueButton.interactable = false;

        GameMode.Instance.RequestContinue();
    }

    private void HideContinuePrompt()
    {
        if (continueUIScreen != null)
            continueUIScreen.SetActive(false);

        UpdateOutOfLivesWarning();
    }

    private void OnGameOver(GameMode.GameOverReason reason)
    {
        if (continueUIScreen != null)
            continueUIScreen.SetActive(false);

        // Hide all other UI elements
        LocalPlayerJoinListener.JoinPromptChanged -= OnJoinPromptChanged;
        OnJoinPromptChanged(false, false);
        gameCountDownOverlay.SetActive(false);
        gameCountdownText.enabled = false;
        outOfLives.SetActive(false);
        matchPreparationUIScreen.SetActive(false);
        waveOverlay.SetActive(false);
        CursorManager.SetHiddenDuringGameplay(false);
        waveCounterText.gameObject.SetActive(false);
        waveProgressBarObj.SetActive(false);
        
        // Unsubscribe from events to prevent further updates
        GameMode.OnLivesChanged -= OnLivesChanged;
        GameMode.OnGameCooldownChanged -= OnGameCountdownChanged;
        GameMode.OnScoreChanged -= UpdateScore;
        GameMode.OnPlayerCharacterSpawned -= OnPlayerCharacterSpawned;
        GameMode.WaveStartedEvent -= OnWaveStarted;
        GameMode.GameOverEvent -= OnGameOver;
        GameMode.OnHordeProgressChanged -= UpdateProgressBar;

        switch (reason)
        {
            case GameMode.GameOverReason.AllPlayersDied:
                gameOverReasonText.text = "All Players Died";
                break;
            case GameMode.GameOverReason.MosquitosReachedLimit:
                gameOverReasonText.text = "Mosquitos Reached Limit";
                break;
        }
        
        wavesReachedText.text = $"Waves Reached: {GameMode.Instance.CurrentWave}";

        SetupScoreBoard();
        
        gameOverUIScreen.SetActive(true);
    }

    private void SetupScoreBoard()
    {
        // Online: players in the room; offline: local players (see GameMode.GetScoreboard).
        List<GameMode.ScoreboardEntry> entries = GameMode.Instance.GetScoreboard();

        // Highest score first
        entries.Sort((e1, e2) => e2.Score.CompareTo(e1.Score));

        for (int i = 0; i < entries.Count; i++)
        {
            CreateScoreInfoForPlayer(entries[i], i + 1);
        }
    }

    private void CreateScoreInfoForPlayer(GameMode.ScoreboardEntry entry, int rank)
    {
        if(playerRankIconSprites == null || !playerRankIconSprites.ContainsKey(rank))
        {
            Debug.LogError("No sprite found for player rank: " + rank);
            return;
        }

        GameObject scoreInfoGO = Instantiate(playerScoreInfoPrefab, scoreBoardContent);
        
        var scoreRankIcon = scoreInfoGO.transform.GetChild(0).GetComponent<Image>();
        var playerIcon = scoreInfoGO.transform.GetChild(2).GetComponent<Image>();
        var playerNicknameText = scoreInfoGO.transform.GetChild(3).GetComponent<TextMeshProUGUI>();
        var playerScoreCounterText = scoreInfoGO.transform.GetChild(5).GetComponent<TextMeshProUGUI>();

        Color playerColor = GameMode.GetPlayerColor(entry.PlayerType);

        scoreInfoGO.GetComponent<Image>().color = playerColor;

        scoreRankIcon.sprite = playerRankIconSprites[rank];
        scoreRankIcon.color = playerColor;
        playerIcon.sprite = playerIconSprites[entry.PlayerType];
        playerNicknameText.text = TextSanitizer.NicknameForDisplay(entry.Nickname);
        playerNicknameText.color = playerColor;
        playerScoreCounterText.text = entry.Score.ToString();
    }
    
    public void ReturnToMainMenu()
    {
        // Handles online (LeaveRoom) and offline (ends Offline Mode) in the same place.
        GameManager.LoadMainMenu();
    }
    
    private void OnWaveStarted(int waveNumber)
    {
        gameCountDownOverlay.SetActive(false);
        gameCountdownText.enabled = false;
        
        waveOverlay.SetActive(true);
        waveCounterText.gameObject.SetActive(true);
        waveProgressBarObj.SetActive(true);
        
        waveCounterText.text = $"Wave: {waveNumber}";
        
        UpdateProgressBar(GameMode.Instance.HordeProgressPercentage);
    }
    
    private void UpdateProgressBar(float progress)
    {
        int wholeProgress = Mathf.FloorToInt(progress);

        if (_waveProgressBarRoutine != null)
            StopCoroutine(_waveProgressBarRoutine);
        
        if(progress == 0)
        {
            _waveProgressBar.WaveSlider.value = 0;
            _waveProgressBar.WaveProgressText.text = "0%";
            return;
        }
        
        _waveProgressBarRoutine = StartCoroutine(AnimateWaveProgressBar(wholeProgress));
        _waveProgressBar.WaveProgressText.text = $"{wholeProgress}%";

        if(progress >= 100)
        {
            StartCoroutine(QueenIncomingRoutine());
        }
    }

    private IEnumerator AnimateWaveProgressBar(float targetValue)
    {
        Slider slider = _waveProgressBar.WaveSlider;
        float startValue = slider.value;
        float elapsed = 0f;

        while (elapsed < waveProgressOverlayTweenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / waveProgressOverlayTweenDuration);
            waveProgressBarObj.transform.localScale = Vector3.Lerp(Vector3.one, waveProgressOverlayScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        
        elapsed = 0f;

        while (elapsed < waveProgressBarTweenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / waveProgressBarTweenDuration);
            slider.value = Mathf.Lerp(startValue, targetValue, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        
        elapsed = 0f;

        while (elapsed < waveProgressOverlayTweenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / waveProgressOverlayTweenDuration);
            waveProgressBarObj.transform.localScale = Vector3.Lerp(waveProgressOverlayScale, Vector3.one, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        slider.value = targetValue;
        _waveProgressBarRoutine = null;
    }

    private IEnumerator QueenIncomingRoutine()
    {
        queenIncoming.SetActive(true);

        yield return new WaitForSeconds(3f);

        queenIncoming.GetComponent<UIPanelScaleAnimator>().Hide();
    }
    
    private void OnRoomReady()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(true);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(false);
        }
        else
        {
            _matchPreparationUI.StartGameButton.gameObject.SetActive(false);
            _matchPreparationUI.AwaitingHostText.gameObject.SetActive(true);
        }
    }
    
    private void OnTransitionStart()
    {
        if (_bGameIsRunning)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        GameMode.OnLivesChanged += OnLivesChanged;
        GameMode.OnGameCooldownChanged += OnGameCountdownChanged;
        GameMode.OnScoreChanged += UpdateScore;
        GameMode.OnPlayerCharacterSpawned += OnPlayerCharacterSpawned;
        GameMode.WaveStartedEvent += OnWaveStarted;
        GameMode.GameOverEvent += OnGameOver;
        GameMode.OnHordeProgressChanged += UpdateProgressBar;
        GameMode.WaveCompletedEvent += OnWaveCompleted;
        GameMode.RoomReady += OnRoomReady;
        GameMode.OnLocalPlayerRemoved += OnLocalPlayerRemoved;
        GameMode.OnContinuePromptStarted += OnContinuePromptStarted;
        GameMode.OnContinueCountdownChanged += OnContinueCountdownChanged;
        GameMode.OnContinuePromptClosed += HideContinuePrompt;
        LocalPlayerJoinListener.JoinPromptChanged += OnJoinPromptChanged;
        OnJoinPromptChanged(LocalPlayerJoinListener.IsJoinPromptVisible, LocalPlayerJoinListener.IsKeyboardJoinable);
        SceneTransitioner.Instance?.OnTransitionStart.AddListener(OnTransitionStart);
        
        PhotonNetwork.AddCallbackTarget(this);
    }

    private void OnDisable()
    {
        GameMode.OnScoreChanged -= UpdateScore;
        GameMode.OnGameCooldownChanged -= OnGameCountdownChanged;
        GameMode.OnLivesChanged -= OnLivesChanged;
        GameMode.OnPlayerCharacterSpawned -= OnPlayerCharacterSpawned;
        GameMode.WaveStartedEvent -= OnWaveStarted;
        GameMode.GameOverEvent -= OnGameOver;
        GameMode.OnHordeProgressChanged -= UpdateProgressBar;
        GameMode.WaveCompletedEvent -= OnWaveCompleted;
        GameMode.RoomReady -= OnRoomReady;
        GameMode.OnLocalPlayerRemoved -= OnLocalPlayerRemoved;
        GameMode.OnContinuePromptStarted -= OnContinuePromptStarted;
        GameMode.OnContinueCountdownChanged -= OnContinueCountdownChanged;
        GameMode.OnContinuePromptClosed -= HideContinuePrompt;
        LocalPlayerJoinListener.JoinPromptChanged -= OnJoinPromptChanged;
        SceneTransitioner.Instance?.OnTransitionStart.RemoveListener(OnTransitionStart);
        
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    private void OnApplicationQuit()
    {
        _bGameIsRunning = false;
    }

    private void OnDestroy()
    {
        CursorManager.SetHiddenDuringGameplay(false);

        if (_matchPreparationUI.StartGameButton != null)
        {
            _matchPreparationUI.StartGameButton.onClick.RemoveListener(StartWave);
        }

        if (continueButton != null)
            continueButton.onClick.RemoveListener(OnContinueButtonClicked);
    }

    public void OnPlayerEnteredRoom(Player newPlayer) { }

    public void OnPlayerLeftRoom(Player otherPlayer) { }

    public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged) { }

    public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps) { }

    public void OnFriendListUpdate(List<FriendInfo> friendList) { }

    public void OnCreatedRoom() { }

    public void OnCreateRoomFailed(short returnCode, string message) { }

    public void OnJoinRoomFailed(short returnCode, string message) { }

    public void OnJoinRandomFailed(short returnCode, string message) { }

    public void OnLeftRoom() { }
}
