# Net + Bot + DebugTools

Branch `feature/net-bot`. Namespaces `LastDescent.Net`, `LastDescent.Bot`, `LastDescent.DebugTools`.

## What it does
- **Online co-op** through Unity Sessions + Relay: the host gets a 6-character join code; the friend types it in.
- **Solo with Bot**: `NetworkManager.StartHost()` on loopback (127.0.0.1:7777, then the next 3 ports). No internet or Unity Cloud needed. The bot is a second player object owned by the server.
- **Bot teammate**: drives a player through `IPlayerIntent` on the server, exactly like a human's `PlayerInputReader`.
- **Debug overlay** (IMGUI, F1). A temporary test panel, not the real UI.

## Classes
| Class | Role |
|---|---|
| `Net.NetworkBootstrap` | On the bootstrap prefab. Keeps one persistent NetworkManager across scene reloads (a second copy destroys itself). Approves connections: at most 2, no automatic player object, no remote joins while solo. |
| `Net.SessionService` (SceneSingleton) | `InitializeAsync`, `CreateSessionAsync` (returns the join code), `JoinByCodeAsync`, `StartSoloWithBot`, `LeaveAsync`. Events: `StateChanged`, `JoinCodeReady`, `Error`. Properties: `State`, `Mode`, `JoinCode`, `LastError`, static `CurrentMode`. If the project is not linked to Unity Cloud it raises a clear error, and solo still works. |
| `Net.JoinCode` | Pure helper that normalizes codes (upper-cases them, drops spaces, `-` and `_`) and validates them (6–8 characters, A–Z or 0–9). |
| `Net.PlayerSpawner` (in-scene NetworkObject) | Server. Spawns each client's PlayerObject at the spawn point; the second player is offset by (1.5, 0). In solo it also spawns the bot (`BotMarker.ServerSetBot(true)`, owned by the server). Objects use `destroyWithScene: true`, so a restart clears them. |
| `Net.NetworkSceneFlow` | `NetworkSceneFlow.RequestRestart()` reloads the game scene through `NetworkManager.SceneManager` (host only; clients are ignored). With no network running it reloads locally. |
| `Bot.BotMarker` (NetworkBehaviour) | A networked `IsBot` flag that every machine can read. |
| `Bot.BotIntent` | `IPlayerIntent` implementation with setters and `Press*()` methods. |
| `Bot.BotBrain` | Server-only decision layer: senses → state machine → behaviour → intent. Reflexes: drink a potion below 35% HP, dodge incoming enemy projectiles. |
| `Bot.BotStateMachine` | Pure decision logic (states: Idle, Follow, Fight, Defend, BuildTraps, Push, Kite, Loot, Revive, AttackBoss, AttackPylon). |
| `Bot.BotSenses` | Finds the partner, enemies, boss, pylons, chests, the active BuildZone, running pillars and incoming projectiles. Uses Core types and Physics2D only. |
| `Bot.BotNavigator` | Routes with `NavMesh.CalculatePath` on the 2D navmesh. Without a navmesh it steers directly and avoids walls with circle-cast whiskers. |
| `Bot.TrapCellPicker` | Pure function: the free cell nearest the corridor center line, spaced from other traps, nearest to the bot. |
| `Bot.BreadcrumbTrail` | Partner path history, so the bot walks where the partner was about 3 s ago. |
| `Bot.BotSettings` (SO) | All tunables (`Assets/_Project/Data/Bot/BotSettings.asset`). |
| `DebugTools.DebugOverlay` | Session panel (Host Online / Join + code field / Solo with Bot / Leave), phase, role, HP, Gold, Scrap, shards, seal core, boss armor, bot state, last notifications. Cheats (editor and dev builds, host only): +100 gold, +100 scrap, god mode, kill all enemies, skip to phase, restart. |
| `DebugTools.DebugBoot` | When the scene is played with no session, opens the overlay. `_autoStartSolo` is an option. |
| `DebugTools.DebugHooks` | Static hooks: Flow sets `DebugHooks.SkipToPhase`; `DebugHooks.KillAllEnemies` is optional. |
| `DebugTools.DebugCheats` | Server-side cheat actions. |

