using _Game.Scripts;
using _Game.Scripts.SpaceInvaders;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// GameScene pause menu.
/// Opens/closes with the "Pause" action (Esc / Start) via PlayerController.OnPausePressed
/// or through the on-screen pause button.
/// In offline mode it freezes the game (timeScale = 0); online the game keeps running
/// (the room can't be paused for the other players), only the local player's input is blocked.
///
/// Gamepad/keyboard navigation: Pause Window, Options Window and the Tutorial have a UIScreen,
/// which handles the focus (first button, returning to the previous button) and Back (B / Esc).
/// </summary>
public class UI_PauseMenu : MonoBehaviour
{
    /// <summary>True while the menu (or the tutorial opened from it) is on screen.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>
    /// Fired when the game is actually frozen (true) or unfrozen (false).
    /// Only happens in offline mode; online the game keeps running with the menu open.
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

    /// <summary>Local player who opened the menu (local multiplayer: only they control the menu and only they leave with Leave Game).</summary>
    private PlayerController _pauseOwner;

    /// <summary>UI actions asset that is restricted to the pause owner's devices (null = no restriction).</summary>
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
        // Local multiplayer: with the menu open, only whoever paused controls it (the others' Start does nothing)...
        // ...unless whoever paused has no controller (disconnected): then anyone can close it.
        if (IsOpen && PauseOwnerCanControlMenu && playerController != _pauseOwner) return;

        TogglePauseFor(playerController);
    }

    /// <summary>True if the menu is restricted to whoever paused (they exist and have some connected device).</summary>
    private bool PauseOwnerCanControlMenu => _pauseOwner != null && _pauseOwner.HasUsableDevice;

    /// <summary>
    /// Local multiplayer: a player's controller disconnected and they were left with no devices.
    /// Offline the game pauses on their behalf (so they don't die standing still) and the menu is open to everyone:
    /// you can wait for them to reconnect and hit Resume, or choose Leave Game to remove them from the match.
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
            // Whoever paused disconnected: open the menu up to the others.
            ReleaseUIToEveryone();
        }

        // With the menu open on behalf of whoever dropped, show who it was.
        if (IsOpen && playerController == _pauseOwner)
            ShowDisconnectedWarning(playerController);
    }

    private void OnPlayerRegainedDevices(PlayerController playerController)
    {
        // Whoever paused reconnected: the menu belongs only to them again.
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
        string playerName = localPlayer != null ? TextSanitizer.NicknameForDisplay(localPlayer.Nickname) : "Player";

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

    /// <summary>On-screen pause button (touch/mouse): the pause is made by the keyboard/mouse/touch owner.</summary>
    public void TogglePause()
    {
        TogglePauseFor(IsOpen && _pauseOwner != null ? _pauseOwner : PlayerController.GetPointerOwner());
    }

    private void Update()
    {
        // Whoever paused left the match some other way (e.g. controller destroyed): open the menu up.
        if (IsOpen && _restrictedUIActions != null && _pauseOwner == null)
            ReleaseUIToEveryone();
    }

    private void TogglePauseFor(PlayerController playerController)
    {
        // Esc is "Pause" (gameplay) and also "Cancel" (UI). This method already handles Esc,
        // so the UIScreenStack ignores this frame's Cancel (otherwise it would close and reopen).
        UIScreenStack.ConsumeBackThisFrame();

        if (!IsOpen)
        {
            PauseFor(playerController);
        }
        else if (_showingTutorial)
        {
            // Esc with the tutorial open: close the tutorial and go back to the menu.
            tutorialPanel.Hide();
        }
        else if (_showingOptions)
        {
            // Esc with Options open: go back to the pause menu.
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

        // Music plays again while adjusting the volume, so the result can be heard.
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
        // Local multiplayer: if another local player remains, only whoever paused leaves the match
        // (their character and UI disappear) and the game unpauses for the others to keep going.
        LocalPlayerSlot leavingPlayer = _pauseOwner != null ? _pauseOwner.LocalPlayer : null;
        GameMode gameMode = GameMode.Instance;

        if (PhotonHandlers.IsOffline && gameMode != null && leavingPlayer != null &&
            gameMode.LocalPlayers.Count > 1 && Contains(gameMode.LocalPlayers, leavingPlayer))
        {
            Resume();
            gameMode.RemoveLocalPlayer(leavingPlayer);
            return;
        }

        // Last (or only) local player, or online: go back to the main menu.
        IsOpen = false;
        ReleaseUIToEveryone();
        HideDisconnectedWarning();
        _pauseOwner = null;
        UnfreezeTime();
        SetMusicMuted(false); // otherwise the main menu music would start muted

        // Handles online (LeaveRoom) and offline (ends Offline Mode) in the same place.
        GameManager.LoadMainMenu();
    }

    private static bool Contains(System.Collections.Generic.IReadOnlyList<LocalPlayerSlot> list, LocalPlayerSlot item)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == item) return true;
        return false;
    }

    /// <summary>
    /// Local multiplayer: the UI (navigation, Submit/Cancel, mouse/touch) only responds to the devices of
    /// whoever paused. All UI reads input through the InputSystemUIInputModule actions, so limiting that
    /// asset's devices is enough. With a single local player nothing is touched (usual behaviour).
    /// </summary>
    private void RestrictUIToPauseOwner()
    {
        ReleaseUIToEveryone();

        if (_pauseOwner == null || PlayerController.All.Count <= 1) return;

        // With no connected device (controller disconnected) nobody could use the menu: leave it unrestricted.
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

        // The asset is shared (it's a project asset): always give it back unrestricted.
        _restrictedUIActions.devices = null;
        _restrictedUIActions = null;
    }

    private bool CanPause()
    {
        // With the Game Over screen open the pause menu makes no sense.
        return GameMode.Instance == null || GameMode.Instance.CurrentGameState != GameMode.GameState.GameOver;
    }

    private void ShowWindow()
    {
        pauseOverlay.SetActive(true);
        pauseWindow.Show();
    }

    private void OnPauseWindowHidden()
    {
        // Closed the menu or switched to the tutorial: hide the dark background too.
        // (Going to Options the dark background stays.)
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
