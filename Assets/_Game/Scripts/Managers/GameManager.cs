using System;
using System.Collections;
using AYellowpaper.SerializedCollections;
using Photon.Pun;
using PixeLadder.EasyTransition;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : IPersistentSinglenton<GameManager>
{
    public string _currentScene;
    public string mainMenuSceneName;
    public string gameSceneName;
    public Action<string> OnSceneLoaded;

    public SerializedDictionary<string, AudioClip> sceneMusic;

    [SerializeField]
    private AudioManager _audioManager;
    public AudioManager AudioManager => _audioManager;

    public const int MaxNickNameLength = 18;
    public const int MaxRoomNameLength = 11;

    private bool _initialized;
    
    public static bool AlreadyShownTutorial = false;

    protected override void Awake()
    {
        base.Awake();

        if (string.IsNullOrEmpty(mainMenuSceneName))
            Debug.LogError("Main menu scene name is not set in GameManager.");
    }

    void OnEnable()  { SceneManager.sceneLoaded += HandleSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= HandleSceneLoaded; }

    void Start()
    {
        _audioManager?.InitializePool();
        _audioManager?.ApplySavedVolumes();

        _currentScene = SceneManager.GetActiveScene().name;
        PlayMusicForScene(_currentScene);

        _initialized = true;
    }

    // Single entry point for changing scenes
    public void LoadScene(string name)
    {
        // Inside a room only the MasterClient decides the scene; the others follow via
        // AutomaticallySyncScene. Checked BEFORE the transition, otherwise the screen
        // would stay covered waiting for a scene that never comes.
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("Apenas o MasterClient pode trocar de cena dentro da sala.");
            return;
        }

        // PlayTransition is ignored if a transition is already in progress;
        // return early so the callback isn't left subscribed for nothing.
        if (SceneTransitioner.Instance.IsTransitioning) return;

        bool loaded = false;
        Action<string> onLoaded = null;
        
        // Callback for when the scene finishes loading (locally or via Photon)
        onLoaded = sceneName =>
        {
            if (sceneName != name) return; // ignore scenes that aren't the one we're loading
            loaded = true;
            UnregisterOnLoadedScene(onLoaded); // remove the callback after it's used
        };
        
        RegisterOnLoadedScene(onLoaded);

        SceneTransitioner.Instance.PlayTransition(
            onMidPoint: () =>
            {
                if (PhotonNetwork.InRoom)
                    PhotonNetwork.LoadLevel(name);
                else
                    // Offline / menu / lobby: normal local load
                    SceneManager.LoadSceneAsync(name, LoadSceneMode.Single);
            },
            holdUntil: () => loaded);
    }

    // Runs on ALL clients, no matter who started the load
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!_initialized) return; // ignore the initial scene (Start handles it)

        _currentScene = scene.name;
        PlayMusicForScene(scene.name);
        OnSceneLoaded?.Invoke(scene.name);
    }

    private void PlayMusicForScene(string sceneName)
    {
        if (sceneMusic.TryGetValue(sceneName, out AudioClip musicClip))
            AudioManager.PlayMusic(musicClip, bLoop: true);
        else
            Debug.LogWarning($"No music found for scene: {sceneName}");
    }

    public static void LoadMainMenu()
    {
        if (PhotonNetwork.InRoom)
        {
            // Leave the room first; the menu load happens in OnLeftRoom.
            // Offline, turning Offline Mode off leaves the local room already cleaning up
            // the network objects (the offline LeaveRoom doesn't do that cleanup).
            if (PhotonHandlers.IsOffline)
                PhotonHandlers.EndOfflineSession();
            else
                PhotonNetwork.LeaveRoom();
            return;
        }

        PhotonHandlers.EndOfflineSession();

        Instance.LoadScene(Instance.mainMenuSceneName);
    }

    public void RegisterOnLoadedScene(Action<string> callback)   { OnSceneLoaded += callback; }
    public void UnregisterOnLoadedScene(Action<string> callback) { OnSceneLoaded -= callback; }
}