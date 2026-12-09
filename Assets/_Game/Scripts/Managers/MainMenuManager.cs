using System;
using System.Collections.Generic;
using _Game.Scripts;
using Photon.Pun;
using Photon.Realtime;
using PixeLadder.EasyTransition;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class MainMenuManager : SceneSingleton<MainMenuManager>
{
    private enum MenuState
    {
        PressAnyKey,
        ModeSelect, // Escolha entre jogar Online ou Offline
        Login,
        Lobby,
        JoiningRoom
    }

    [Header("Menu States Events")]
    public UnityEvent onPressAnyKeyState;
    public UnityEvent onModeSelectState;
    public UnityEvent onLoginState;
    public UnityEvent onLobbyState;
    public UnityEvent onJoiningRoomState;
    
    [Header("Music")]
    public AudioClip mainMenuMusic;
    

    private MenuState _currentMenuState = MenuState.PressAnyKey;

    // True entre o clique em Voltar/Disconnect e o OnDisconnected do Photon.
    private bool _returningToModeSelect;
    
    private Dictionary<string, RoomInfo> _availableRooms = new Dictionary<string, RoomInfo>();

    protected override void Awake()
    {
        base.Awake();

        PhotonNetwork.AutomaticallySyncScene = true;
    }

    private void Start()
    {
        // Garante que uma sessão offline anterior não "vaze" para o menu
        // (no Offline Mode o PUN reporta IsConnected = true).
        PhotonHandlers.EndOfflineSession();

        if(PhotonNetwork.IsConnected && PhotonNetwork.NickName != null)
        {
            if(PhotonNetwork.InRoom)
                PhotonNetwork.LeaveRoom();
            
            PhotonNetwork.JoinLobby();
        }
        else
        {
            ChangeMenuState(MenuState.PressAnyKey);
        }
    }

    private void Update()
    {
        if(_currentMenuState == MenuState.PressAnyKey && (Keyboard.current.anyKey.wasPressedThisFrame || IsMouseButtonPressed() || TouchPressed() || IsGamepadButtonPressed()))
        {
            ChangeMenuState(MenuState.ModeSelect);
        }
    }

    private bool IsMouseButtonPressed() => 
               Mouse.current.leftButton.wasPressedThisFrame ||
               Mouse.current.rightButton.wasPressedThisFrame ||
               Mouse.current.middleButton.wasPressedThisFrame;
    

    private static bool IsGamepadButtonPressed()
    {
        foreach (var gamepad in Gamepad.all)
        {
            // Gamepads virtuais (On-Screen Controls) não contam.
            if (!gamepad.native) continue;

            if (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame ||
                gamepad.buttonWest.wasPressedThisFrame || gamepad.buttonNorth.wasPressedThisFrame ||
                gamepad.startButton.wasPressedThisFrame || gamepad.selectButton.wasPressedThisFrame)
            {
                return true;
            }
        }

        return false;
    }

    private bool TouchPressed() => 
        Touch.activeTouches.Count > 0 && 
        Touch.activeTouches[0].phase == 
        UnityEngine.InputSystem.TouchPhase.Began;

    private void ChangeMenuState(MenuState newState)
    {
        switch (newState)
        {
            case MenuState.PressAnyKey:
                onPressAnyKeyState?.Invoke();
                break;
            case MenuState.ModeSelect:
                onModeSelectState?.Invoke();
                break;
            case MenuState.Login:
                onLoginState?.Invoke();
                break;
            case MenuState.Lobby:
                onLobbyState?.Invoke();
                break;
            case MenuState.JoiningRoom:
                onJoiningRoomState?.Invoke();
                break;
        }
        
        _currentMenuState = newState;
    }

    public static void Login(string nickName)
    {
        if (string.IsNullOrEmpty(nickName))
        {
            Debug.LogError("Nickname cannot be empty to login.");
            return;
        }

        PhotonNetwork.NickName = nickName;
        PhotonNetwork.ConnectUsingSettings();
    }
    
    public static void JoinRoom(string roomName)
    {
        if(string.IsNullOrEmpty(roomName))
        {
            Debug.LogError("Room name cannot be empty to join a room.");
            return;
        }
        
        if (PhotonNetwork.NetworkClientState != ClientState.JoinedLobby)
        {
            Debug.LogWarning("Cannot join room right now, client state: " + PhotonNetwork.NetworkClientState);
            return;
        }
        
        Instance.ChangeMenuState(MenuState.JoiningRoom);
        
        SceneTransitioner.Instance.PlayTransition(() => PhotonNetwork.JoinRoom(roomName));
    }

    /// <summary>Segue para o fluxo online que já existia (Login -> Lobby -> Sala).</summary>
    public static void PlayOnline()
    {
        if (Instance._currentMenuState != MenuState.ModeSelect) return;

        Instance.ChangeMenuState(MenuState.Login);
    }

    /// <summary>Wrapper não-estático para ligar no OnClick de um Button pelo Inspector.</summary>
    public void PlayOnlineButton() => PlayOnline();

    /// <summary>
    /// Botão Voltar/Disconnect (e B / Esc) do Login e do Lobby: volta para a escolha Online/Offline.
    /// Se já estiver conectado ao Photon (Lobby, ou conectando depois de apertar Login), desconecta
    /// primeiro e só troca de tela quando o OnDisconnected chegar.
    /// </summary>
    public void BackToModeSelect()
    {
        if (_currentMenuState != MenuState.Login && _currentMenuState != MenuState.Lobby) return;
        if (_returningToModeSelect) return; // já está desconectando

        ClientState state = PhotonNetwork.NetworkClientState;
        bool hasConnection = state != ClientState.PeerCreated && state != ClientState.Disconnected;

        if (hasConnection && !PhotonNetwork.OfflineMode)
        {
            _returningToModeSelect = true;
            PhotonNetwork.Disconnect();
            return;
        }

        ChangeMenuState(MenuState.ModeSelect);
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        if (!_returningToModeSelect) return;

        _returningToModeSelect = false;
        ChangeMenuState(MenuState.ModeSelect);
    }

    /// <summary>
    /// Entra no modo offline (sem login, sem lobby e sem internet). Cria uma sala local e,
    /// via OnJoinedRoom, carrega a cena do jogo como no fluxo online.
    /// </summary>
    public static void PlayOffline()
    {
        if (Instance._currentMenuState != MenuState.ModeSelect) return;

        if (PhotonHandlers.IsStartingOfflineSession || PhotonNetwork.InRoom)
        {
            Debug.LogWarning("MainMenuManager.PlayOffline: already starting or inside a room.");
            return;
        }

        Instance.ChangeMenuState(MenuState.JoiningRoom);

        PhotonHandlers.StartOfflineSession(GameManager.Instance.gameSceneName);
    }

    /// <summary>Wrapper não-estático para ligar no OnClick de um Button pelo Inspector.</summary>
    public void PlayOfflineButton() => PlayOffline();

    public override void OnConnectedToMaster()
    {
        // Ligar o Offline Mode (ou sair da sala offline) dispara OnConnectedToMaster,
        // mas no offline não existe lobby.
        if (PhotonHandlers.IsOffline) return;

        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        // Apertou Voltar enquanto conectava: a desconexão já está a caminho.
        if (_returningToModeSelect) return;

        ChangeMenuState(MenuState.Lobby);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log("MainMenuManager: Joined room " + PhotonNetwork.CurrentRoom.Name);
        
        string roomSceneName = PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PhotonHandlers.RoomSceneNameKey, out object value) ? value.ToString() : null;

        LoadRoomScene(roomSceneName);
    }
    
    private void LoadRoomScene(string sceneName)
    {
        if(string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("Room scene name is not set in the room's custom properties. Cannot load the room scene.");
            return;
        }
        
        if(SceneManager.GetActiveScene().name == sceneName) return;
        
        if (PhotonNetwork.IsMasterClient)
        {
            GameManager.Instance.LoadScene(GameManager.Instance.gameSceneName);
        }
        else
        {
            Debug.LogWarning("Only the master client can load the room scene.");
        }
    }

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        // Update the available rooms dictionary based on the received room list
        foreach (var info in roomList)
        {
            if (info.RemovedFromList) // If the room is removed from the list, remove it from the available rooms dictionary
                _availableRooms.Remove(info.Name);
            
            else // If the room is added or updated, add or update it in the available rooms dictionary
                _availableRooms[info.Name] = info;
        }
        
        Debug.Log($"Updated room list. Total available rooms: {_availableRooms.Count}");
    }

    public static void CreateRoom(string roomName)
    {
        if(string.IsNullOrEmpty(roomName))
        {
            Debug.LogError("Room name cannot be empty to create a room.");
            return;
        }
        
        if(PhotonNetwork.NetworkClientState != ClientState.JoinedLobby)
        {
            Debug.LogWarning("Cannot create room right now, client state: " + PhotonNetwork.NetworkClientState);
            return;
        }

        RoomOptions options = new RoomOptions
        {
            MaxPlayers = 3,
            IsVisible = true,
            IsOpen = true,
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { PhotonHandlers.RoomSceneNameKey,  GameManager.Instance.gameSceneName }
            }
        };
        
        Instance.ChangeMenuState(MenuState.JoiningRoom);

        PhotonNetwork.CreateRoom(roomName, options, TypedLobby.Default);
    }
}
