# Technical architecture

This document describes the implementation in the repository. It is an overview, not a protocol specification or a security audit.

## Session flow

```mermaid
flowchart TD
    A[Splash / menu] --> B{Play mode}
    B -->|Online| C[Nickname and Photon connection]
    C --> D[Lobby: create or join room]
    D --> E[Shared game scene]
    B -->|Offline| F[Photon Offline Mode]
    F --> E
    E --> G[Player slots and controllers]
    E --> H[GameMode: waves and shared state]
    H --> I[Enemies, pickups and objectives]
    G --> J[Gameplay input and UI]
```

- [GameManager](../Assets/_Game/Scripts/Managers/GameManager.cs) manages scene transitions. Inside a Photon room, the Master Client coordinates scene changes through Photon.
- [MainMenuManager](../Assets/_Game/Scripts/Managers/MainMenuManager.cs) handles connection, lobby entry, room creation/joining and offline session startup. Online room creation is configured for three players.
- [GameMode](../Assets/_Game/Scripts/Managers/GameMode.cs) coordinates player registration, lives, shared game state, waves, enemy and pickup spawning, and game progression.

## Online multiplayer

The project uses Photon PUN rather than a direct peer-to-peer transport. Photon provides room infrastructure; the room's elected Master Client coordinates important gameplay operations. PhotonView RPCs communicate gameplay events among clients.

| System | Implementation |
| --- | --- |
| Room membership and scene synchronization | MainMenuManager and GameManager |
| Player registration, wave status and shared progression | GameMode |
| Enemy formation and behavior | [MosquitosHorde](../Assets/_Game/Scripts/Enemies/MosquitosHorde.cs) |
| Player shooting, death, pickup state and revival | [PlayerCharacter](../Assets/_Game/Scripts/Player/PlayerCharacter.cs) |
| Projectile destruction replication | [ProjectileNetwork](../Assets/_Game/Scripts/Managers/ProjectileNetwork.cs) |
| Breeding-site mosquito spawning and destruction | [DengueSource](../Assets/_Game/Scripts/Enemies/DengueSource.cs) |

The Master Client selects the initial mosquito types and sends them in a batched buffered RPC; individual mosquito representations are instantiated locally. The horde also replicates behavior and kill events. Player shooting RPCs include timing information used for lag compensation. GameMode and MosquitosHorde contain callbacks for Master Client changes, which should be exercised in multiplayer testing.

The Master Client is still a game client, so this architecture should not be represented as a dedicated server with comprehensive anti-cheat guarantees.

## Offline and local multiplayer

Offline mode creates a local Photon session, allowing the same gameplay logic to be used without an online room. GameMode maintains local player slots and their associated controllers.

- [LocalPlayerSlot](../Assets/_Game/Scripts/Player/LocalPlayerSlot.cs) represents local player state.
- [LocalPlayerJoinListener](../Assets/_Game/Scripts/Player/LocalPlayerJoinListener.cs) detects input from available devices and permits joining during the waiting-for-players state.
- [PlayerController](../Assets/_Game/Scripts/Player/PlayerController.cs) pairs input devices through Unity Input System and handles device loss/reconnection.
- [StatusBarLayoutSwitcher](../Assets/_Game/Scripts/UI/StatusBarLayoutSwitcher.cs) supports the player status UI layout.

Online and local modes should be tested separately; hybrid online/local play is not asserted here.

## Maintainability and future improvements

The current architecture is a practical solution for an academic multiplayer game. Potential future work includes separating room/session management from gameplay rules, reducing coupling between network messages and game state, documenting ownership rules, and adding repeatable tests for late joining, host migration, disconnects and controller reconnection.

## Testing

ParrelSync is included for multiplayer testing with multiple Unity instances. Before distribution, validate the standalone build with two and three online clients and up to three local players. See the [release checklist](Release-Checklist.md).
