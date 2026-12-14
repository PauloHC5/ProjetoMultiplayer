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
        // In the final build (non-Development) no log is emitted; in the Editor and Development Builds everything stays.
        Debug.unityLogger.logEnabled = Debug.isDebugBuild;

        // Lets network prefabs live in Resources subfolders (Pickups/, Enemies/...).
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
    /// <summary>Room custom property key that stores the game scene name.</summary>
    public const string RoomSceneNameKey = "sceneName";

    /// <summary>Name of the "fake" room created locally by PUN's Offline Mode.</summary>
    public const string OfflineRoomName = "OfflineRoom";
    
    public static event System.Action EndSessionEvent;

    /// <summary>
    /// Game clock. Online it uses PhotonNetwork.Time (synchronized between clients).
    /// Offline (or without a connection) it uses Unity's Time.timeAsDouble, which respects Time.timeScale:
    /// in Offline Mode PhotonNetwork.Time comes from a system clock and would keep running while the game is paused.
    /// </summary>
    public static double Now()
    {
        return PhotonNetwork.IsConnected && !PhotonNetwork.OfflineMode ? PhotonNetwork.Time : Time.timeAsDouble;
    }

    /// <summary>
    /// True when RPC / PhotonNetwork.Instantiate / Custom Properties can be used, i.e. when we are
    /// in a room, whether online or the local Offline Mode room (where PUN runs everything locally).
    /// This way offline follows exactly the same path as online with 1 player (MasterClient).
    /// Only false with no room at all (e.g. running a test scene directly, without Photon).
    /// </summary>
    public static bool CanUseNetwork => PhotonNetwork.InRoom;

    /// <summary>Who decides. Without a room, the client itself is the authority.</summary>
    public static bool IsAuthority => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    #region Offline Mode

    /// <summary>True while PUN's Offline Mode is on (no connection to any server).</summary>
    public static bool IsOffline => PhotonNetwork.OfflineMode;

    /// <summary>True when we are inside the local Offline Mode room.</summary>
    public static bool IsInOfflineRoom => PhotonNetwork.OfflineMode && PhotonNetwork.InRoom;

    /// <summary>True while we wait for the server disconnection before entering Offline Mode.</summary>
    public static bool IsStartingOfflineSession => _pendingOfflineStart != null;

    private static OfflineSessionStarter _pendingOfflineStart;

    /// <summary>
    /// Starts an offline session: disconnects from Photon (if needed), turns Offline Mode on and creates the local room.
    /// Creating the room fires OnCreatedRoom/OnJoinedRoom as usual, so whoever already handles OnJoinedRoom
    /// (e.g. MainMenuManager) loads the game scene just like in the online flow.
    /// No internet needed: Offline Mode doesn't open any connection.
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

        // PUN doesn't allow turning Offline Mode on with an open connection, so we disconnect first
        // and only continue once OnDisconnected arrives.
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
    /// Ends the offline session. If still in the local room, PUN cleans up the network objects
    /// and calls OnLeftRoom. Safe to call even outside Offline Mode (does nothing).
    /// </summary>
    public static void EndOfflineSession()
    {
        if (!PhotonNetwork.OfflineMode) return;

        PhotonNetwork.OfflineMode = false;
        
        EndSessionEvent?.Invoke();
    }

    private static void EnterOfflineRoom(string gameSceneName)
    {
        // Turning Offline Mode on fires OnConnectedToMaster immediately.
        PhotonNetwork.OfflineMode = true;

        // For now, offline the player's nickname is the PlayerType itself.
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

    /// <summary>Waits for OnDisconnected and then enters Offline Mode.</summary>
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