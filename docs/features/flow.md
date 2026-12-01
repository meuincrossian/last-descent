# Flow — run progression, shards, trader, win/lose

Namespace `LastDescent.Flow`, code in `Assets/_Project/Scripts/Runtime/Flow/`, builders in `Assets/_Project/Scripts/Editor/Flow/`.

## What it does
`RunDirector` (server state machine over `RoundPhase`, synced as a NetworkVariable; raises `GameEvents.PhaseChanged` on every machine):

| Phase | Server behaviour | Ends when |
|---|---|---|
| Lobby | Only corridor-1 gates open. `LobbyRack` gives each player one starting melee weapon + one armor. | `MinPlayers` registered and every living player is inside Room2 |
| Round1Easy | Room2 gates close, pillar r2 `RoomEncounter`. | r2 `EncounterCleared` → Shard I (Ember, anyone) reveals + auto-collects → tremor (shake + notify) |
| RoleSplit | Corridor-2 gates open, Room3 exit closed, guide line pillar r2 → split gate. | First living player past `Gate_c2_entrance` (+margin) = Attacker, other = Defender (`ServerAssignRole`). Gate slams (shake), Defender teleported back if they slipped through, two `RoleChest`s spawn |
| Round2Medium | Pillar r3 `RoomEncounter` (Attacker). Defender: Seal Core c2 active, BuildZone c2 active, pillar r2 `CorridorPressure` → core, then `ServerPause(PillarRestSeconds)`. | Room3 cleared → r2 `ServerStop(true)`, core/zone off, corridor-3 gates open for the Attacker. Attacker enters Room4 → next |
| Round3Hard | Room4 entrance closes behind the Attacker, pillar r4 `RoomEncounter`. `Gate_c2_entrance` opens for the Defender only; Seal Core c3 + BuildZone c3 active. Pillar r3 `CorridorPressure` starts when the Defender stands in BuildZone c3 (or after `DefenderRelocateTimeout`). | r3 `PressureCleared` → Shard II (Arcane, Defender). Room4 cleared → Shard III (Crimson, Attacker) → Reunion. If the corridor is still fighting, r3 is stopped (no new spawns) and Shard II drops once its enemies are dead (anti soft-lock) |
| Reunion | All gates except the boss gate open; trader stock rolled. | Anyone enters Room5 |
| Trader | Guide line trader → boss gate. | Anyone enters the vestibule |
| BossVestibule | With shards I–III: `ResonanceFX` (three coloured beams converge) then the boss gate opens. Otherwise a hint `n/3 shards`. | Everyone alive inside Room6 (stragglers teleported in after `BossGatherSeconds`) |
| Round4Boss | Boss gate closes, `BossEncounter.Requested(spawn)`. Death = downed, revive rules apply. | Boss calls `BossEncounter.ReportDefeated(pos)` → downed players revived → Shard IV (Abyss) at the boss → `SealAssemblyFX` (4 shards rise, merge into the Ancient Seal, altar opens, map projection) → altar reward (`AltarGold` per player + optional relic item) → notify "The seal is restored. The next gate awaits." |
| Victory / Defeat | `GameEvents.RunEnded(true/false)`. Defeat stops every pillar, disables control and after `RestartDelay` reloads the scene through `NetworkManager.SceneManager.LoadScene` (Single). | — |

Other classes
- `SealCore` (NetworkBehaviour, `Health` Team.Player, layer Player, tag `SealCore` if it exists): damageable only while active, raises `GameEvents.SealCoreChanged`; destroyed → Defeat.
- `SurvivalSystem`: normal rooms any player death → Defeat; boss room → downed (`GameEvents.PlayerDowned`), partner within `ReviveRadius` for `ReviveSeconds` revives (reviver's control is disabled while reviving, can still be hit), `Health.Revive(ReviveHealthFraction, 0.2)`; all down → Defeat. Progress via `GameEvents.ReviveProgress` (-1 = cancelled).
- `ShardSystem`: team bitmask NetworkVariable, reveal → ~1 s glow → flies to the collector (`ShardRules`: II Defender, III Attacker, I/IV anyone, falls back to anyone alive) → bit set → `GameEvents.ShardCollected` + notify on every machine.
- `GuideLine` + `GuideDirector`: static floor rune line (LineRenderer, tiled rune texture, shimmer, particles). The director syncs a `GuideStep`; each machine shows the route for the local player's role, so split players only see their own path.
- `Trader` (spawns the pack `Merchant` prefab as a local visual) + `ShopPedestal` ×4: stock rolled once per run (`ShopPool`, one restocking potion guaranteed), buy with the buyer's Gold; gold is only spent if `IItemReceiver.TryReceive` accepts (so "carry 1 potion" is enforced by the player's receiver; potions restock).
- `RoleChest` (role-locked, rolls an `ItemPool` on open, drop-in tween) and `LobbyRack`.
- Pure logic (EditMode-tested): `PhaseTable`, `ShardInventory`/`ShardRules`, `SurvivalRules`/`ReviveTimer`, `StockRoller`.

