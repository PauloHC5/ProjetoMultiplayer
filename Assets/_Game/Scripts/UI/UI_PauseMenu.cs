using _Game.Scripts;
using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// Menu de pause da GameScene.
/// Abre/fecha com a action "Pause" (Esc / Start) via PlayerController.OnPausePressed
/// ou pelo botão de pause na tela.
/// No modo offline congela o jogo (timeScale = 0); online o jogo continua rodando
/// (não dá pra pausar a sala para os outros jogadores), só o input do jogador local é bloqueado.
///
/// Navegação por gamepad/teclado: Pause Window, Options Window e o Tutorial têm um UIScreen,
/// que cuida do foco (primeiro botão, voltar para o botão anterior) e do Voltar (B / Esc).
/// </summary>
public class UI_PauseMenu : MonoBehaviour
{
    /// <summary>True enquanto o menu (ou o tutorial aberto a partir dele) estiver na tela.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>
    /// Disparado quando o jogo é realmente congelado (true) ou descongelado (false).
    /// Só acontece no modo offline; online o jogo continua rodando com o menu aberto.
    /// </summary>
    public static event System.Action<bool> GameFrozenChanged;

    [Header("References")]
    [Tooltip("Fundo escuro em tela cheia (pai da janela). Fica desativado quando o menu está fechado.")]
    [SerializeField] private GameObject pauseOverlay;
    [SerializeField] private UIPanelScaleAnimator pauseWindow;

    [Header("Tutorial")]
    [SerializeField] private UI_Tutorial uiTutorial;
    [SerializeField] private UIPanelScaleAnimator tutorialPanel;

    [Header("Options")]
    [SerializeField] private UIPanelScaleAnimator optionsWindow;

    [Header("Local Multiplayer")]
    [Tooltip("Aviso 'PlayerX controller disconnected', visível só quando o pause foi aberto porque o controle de alguém caiu.")]
    [SerializeField] private TextMeshProUGUI disconnectedWarningText;

    private bool _showingTutorial;
    private bool _showingOptions;
    private bool _frozeTime;
    private float _previousTimeScale = 1f;

    /// <summary>Jogador local que abriu o menu (multiplayer local: só ele mexe no menu e só ele sai com Leave Game).</summary>
    private PlayerController _pauseOwner;

    /// <summary>Asset de actions da UI que está restrito aos dispositivos do dono do pause (null = sem restrição).</summary>
    private InputActionAsset _restrictedUIActions;

    private void Awake()
    {
        IsOpen = false;
        if (pauseOverlay != null) pauseOverlay.SetActive(false);
        HideDisconnectedWarning();

        if (pauseWindow != null) pauseWindow.onHidden.AddListener(OnPauseWindowHidden);
        if (tutorialPanel != null) tutorialPanel.onHidden.AddListener(OnTutorialHidden);
    }

    private void OnEnable()
    {
        PlayerController.OnPausePressed += OnPausePressed;
        PlayerController.OnAllDevicesLost += OnPlayerLostAllDevices;
        PlayerController.OnDevicesRegained += OnPlayerRegainedDevices;
    }

    private void OnDisable()
    {
        PlayerController.OnPausePressed -= OnPausePressed;
        PlayerController.OnAllDevicesLost -= OnPlayerLostAllDevices;
        PlayerController.OnDevicesRegained -= OnPlayerRegainedDevices;
    }

    private void OnPausePressed(PlayerController playerController)
    {
        // Multiplayer local: com o menu aberto, só quem pausou mexe nele (o Start dos outros não faz nada)...
        // ...a não ser que quem pausou esteja sem controle (desconectou): aí qualquer um pode fechar.
        if (IsOpen && PauseOwnerCanControlMenu && playerController != _pauseOwner) return;

        TogglePauseFor(playerController);
    }

    /// <summary>True se o menu está restrito a quem pausou (ele existe e tem algum dispositivo conectado).</summary>
    private bool PauseOwnerCanControlMenu => _pauseOwner != null && _pauseOwner.HasUsableDevice;

