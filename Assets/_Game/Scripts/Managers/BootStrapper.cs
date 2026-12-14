using System.Collections.Generic;
using _Game.Scripts.Enemies;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

public static class BootStrapper
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BeforeSceneLoad()
    {
        // Na build final (não-Development) nenhum log é emitido; no Editor e em Development Builds continua tudo.
        Debug.unityLogger.logEnabled = Debug.isDebugBuild;

        // Permite que os prefabs de rede fiquem em subpastas de Resources (Pickups/, Enemies/...).
        PhotonNetwork.PrefabPool = new ResourcesPrefabPool();

        GameManager gameManager = GameManager.Instance;
    }
}

public static class PhotonTypes
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterTypes()
    {
        PhotonPeer.RegisterType(typeof(MosquitosHorde.HordePositionKey), (byte)'H', SerializeHordePositionKey,
            DeserializeHordePositionKey);
        
        PhotonPeer.RegisterType(typeof(MosquitoQueen.QueenState), (byte)'E', SerializeQueenState, DeserializeQueenState);
    }

    static byte[] SerializeHordePositionKey(object customType)
    {
        var d = (MosquitosHorde.HordePositionKey)customType;
        byte[] bytes = new byte[8];
        int i = 0;
        Protocol.Serialize(d.col, bytes, ref i);
        Protocol.Serialize(d.row, bytes, ref i);
        return bytes;
    }

    static object DeserializeHordePositionKey(byte[] data)
    {
        var d = new MosquitosHorde.HordePositionKey();
        int i = 0;
        Protocol.Deserialize(out d.col, data, ref i);
        Protocol.Deserialize(out d.row, data, ref i);
        return d;
    }
    
    private static byte[] SerializeQueenState(object obj)
    {
        var s = (MosquitoQueen.QueenState)obj;
        return new[] { (byte)s.Phase, (byte)s.BehaviourIndex, (byte)s.MovementIndex, (byte)s.MosquitoPatrolMovementIndex };
    }

    private static object DeserializeQueenState(byte[] bytes)
    {
        return new MosquitoQueen.QueenState((MosquitoQueen.QueenPhase)bytes[0], bytes[1], bytes[2], bytes[3]);
    }
}

public static class PhotonHandlers
{
    /// <summary>Chave da custom property da sala que guarda o nome da cena do jogo.</summary>
    public const string RoomSceneNameKey = "sceneName";

    /// <summary>Nome da sala "falsa" criada localmente pelo Offline Mode do PUN.</summary>
    public const string OfflineRoomName = "OfflineRoom";
    
    public static event System.Action EndSessionEvent;

    /// <summary>
    /// Relógio do jogo. Online usa o PhotonNetwork.Time (sincronizado entre os clients).
    /// Offline (ou sem conexão) usa o Time.timeAsDouble do Unity, que respeita o Time.timeScale:
    /// no Offline Mode o PhotonNetwork.Time vem de um relógio do sistema e continuaria andando com o jogo pausado.
    /// </summary>
    public static double Now()
    {
        return PhotonNetwork.IsConnected && !PhotonNetwork.OfflineMode ? PhotonNetwork.Time : Time.timeAsDouble;
    }

    /// <summary>
    /// True quando dá pra usar RPC / PhotonNetwork.Instantiate / Custom Properties, ou seja, quando estamos
    /// numa sala, seja ela online ou a sala local do Offline Mode (onde o PUN executa tudo localmente).
    /// Assim o offline segue exatamente o mesmo caminho do online com 1 jogador (MasterClient).
    /// Só é false sem sala nenhuma (ex.: rodando uma cena de teste direto, sem Photon).
    /// </summary>
    public static bool CanUseNetwork => PhotonNetwork.InRoom;

    /// <summary>Quem decide. Sem sala, o próprio client é a autoridade.</summary>
    public static bool IsAuthority => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    #region Offline Mode

    /// <summary>True enquanto o Offline Mode do PUN estiver ligado (sem nenhuma conexão com servidor).</summary>
    public static bool IsOffline => PhotonNetwork.OfflineMode;

    /// <summary>True quando estamos dentro da sala local do Offline Mode.</summary>
    public static bool IsInOfflineRoom => PhotonNetwork.OfflineMode && PhotonNetwork.InRoom;

    /// <summary>True enquanto aguardamos a desconexão do servidor para poder entrar no Offline Mode.</summary>
    public static bool IsStartingOfflineSession => _pendingOfflineStart != null;

    private static OfflineSessionStarter _pendingOfflineStart;

    /// <summary>
    /// Inicia uma sessão offline: desconecta do Photon (se necessário), liga o Offline Mode e cria a sala local.
    /// A criação da sala dispara OnCreatedRoom/OnJoinedRoom normalmente, então quem já trata o OnJoinedRoom
    /// (ex.: MainMenuManager) carrega a cena do jogo como no fluxo online.
    /// Não precisa de internet: o Offline Mode não abre nenhuma conexão.
    /// </summary>
    public static void StartOfflineSession(string gameSceneName)
    {
        if (IsStartingOfflineSession)
        {
            Debug.LogWarning("PhotonHandlers.StartOfflineSession: an offline session is already starting.");
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            Debug.LogWarning("PhotonHandlers.StartOfflineSession: leave the current room before starting an offline session.");
            return;
        }

        // O PUN não deixa ligar o Offline Mode com uma conexão aberta, então desconectamos antes
        // e só seguimos quando o OnDisconnected chegar.
        if (!PhotonNetwork.OfflineMode && PhotonNetwork.NetworkingClient != null && PhotonNetwork.NetworkingClient.IsConnected)
        {
            _pendingOfflineStart = new OfflineSessionStarter(gameSceneName);
            PhotonNetwork.AddCallbackTarget(_pendingOfflineStart);
            PhotonNetwork.Disconnect();
            return;
        }

        EnterOfflineRoom(gameSceneName);
    }

    /// <summary>
    /// Encerra a sessão offline. Se ainda estiver na sala local, o PUN faz o cleanup dos objetos de rede
    /// e chama OnLeftRoom. Seguro de chamar mesmo fora do Offline Mode (não faz nada).
    /// </summary>
    public static void EndOfflineSession()
    {
        if (!PhotonNetwork.OfflineMode) return;

        PhotonNetwork.OfflineMode = false;
        
        EndSessionEvent?.Invoke();
    }

    private static void EnterOfflineRoom(string gameSceneName)
    {
        // Ligar o Offline Mode dispara OnConnectedToMaster imediatamente.
        PhotonNetwork.OfflineMode = true;

        // Por enquanto, no offline o nick do jogador é o próprio PlayerType.
        PhotonNetwork.NickName = PlayerType.Player1.ToString();

        RoomOptions options = new RoomOptions
        {
            MaxPlayers = 1,
            IsVisible = false,
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { RoomSceneNameKey, gameSceneName }
            }
        };

        PhotonNetwork.CreateRoom(OfflineRoomName, options);
    }

    /// <summary>Espera o OnDisconnected para então entrar no Offline Mode.</summary>
    private class OfflineSessionStarter : IConnectionCallbacks
    {
        private readonly string _gameSceneName;

        public OfflineSessionStarter(string gameSceneName)
        {
            _gameSceneName = gameSceneName;
        }

        public void OnDisconnected(DisconnectCause cause)
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            _pendingOfflineStart = null;

            EnterOfflineRoom(_gameSceneName);
        }

        public void OnConnected() { }
        public void OnConnectedToMaster() { }
        public void OnRegionListReceived(RegionHandler regionHandler) { }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string debugMessage) { }
    }

    #endregion
}