## Hooks for other features
- **Boss**: subscribe `LastDescent.Flow.BossEncounter.Requested` (server, arg = spawn point) and call `BossEncounter.ReportDefeated(Vector2 where)` (or `RunDirector.ReportBossDefeated`) once on the server. `GameEvents.RaiseRunEnded(true)` during Round4Boss is accepted as a fallback (Shard IV then drops at the boss spawn), but it makes the UI see "run ended" before the cinematic — prefer `ReportDefeated`.
- **Restart**: `RunDirector.RunRestarting` (static, server) fires just before the reload. After the reload the director teleports players to `PlayerStart_r1_0`, sets role None, revives/heals, zeroes wallets and re-enables control. Inventory/loadout reset and the max-HP lost to revives are not reachable through Core contracts — the Player/Net features must reset them (or player objects must be respawned).
- **Enemies**: pillars must register in `SpawnerRegistry` with `RoomId` 2/3/4 and raise `EncounterCleared`/`PressureCleared`. Missing pillars are replaced by a `MissingSpawnerFallbackSeconds` timer so the flow can be tested alone.
- **Player**: `IInteractable.Interact` is expected to be called on the server; Flow interactables have a solid `BoxCollider2D` + trigger `CircleCollider2D` (r 1.1) on the root, layer Obstacle.

## Assets (run `LastDescent/Build/Flow`)
- Data `Assets/_Project/Data/Flow/`: `FlowTuning`, `Shard_Ember/Arcane/Crimson/Abyss`, `ItemPool_LobbyWeapons/LobbyArmor/AttackChest/DefenseChest`, `ShopPool_Trader`, materials `FlowGlow`, `FlowRuneLine`, `Textures/*.png` (procedural shard, rune, glow, seal, map).
  Pools are auto-filled from every `ItemDefinition` under `Assets/_Project/Data` by type/asset-name keywords (sword/knife/dagger = melee, trap names, armor, potion…). Re-run the builder after the item features are merged, then review the pools by hand.
- Prefabs `Assets/_Project/Prefabs/Flow/`: `RunDirector`, `SealCore`, `RoleChest_Attack`, `RoleChest_Defense`, `LobbyRack`, `ShopPedestal`, `Trader` (all with NetworkObject), `ShardPickup`, `GuideLine`, `ResonanceFX`, `SealAssemblyFX` (local visuals).

## Scene wiring
`LastDescent.EditorTools.FlowSceneWiring.Wire()` (menu `LastDescent/Wire/Flow (open scene)`) on the game scene. It refuses `Assets/Scenes/AncientDungeon.unity`. It creates a `Flow` root with the director, cores (`x = entrance gate − 2`), BuildZones (between the corridor's gates, 8 tall), chest/defender points, lobby rack, trader + pedestals on `ShopItem_r5_1..4`, FX, guide routes, and disables `BossVestibuleTrigger`. `WireTestScene()` does the same on a fresh copy `Assets/_Project/Scenes/Flow_Test.unity`.
`RoomController.ExternalEncounter` is runtime-only, so `DungeonMap.Awake` sets it on every room.

## Tunables
All in `FlowTuning`: `MinPlayers` (2; 1 to test solo — the lone player becomes Attacker and the defense steps are skipped), gate cross margin, pillar rest, relocate timeout, shard glow, tremor/slam strength, resonance/assembly durations, boss gather time, altar gold, revive seconds/radius/HP fraction/max-HP penalty, restart delay.

## Known gaps
- Tag `SealCore` does not exist in `TagManager` (ProjectSettings is off-limits); `ProjectSetup` should add it, then re-run the builder.
- In-scene placed NetworkObjects (director, cores, rack, pedestals, trader) need no prefab registration; `RoleChest_Attack/Defense` are spawned at runtime and **must** be in the network prefab list.
- Restart relies on NGO scene management being enabled.
- Visual FX are untested in play mode (batch mode only); sprite choices from the tileset (`shelf_weapons_*`, `armor_*`, `pedestal_*`, `chest`) and positions may need art tweaks.