    /// <summary>
    /// Multiplayer local: o controle de um jogador desconectou e ele ficou sem dispositivos.
    /// Offline o jogo pausa em nome dele (para ele não morrer parado) e o menu fica liberado para todos:
    /// dá pra esperar ele reconectar e dar Resume, ou escolher Leave Game para tirá-lo da partida.
    /// </summary>
    private void OnPlayerLostAllDevices(PlayerController playerController)
    {
        if (!PhotonHandlers.IsOffline) return;

        if (!IsOpen)
        {
            PauseFor(playerController);
        }
        else if (playerController == _pauseOwner)
        {
            // Quem pausou desconectou: libera o menu para os outros.
            ReleaseUIToEveryone();
        }

        // Com o menu aberto em nome de quem caiu, avisa quem foi.
        if (IsOpen && playerController == _pauseOwner)
            ShowDisconnectedWarning(playerController);
    }

    private void OnPlayerRegainedDevices(PlayerController playerController)
    {
        // Quem pausou reconectou: o menu volta a ser só dele.
        if (IsOpen && playerController == _pauseOwner)
        {
            RestrictUIToPauseOwner();
            HideDisconnectedWarning();
        }
    }

    private void ShowDisconnectedWarning(PlayerController playerController)
    {
        if (disconnectedWarningText == null) return;

        LocalPlayerSlot localPlayer = playerController != null ? playerController.LocalPlayer : null;
        string playerName = localPlayer != null ? localPlayer.Nickname : "Player";

        disconnectedWarningText.text = $"{playerName} controller disconnected";
        disconnectedWarningText.gameObject.SetActive(true);
    }

    private void HideDisconnectedWarning()
    {
        if (disconnectedWarningText != null)
            disconnectedWarningText.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (pauseWindow != null) pauseWindow.onHidden.RemoveListener(OnPauseWindowHidden);
        if (tutorialPanel != null) tutorialPanel.onHidden.RemoveListener(OnTutorialHidden);

        if (IsOpen) SetMusicMuted(false);
        UnfreezeTime();
        ReleaseUIToEveryone();
        _pauseOwner = null;
        IsOpen = false;
    }

    /// <summary>Botão de pause na tela (toque/mouse): quem pausa é o dono do teclado/mouse/toque.</summary>
    public void TogglePause()
    {
        TogglePauseFor(IsOpen && _pauseOwner != null ? _pauseOwner : PlayerController.GetPointerOwner());
    }

    private void Update()
    {
        // Quem pausou saiu da partida por outro caminho (ex.: controller destruído): libera o menu.
        if (IsOpen && _restrictedUIActions != null && _pauseOwner == null)
            ReleaseUIToEveryone();
    }

    private void TogglePauseFor(PlayerController playerController)
    {
        // Esc é "Pause" (gameplay) e também "Cancel" (UI). Este método já trata o Esc,
        // então o UIScreenStack ignora o Cancel deste frame (senão fecharia e reabriria).
        UIScreenStack.ConsumeBackThisFrame();

        if (!IsOpen)
        {
            PauseFor(playerController);
        }
        else if (_showingTutorial)
        {
            // Esc com o tutorial aberto: fecha o tutorial e volta para o menu.
            tutorialPanel.Hide();
        }
        else if (_showingOptions)
        {
            // Esc com Options aberto: volta para o menu de pause.
            CloseOptions();
        }
        else
        {
            Resume();
        }
    }

    public void Pause()
    {
        PauseFor(PlayerController.GetPointerOwner());
    }

    private void PauseFor(PlayerController playerController)
    {
        if (IsOpen || !CanPause()) return;

        IsOpen = true;
        _pauseOwner = playerController;
        RestrictUIToPauseOwner();
        FreezeTime();
        SetMusicMuted(true);
        ShowWindow();
    }

    public void Resume()
    {
        if (!IsOpen) return;

        IsOpen = false;
        ReleaseUIToEveryone();
        HideDisconnectedWarning();
        _pauseOwner = null;
        UnfreezeTime();
        SetMusicMuted(false);

        if (_showingOptions)
        {
            _showingOptions = false;
            optionsWindow.Hide();
        }

        pauseWindow.Hide();
    }

    public void OpenTutorial()
    {
        if (!IsOpen || uiTutorial == null || tutorialPanel == null) return;

        _showingTutorial = true;
        pauseWindow.Hide();

        uiTutorial.ShowTutorial();
        tutorialPanel.Show();
    }

    public void OpenOptions()
    {
        if (!IsOpen || _showingOptions || optionsWindow == null) return;

        _showingOptions = true;
        pauseWindow.Hide();
        optionsWindow.Show();

        // Música volta a tocar enquanto ajusta o volume, pra dar pra ouvir o resultado.
        SetMusicMuted(false);
    }

