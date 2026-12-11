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
    
    [Header("UI Prefabs")]
    public GameObject playerStatusPrefab;
    public GameObject playerScoreInfoPrefab;
    
    [Header("Events")]
    public UnityEvent onCountdownChanged;

    private PlayerUIStatus _localPlayerStatus;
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
        
        _localPlayerStatus = new PlayerUIStatus
        {
            PlayerUIStatusObject = null,
            PlayerIcon = null,
            PlayerNicknameText = null,
            ScoreCounterText = null,
            LivesCounterText = null
        };       
        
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
        Debug.Log($"Master client switched to: {newMasterClient.NickName} (ActorNumber: {newMasterClient.ActorNumber})");
        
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
        // Com outra tela por cima (tutorial, pause...) o botão não pode iniciar a wave.
        if (_startWaveScreen != null && !_startWaveScreen.IsTop) return;

        GameMode.Instance.StartWave();
    }

    private void OnGameCountdownChanged(int countdown)
    {
        if(PhotonHandlers.CanUseNetwork && !PhotonNetwork.IsMasterClient)
            _matchPreparationUI.AwaitingHostText.GetComponent<UIPanelScaleAnimator>().Hide();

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
    }

    private void UpdateScore()
    {
        if(PhotonNetwork.LocalPlayer == null || _localPlayerStatus.ScoreCounterText == null) return;
        
        if(PhotonNetwork.LocalPlayer.CustomProperties.TryGetValue(GameMode.PlayerScoreKey, out var index))
        {
            int currentScore = (int)index;
            _localPlayerStatus.ScoreCounterText.text = currentScore.ToString();
        }
    }
    
    private void OnLivesChanged(int lives)
    {
        if(_localPlayerStatus.LivesCounterText == null) return;
        
        if(lives <= 0)
        {            
            _localPlayerStatus.LivesCounterText.text = "0";
            outOfLives.SetActive(true);
            return;
        }
        
        outOfLives.SetActive(false);
        _localPlayerStatus.LivesCounterText.text = lives.ToString();
    }
    
    private void OnPlayerCharacterSpawned(Player player, PlayerCharacter playerCharacter, int currentLives)
    {
        if(player == null || playerCharacter == null) return;
        
        if(player.IsLocal)
        {
            SpawnPlayerStatusUI(player);                        
            _localPlayerStatus.LivesCounterText.text = currentLives.ToString();
        }
    }

    private void SpawnPlayerStatusUI(Player player)
    {
        if (_localPlayerStatus.PlayerUIStatusObject != null) return;

        GameObject playerStatusGO = Instantiate(playerStatusPrefab, Vector3.zero, Quaternion.identity);
        
        if(playerStatusGO == null)
        {
            Debug.LogError("Failed to instantiate player status UI for player: " + player.NickName);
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

        playerIcon.sprite = playerIconSprites[GameMode.GetPlayerType(player)];
        playerStatus.PlayerNicknameText.text = player.NickName;
        playerStatus.ScoreCounterText.text = "0";
        playerStatus.LivesCounterText.text = GameMode.Instance.StartingLives.ToString();

        _localPlayerStatus = playerStatus;
    }

    private void OnGameOver(GameMode.GameOverReason reason)
    {
        // Hide all other UI elements
        gameCountDownOverlay.SetActive(false);
        gameCountdownText.enabled = false;
        outOfLives.SetActive(false);
        matchPreparationUIScreen.SetActive(false);
        waveOverlay.SetActive(false);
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
        // Get all players and their scores
        var players = PhotonNetwork.CurrentRoom.Players.Values;
        List<Player> sortedPlayers = new List<Player>(players);

        // sort players by score in ascending order of the score
        sortedPlayers.Sort((p1, p2) => {
            int score1 = GameMode.GetPlayerScore(p1);
            int score2 = GameMode.GetPlayerScore(p2);
            return score2.CompareTo(score1); // Descending order
        });

        for (int i = 0; i < sortedPlayers.Count; i++)
        {
            CreateScoreInfoForPlayer(sortedPlayers[i], i + 1, GameMode.GetPlayerScore(sortedPlayers[i]));
        }
    }

    private void CreateScoreInfoForPlayer(Player player, int rank, int score)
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

        Color playerColor = GameMode.GetPlayerColorBasedOnPlayerType(player);
        
        scoreInfoGO.GetComponent<Image>().color = playerColor;
        
        scoreRankIcon.sprite = playerRankIconSprites[rank];
        scoreRankIcon.color = playerColor;
        playerIcon.sprite = playerIconSprites[GameMode.GetPlayerType(player)];
        playerNicknameText.text = player.NickName;
        playerNicknameText.color = playerColor;
        playerScoreCounterText.text = score.ToString();
    }
    
    public void ReturnToMainMenu()
    {
        // Trata online (LeaveRoom) e offline (encerra o Offline Mode) no mesmo lugar.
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
        SceneTransitioner.Instance?.OnTransitionStart.RemoveListener(OnTransitionStart);
        
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    private void OnApplicationQuit()
    {
        _bGameIsRunning = false;
    }

    private void OnDestroy()
    {
        if (_matchPreparationUI.StartGameButton != null)
        {
            _matchPreparationUI.StartGameButton.onClick.RemoveListener(StartWave);
        }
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
