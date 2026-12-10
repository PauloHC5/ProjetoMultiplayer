using _Game.Scripts;
using _Game.Scripts.SpaceInvaders;
using UnityEngine;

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

    private bool _showingTutorial;
    private bool _showingOptions;
    private bool _frozeTime;
    private float _previousTimeScale = 1f;

    private void Awake()
    {
        IsOpen = false;
        if (pauseOverlay != null) pauseOverlay.SetActive(false);

        if (pauseWindow != null) pauseWindow.onHidden.AddListener(OnPauseWindowHidden);
        if (tutorialPanel != null) tutorialPanel.onHidden.AddListener(OnTutorialHidden);
    }

    private void OnEnable()
    {
        PlayerController.OnPausePressed += TogglePause;
    }

    private void OnDisable()
    {
        PlayerController.OnPausePressed -= TogglePause;
    }

    private void OnDestroy()
    {
        if (pauseWindow != null) pauseWindow.onHidden.RemoveListener(OnPauseWindowHidden);
        if (tutorialPanel != null) tutorialPanel.onHidden.RemoveListener(OnTutorialHidden);

        if (IsOpen) SetMusicMuted(false);
        UnfreezeTime();
        IsOpen = false;
    }

    public void TogglePause()
    {
        // Esc é "Pause" (gameplay) e também "Cancel" (UI). Este método já trata o Esc,
        // então o UIScreenStack ignora o Cancel deste frame (senão fecharia e reabriria).
        UIScreenStack.ConsumeBackThisFrame();

        if (!IsOpen)
        {
            Pause();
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
        if (IsOpen || !CanPause()) return;

        IsOpen = true;
        FreezeTime();
        SetMusicMuted(true);
        ShowWindow();
    }

    public void Resume()
    {
        if (!IsOpen) return;

        IsOpen = false;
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
        IsOpen = false;
        UnfreezeTime();
        SetMusicMuted(false); // senão a música do menu principal começaria mutada

        // Trata online (LeaveRoom) e offline (encerra o Offline Mode) no mesmo lugar.
        GameManager.LoadMainMenu();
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