    public void CloseOptions()
    {
        if (!_showingOptions) return;

        _showingOptions = false;
        optionsWindow.Hide();

        if (!IsOpen) return;

        SetMusicMuted(true);
        pauseWindow.Show();
    }

    public void LeaveGame()
    {
        // Multiplayer local: se ainda sobra outro jogador local, só quem pausou sai da partida
        // (personagem e UI dele somem) e o jogo despausa para os outros continuarem.
        LocalPlayerSlot leavingPlayer = _pauseOwner != null ? _pauseOwner.LocalPlayer : null;
        GameMode gameMode = GameMode.Instance;

        if (PhotonHandlers.IsOffline && gameMode != null && leavingPlayer != null &&
            gameMode.LocalPlayers.Count > 1 && Contains(gameMode.LocalPlayers, leavingPlayer))
        {
            Resume();
            gameMode.RemoveLocalPlayer(leavingPlayer);
            return;
        }

        // Último (ou único) jogador local, ou online: volta para o menu principal.
        IsOpen = false;
        ReleaseUIToEveryone();
        HideDisconnectedWarning();
        _pauseOwner = null;
        UnfreezeTime();
        SetMusicMuted(false); // senão a música do menu principal começaria mutada

        // Trata online (LeaveRoom) e offline (encerra o Offline Mode) no mesmo lugar.
        GameManager.LoadMainMenu();
    }

    private static bool Contains(System.Collections.Generic.IReadOnlyList<LocalPlayerSlot> list, LocalPlayerSlot item)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == item) return true;
        return false;
    }

    /// <summary>
    /// Multiplayer local: a UI (navegação, Submit/Cancel, mouse/toque) passa a responder só aos dispositivos de
    /// quem pausou. Toda a UI lê o input pelas actions do InputSystemUIInputModule, então basta limitar os
    /// devices desse asset. Com um só jogador local não mexe em nada (comportamento de sempre).
    /// </summary>
    private void RestrictUIToPauseOwner()
    {
        ReleaseUIToEveryone();

        if (_pauseOwner == null || PlayerController.All.Count <= 1) return;

        // Sem dispositivo conectado (controle desconectou) ninguém conseguiria mexer no menu: deixa livre.
        InputDevice[] ownerDevices = _pauseOwner.GetPairedDevices();
        if (ownerDevices.Length == 0) return;

        var module = UINavigationUtility.CurrentModule;
        if (module == null || module.actionsAsset == null) return;

        _restrictedUIActions = module.actionsAsset;
        _restrictedUIActions.devices = new ReadOnlyArray<InputDevice>(ownerDevices);
    }

    private void ReleaseUIToEveryone()
    {
        if (_restrictedUIActions == null) return;

        // O asset é compartilhado (é um asset do projeto): sempre devolver sem restrição.
        _restrictedUIActions.devices = null;
        _restrictedUIActions = null;
    }

    private bool CanPause()
    {
        // Com a tela de Game Over aberta o menu de pause não faz sentido.
        return GameMode.Instance == null || GameMode.Instance.CurrentGameState != GameMode.GameState.GameOver;
    }

    private void ShowWindow()
    {
        pauseOverlay.SetActive(true);
        pauseWindow.Show();
    }

    private void OnPauseWindowHidden()
    {
        // Fechou o menu ou trocou para o tutorial: some com o fundo escuro também.
        // (Indo para Options o fundo escuro continua.)
        if (!IsOpen || _showingTutorial) pauseOverlay.SetActive(false);
    }

    private void OnTutorialHidden()
    {
        if (!_showingTutorial) return;
        _showingTutorial = false;

        if (IsOpen) ShowWindow();
    }

    private static void SetMusicMuted(bool muted)
    {
        if (GameManager.Instance != null && GameManager.Instance.AudioManager != null)
            GameManager.Instance.AudioManager.SetMusicMuted(muted);
    }

    private void FreezeTime()
    {
        if (!PhotonHandlers.IsOffline || _frozeTime) return;

        _previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        _frozeTime = true;
        GameFrozenChanged?.Invoke(true);
    }

    private void UnfreezeTime()
    {
        if (!_frozeTime) return;

        Time.timeScale = _previousTimeScale;
        _frozeTime = false;
        GameFrozenChanged?.Invoke(false);
    }
}
