# Aedes Invasion

**A cooperative 2D arcade shooter about dengue prevention, built with Unity and C#.**

![Unity 6.3](https://img.shields.io/badge/Unity-6.3-222222?logo=unity)
![C Sharp](https://img.shields.io/badge/C%23-Programming-512BD4)
![Photon PUN](https://img.shields.io/badge/Photon-PUN-00AEEF)
![Players](https://img.shields.io/badge/Players-1%E2%80%933-287D46)
![Version](https://img.shields.io/badge/Project%20version-1.0-blue)

## About the game

Inspired by classic arcade shooters such as Space Invaders, Aedes Invasion puts players in the role of health agents defending a home against waves of mosquitoes. Players must survive increasingly challenging enemy formations, eliminate mosquito breeding sites and work together to prevent the spread of dengue.

Developed as an academic Digital Games project, it combines retro pixel art with accessible, action-oriented educational gameplay.

## Features

- Online cooperative multiplayer through Photon PUN rooms (up to three players).
- Offline single-player and local cooperative multiplayer (up to three players on one device).
- Wave-based combat, mosquito hordes and a queen boss.
- Mosquito breeding sites, defensive barriers, pickups, lives and player revival.
- Keyboard and gamepad input, on-screen tutorials and adaptive player status UI.
- Retro pixel-art presentation, audio and visual feedback.

## Technical overview

The online mode uses Photon Unity Networking (PUN). A Master Client coordinates shared gameplay decisions, while clients exchange state and gameplay events through Photon rooms, networked objects and RPCs. This is a client-hosted authority model using Photon infrastructure, not a dedicated authoritative gameplay server or a direct peer-to-peer transport.

Offline play reuses Photon Offline Mode and the same gameplay systems. Additional local player slots pair input devices with individual player controllers using Unity's Input System.

See [Technical architecture](Documentation/Architecture.md) for implementation details and direct links to relevant scripts.

### Technology stack

| Technology | Role |
| --- | --- |
| Unity 6000.3.18f1 | Game engine |
| C# | Gameplay and systems programming |
| Photon PUN | Online rooms, RPCs and networked gameplay |
| Unity Input System | Device pairing and player input |
| Universal Render Pipeline | Rendering |
| TextMesh Pro / uGUI | User interface |
| ParrelSync | Multiplayer testing support |
| Git LFS | Binary asset versioning |

## Development history

The project preserves two early milestones alongside the current implementation:

| Branch | Milestone |
| --- | --- |
| [original-space-invaders](https://github.com/PauloHC5/ProjetoMultiplayer/tree/original-space-invaders) | Original arcade prototype |
| [make-space-invaders-multiplayer](https://github.com/PauloHC5/ProjetoMultiplayer/tree/make-space-invaders-multiplayer) | Multiplayer adaptation of the prototype |
| [main](https://github.com/PauloHC5/ProjetoMultiplayer/tree/main) | Aedes Invasion |

## Programming contributions

Programming: [PauloHC5](https://github.com/PauloHC5).

- Gameplay architecture and wave progression.
- Multiplayer integration, synchronization and room/lobby flow.
- Player controllers, enemy behavior, spawning, pickups and shared game state.
- Offline and local multiplayer support, input-device pairing and UI integration.
- Iteration on tutorials and gameplay feedback based on playtesting.

The game was developed as a team project; programming attribution does not imply sole authorship of its artwork, audio or other creative assets.

## Running the project

1. Install [Unity Hub](https://unity.com/download), Unity Editor **6000.3.18f1** and [Git LFS](https://git-lfs.com/).
2. Clone the repository and retrieve the LFS assets:

   ```bash
   git lfs install
   git clone https://github.com/PauloHC5/ProjetoMultiplayer.git
   cd ProjetoMultiplayer
   git lfs pull
   ```

3. Open the repository root in Unity Hub and let Unity import assets and restore packages.
4. Open `Assets/_Game/Scenes/SplashScene.unity` and enter Play Mode.
5. Choose offline or online play from the menu. Online play requires a working Photon configuration and network access. If necessary, configure your own authorized Photon PUN application in Unity; do not publish private credentials.

For a standalone build, use Unity's Build Profiles and the configured splash, menu and game scenes.

## Repository layout

```text
Assets/
  _Game/           Game-specific scripts, scenes, sprites, audio and settings
  Resources/       Runtime-loaded prefabs and assets
  Photon/          Photon networking dependencies
  External Assets/ Third-party assets
Packages/          Unity package manifest and lockfile
ProjectSettings/   Unity project configuration
Documentation/     Technical and release documentation
```

## Download and project status

The Unity project is at version 1.0. A downloadable release and the itch.io page can be linked here once their publication details are confirmed.

See the [changelog](CHANGELOG.md) and [release checklist](Documentation/Release-Checklist.md).

## Credits and usage

Aedes Invasion was created as a team academic project. Third-party packages, artwork, fonts, audio and other assets may be subject to separate licenses and attribution requirements. Consult the notices and license files included with the corresponding assets.

No blanket open-source license is granted by this repository. Public access does not imply permission to redistribute or reuse all included materials.
