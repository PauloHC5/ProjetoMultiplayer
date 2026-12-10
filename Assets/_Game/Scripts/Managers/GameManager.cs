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

    // Ponto único de entrada para trocar de cena
    public void LoadScene(string name)
    {
        // Dentro da sala só o MasterClient decide a cena; os demais seguem via
        // AutomaticallySyncScene. Checado ANTES da transição, senão a tela
        // ficaria coberta esperando uma cena que nunca vem.
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("Apenas o MasterClient pode trocar de cena dentro da sala.");
            return;
        }

        // O PlayTransition é ignorado se já houver uma transição em andamento;
        // sai antes para não deixar o callback inscrito à toa.
        if (SceneTransitioner.Instance.IsTransitioning) return;

        bool loaded = false;
        Action<string> onLoaded = null;
        
        // Callback para quando a cena terminar de carregar (local ou via Photon)
        onLoaded = sceneName =>
        {
            if (sceneName != name) return; // ignora cenas que não são a que estamos carregando
            loaded = true;
            UnregisterOnLoadedScene(onLoaded); // remove o callback depois de usado
        };
        
        RegisterOnLoadedScene(onLoaded);

        SceneTransitioner.Instance.PlayTransition(
            onMidPoint: () =>
            {
                if (PhotonNetwork.InRoom)
                    PhotonNetwork.LoadLevel(name);
                else
                    // Offline / menu / lobby: carregamento local normal
                    SceneManager.LoadSceneAsync(name, LoadSceneMode.Single);
            },
            holdUntil: () => loaded);
    }

    // Roda em TODOS os clients, não importa quem iniciou o load
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!_initialized) return; // ignora a cena inicial (o Start cuida dela)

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
            // Sai da sala primeiro; o load do menu acontece em OnLeftRoom.
            // No offline, desligar o Offline Mode sai da sala local já com o cleanup
            // dos objetos de rede (o LeaveRoom offline não faz esse cleanup).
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