using _Game.Scripts.SpaceInvaders;
using Photon.Pun;

namespace _Game.Scripts
{
    /// <summary>
    /// A player playing on THIS machine. Online there is always only one (the client's owner);
    /// offline there can be several (local multiplayer), all under the same Photon Player.
    ///
    /// That's why lives and score live here, and not in the Photon Player's Custom Properties:
    /// offline the Custom Properties would be shared by all local players.
    /// Online, the GameMode keeps mirroring this data to the Custom Properties for the other clients.
    /// </summary>
    public class LocalPlayerSlot
    {
        /// <summary>None until the master assigns a PlayerType (online this arrives via RPC).</summary>
        public PlayerType PlayerType { get; internal set; }

        public int Lives { get; internal set; }

        /// <summary>
        /// Offline: the GameMode adds directly here.
        /// Online: the master writes to the Custom Properties and the GameMode copies them here when they arrive.
        /// </summary>
        public int Score { get; internal set; }

        public PlayerController Controller { get; internal set; }

        /// <summary>Last character spawned for this player (may be dead, waiting for the medkit).</summary>
        public PlayerCharacter Character { get; internal set; }

        public bool IsOutOfLives => Lives <= 0;

        public int PlayerId => PlayerIds.Make(PhotonNetwork.LocalPlayer?.ActorNumber ?? 0, PlayerType);

        public string Nickname => GameMode.GetNickname(PhotonNetwork.LocalPlayer, PlayerType);

        internal LocalPlayerSlot(PlayerType playerType)
        {
            PlayerType = playerType;
        }
    }

    /// <summary>
    /// Identifier of a player within the match, used for shots, mosquito kills and score.
    /// It used to be just the Photon ActorNumber, but in local multiplayer several characters share the same owner,
    /// so the id combines the ActorNumber with the PlayerType (which is unique in the room, online and offline).
    /// Every client can compute the same id: the character's PlayerType is sent along in the
    /// InstantiationData of PhotonNetwork.Instantiate.
    /// </summary>
    public static class PlayerIds
    {
        /// <summary>No player (e.g. mosquito killed for leaving the screen).</summary>
        public const int None = -1;

        // Greater than any PlayerType, so "special" ids (e.g. MosquitosInstigatorId = 451)
        // never collide with a real player.
        private const int Stride = 100;

        public static int Make(int actorNumber, PlayerType playerType) => actorNumber * Stride + (int)playerType;

        public static int ActorOf(int playerId) => playerId / Stride;

        public static PlayerType TypeOf(int playerId) => (PlayerType)(playerId % Stride);
    }
}