## Bot behaviour
- **Start**: waits `StartDelay` (3 s). Then it follows the partner's path about `FollowDelay` (3 s) behind, and goes straight to the partner if more than 9 units away.
- **Together phases** (lobby, round 1, reunion, trader, vestibule): follows the partner. It fights enemies within 7 units but stays within 8 units of the partner. It holds Fire when an enemy is within 6.5 units (weapons auto-aim). It never loots here, because shared chests and the trader belong to the human.
- **Defender** (while a BuildZone is active): stays on the corridor center line. With Scrap ≥ `MinScrapToBuild` and every `BuildInterval` seconds, it picks a cell (`TrapCellPicker`), sets `PointerWorld`, fires `SlotSelected` (cycling `TrapSlots`) and `PrimaryPressed`. It tries each cell only once. It fights enemies closer than 4.5 units.
- **Attacker** (RoleSplit / Round2 / Round3): pushes toward the nearest enemy, then a running pillar, then +x. It kites when an enemy is closer than 2.5 units. It opens chests (`InteractPressed`, one try per chest) when no enemy is within aggro range.
- **Boss** (Round4Boss): revives a downed partner by standing next to them. Otherwise the Defender attacks the nearest pylon (an enemy `Health` that also has an `IEnemySpawner`) and the Attacker attacks the boss (the nearby enemy with the highest max HP).
- The bot is never required to progress: it only presses the same inputs a human could.

## Disconnect rule
- Partner leaves during the **Lobby**: a notification, and the slot frees up.
- Partner leaves **mid-run**: `Notify("Your partner disconnected. The run is over.")`, the static event `PlayerSpawner.PartnerLost` and `GameEvents.RaiseRunEnded(false)` fire on the host. Flow's defeat or restart handles the rest.
- **Client** loses the host: an error message, then `LeaveAsync` brings it back offline and reloads the scene.

## Wiring (lead)
1. Run `LastDescent/Build/Net` **after** merging the Player feature. That creates `Prefabs/Bot/PlayerBot.prefab` (a variant of Player.prefab with BotMarker + BotIntent + BotBrain and PlayerInputReader disabled) and fills `PlayerSpawner._playerPrefab` / `_botPrefab`.
2. Register `PlayerBot.prefab` and `Player.prefab` in `Assets/DefaultNetworkPrefabs.asset`.
3. In the Game scene, add `Prefabs/Net/NetworkBootstrap.prefab` and `Prefabs/Net/PlayerSpawner.prefab`. Set `PlayerSpawner._spawnPoint` to `PlayerStart_r1_0`.
4. Add the Game scene to the Build Profile scene list (needed by the NGO scene manager for restarts).
5. Player feature:
   - `IPlayerAvatar.IsBot` returns `GetComponent<BotMarker>()?.IsBot`.
   - When IsBot, read intent from `BotIntent` and do **not** enable `PlayerInputReader`, even though the host owns the bot.
   - Bot input is applied on the server (the host is the owner), so owner-authoritative movement works.
6. Flow: set `DebugHooks.SkipToPhase = phase => ...` (server). It may call `NetworkSceneFlow.RequestRestart()` for "play again".
7. Traps: make sure `BotSettings.CellSize` / `GridOrigin` match the trap grid.

## Online setup (user, once)
1. Unity Editor: **Edit → Project Settings → Services**. Sign in, then **Link** the project to a Unity Cloud project (create one if needed). `Application.cloudProjectId` must not be empty.
2. Unity Cloud Dashboard (cloud.unity.com) → your project:
   - **Multiplayer → Relay**: enable it (the free tier is fine).
   - Also enable **Lobby**: Sessions uses it for join codes.
3. **Authentication**: anonymous sign-in is on by default (Player Authentication → Identity providers → Anonymous).
4. In Play mode, press F1:
   - **Host Online** shows the code.
   - On a second machine or a ParrelSync/Multiplayer Play Mode clone: type the code and press **Join**.

## Known gaps
- Cheats and restart work on the host only.
- The bot cannot know trap prices or potion stock. It retries on cooldowns and moves on.
- The Defender bot does not upgrade or sell traps, gift gold or send supplies.
- Boss detection is a heuristic (highest max HP during Round4Boss). Pylon detection relies on pylons carrying `IEnemySpawner`.
- `IsSplitPhase` assumes the Attacker and Defender are apart in RoleSplit/Round2/Round3.
