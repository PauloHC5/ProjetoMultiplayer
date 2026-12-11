using _Game.Scripts.SpaceInvaders;
using Photon.Pun;

namespace _Game.Scripts
{
    /// <summary>
    /// Um jogador que joga NESTA máquina. Online sempre existe só um (o dono do client);
    /// no offline podem existir vários (multiplayer local), todos sob o mesmo Photon Player.
    ///
    /// Por isso vidas e score ficam aqui, e não nas Custom Properties do Photon Player:
    /// no offline as Custom Properties seriam compartilhadas por todos os jogadores locais.
    /// Online, o GameMode continua espelhando esses dados nas Custom Properties para os outros clients.
    /// </summary>
    public class LocalPlayerSlot
    {
        /// <summary>None até o master atribuir um PlayerType (online isso chega por RPC).</summary>
        public PlayerType PlayerType { get; internal set; }

        public int Lives { get; internal set; }

        /// <summary>
        /// Offline: o GameMode soma direto aqui.
        /// Online: o master grava nas Custom Properties e o GameMode copia para cá quando elas chegam.
        /// </summary>
        public int Score { get; internal set; }

        public PlayerController Controller { get; internal set; }

        /// <summary>Último personagem spawnado para este jogador (pode estar morto, esperando o medkit).</summary>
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
    /// Identificador de um jogador dentro da partida, usado nos tiros, nas mortes de mosquito e no score.
    /// Antes era só o ActorNumber do Photon, mas no multiplayer local vários personagens têm o mesmo dono,
    /// então o id combina o ActorNumber com o PlayerType (que é único na sala, online e offline).
    /// Todos os clients conseguem calcular o mesmo id: o PlayerType do personagem vai junto no
    /// InstantiationData do PhotonNetwork.Instantiate.
    /// </summary>
    public static class PlayerIds
    {
        /// <summary>Sem jogador (ex.: mosquito morto por ter saído da tela).</summary>
        public const int None = -1;

        // Maior que qualquer PlayerType, então ids "especiais" (ex.: MosquitosInstigatorId = 451)
        // nunca coincidem com um jogador de verdade.
        private const int Stride = 100;

        public static int Make(int actorNumber, PlayerType playerType) => actorNumber * Stride + (int)playerType;

        public static int ActorOf(int playerId) => playerId / Stride;

        public static PlayerType TypeOf(int playerId) => (PlayerType)(playerId % Stride);
    }
}
