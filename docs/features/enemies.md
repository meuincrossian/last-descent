# Enemies (feature/enemies)

Enemies, their server-side AI, the spawn pillars and the NavMesh bake tool.
Namespace `LastDescent.Enemies`. Rebuild everything with `LastDescent/Build/Enemies`
(`-executeMethod LastDescent.EditorTools.EnemiesBuilder.Build -quit`).

## Classes

| Class | Role |
|---|---|
| `EnemyDefinition` (SO) | Stats, art refs, attack (melee/ranged, windup, cooldown, lunge, projectile), contact damage, knockback resistance, aggro radii, gold/scrap value, drop table, tier flags. |
| `WaveDefinition` / `EncounterDefinition` (SO) | Weighted pool + budget + max count per wave; list of waves + delays for a room fight. |
| `CorridorPressureDefinition` (SO) | Pool + `TrickleSettings` (total count, start delay, interval ramp start→end, burst range, alive cap). |
| `BossPylonDefinition` (SO) | Endless trickle; per-level interval scale, extra burst, extra alive cap. |
| `WaveComposer` | Pure: random budget-bounded wave from a weighted pool (Core `WeightedRandom`). |
| `SpawnProgram` → `RoomEncounterProgram`, `TrickleProgram` → `BossPylonProgram` | Pure: what to spawn and when, fed with dt + alive count. |
| `EnemySpawnPillar : NetworkBehaviour, IEnemySpawner` | Registers in `SpawnerRegistry` (OnEnable). Runs the program for the mode, spawn telegraph (0.6 s, all machines), light flare, `ServerPause`, `ServerStop`, `SetPressure(level)`, raises `EncounterCleared` / `PressureCleared`, server event `EnemySpawned`. |
| `SpawnTelegraph` | Pooled floor ring (PrimeTween). |
| `Enemy : NetworkBehaviour, IEnemyContext` | Server-only AI. Target = nearest living Team.Player `IDamageable` on layer Player within aggro radius (smaller radius in CorridorPressure; walks to the goal otherwise and attacks the goal when reached). Melee: overlap circle in front (+ optional lunge). Ranged: authoritative projectile on server + cosmetic copies via RPC. Contact damage via `OnCollisionStay2D`. Windup tints the sprite (NetworkVariable). Static `AnyKilled(enemy, killer)` event. |
| `EnemyStateMachine`, `EnemyState` → `IdleState`, `ChaseState`, `AttackState` (windup → strike → recover), `StunnedState`, `DeadState` | Pure FSM. Death and status stun are global transitions; big knockback (`knockback × (1 − resistance) ≥ threshold`) calls `Stun`. Enable `Enemy._logTransitions` to log transitions. |
| `EnemyMotor` | NavMeshAgent plans (updatePosition/Rotation/UpAxis = false); a **Dynamic** Rigidbody2D moves by steering `linearVelocity` toward the path corner with finite acceleration, so `Health`'s knockback impulse slides visibly; `Release()` stops steering while staggered. Falls back to straight-line steering without a NavMesh. Speed × `StatusEffects.SpeedMultiplier`. |
| `EnemyAnimationDriver` / `EnemyAnimNames` | The pack controllers have no parameters: states `Idle/Move/Attack/Hit/Death_Front/Back/Left/Right` are played with `Animator.Play`; NetworkAnimator (server authority) replicates the state. |
| `EnemyProjectile` | Layer EnemyProjectile, Dynamic Rigidbody2D, trigger, stops on `Layers.ProjectileBlockers`, pooled. |
| `EnemyRewards` | Gold → avatar whose `OwnerClientId == DamageInfo.SourceClientId` (killing hit recorded via `Health.CanBeDamaged`), Scrap → `PlayerRegistry.WithRole(Defender)` when the enemy was spawned in CorridorPressure, loot spawn (NGO `Spawn` if the prefab has a NetworkObject). |
| `EnemiesNavMeshTool` (editor) | Adds/configures `NavMesh2D` (NavMeshSurface rotated −90° X + CollectSources2d, default area Not Walkable), Ground tilemap walkable, Walls tilemap + Obstacle/Cover prop sprites not walkable, bakes, saves the NavMeshData next to the scene and saves the scene. |

## Assets (`EnemiesBuilder`)

- Prefabs `Assets/_Project/Prefabs/Enemies/`: **networked** `Enemy_Slime`, `Enemy_Goblin_Dagger`, `Enemy_Goblin_Archer`,
  `Enemy_Skeleton_Sword`, `Enemy_Skeleton_Archer`, `EnemySpawnPillar`, `EnemySpawnPillar_Easy` (room 2), `_Medium` (3), `_Hard` (4),
  `BossPylonSpawner` (room 6). Not networked: `EnemyArrow`, `EnemyBoneArrow`, `SpawnTelegraph`.
- Data `Assets/_Project/Data/Enemies/`: `Definitions/Enemy_*.asset`, `Waves/Wave_*.asset`, `Encounter_Easy/Medium/Hard`,
  `Pressure_Easy/Medium/Hard`, `BossPylon_Default`, `Art/spawn_ring.png`.

Enemy prefab root: Rigidbody2D (Dynamic, gravity 0, rotation frozen, damping 3), CircleCollider2D at the feet, layer Enemy,
NetworkObject, NetworkTransform (server, XY only), NetworkRigidbody2D, Health (Team.Enemy, knockback scale = 1 − resistance),
StatusEffects, NavMeshAgent, SortingGroup + YSortOrder, NetworkAnimator, Enemy; child `Visual` = the pack prefab.

## Tuning (15–20 min run)

| Room | Waves | Enemies | Pool |
|---|---|---|---|
| Easy (r2) | 2 × (budget 3, max 2) | 4 | Slime, Goblin Dagger (≤1/wave) |
| Medium (r3) | budgets 4/5/6, max 2/3/3, next wave at ≤1 alive | 6–8 | + Goblin Archer, Skeleton Sword (≤1/wave) |
| Hard (r4) | budgets 8/10/11, max 3/4/5 | ~10–12 | Dagger, Archers, Skeleton Sword/Archer (≤2/wave each) |

Corridor pressure: Easy 12 enemies (8 → 5 s, ≤4 alive), Medium 18 (7 → 4 s, ≤6), Hard 20 (6 → 3.5 s, ≤7).
Boss pylon: first spawn 10 s, every 9 s, 1 enemy, ≤3 alive; each `SetPressure` level ×0.7 interval, +1 burst, +2 alive cap.

## Scene integration (lead)

1. Place `EnemySpawnPillar_Easy/Medium/Hard` at `EnemySpawner_r2_8`, `EnemySpawner_r3_13`, `EnemySpawner_r4_20`
   (or parent them there). Fill `_spawnPoints` with the scene's `EnemySpawn_r2_9..12`, `EnemySpawn_r3_14..19`, `EnemySpawn_r4_21..29`
   (empty → child transforms → 6-point ring). Assign `_light` = the room's `RoomController.spawnerLight` (FlickerLight2D gets boosted).
   Set `RoomController.ExternalEncounter = true` on rooms 2–4.
2. Boss room: four `BossPylonSpawner` instances (all `_roomId` 6 — `SpawnerRegistry.ForRoom` returns only the first, so
   Boss should hold direct references) → `ServerBegin(SpawnerMode.BossPylon, null)`, `SetPressure(1)` at 30 s, `ServerStop(true)` when a pylon breaks.
3. Flow: `SpawnerRegistry.ForRoom(id).ServerBegin(RoomEncounter, null)` → `EncounterCleared`; then for the corridor
   `ServerBegin(CorridorPressure, sealCore.transform)` → `PressureCleared`; `ServerPause(s)` for the "pillar rests" rule.
   Corridor enemies spawn around the pillar inside the cleared room and walk through its door to the goal — keep that door open.
4. Register the networked prefabs above in the NetworkManager prefab list.
5. Drop tables: each `Enemy_*.asset` has three labelled lines with empty `PickupPrefab`
   (Energy orb 35–45 %, Health potion 4 %, Weapon/trap item 2 %). Assign the pickup prefabs (with NetworkObject).
6. NavMesh: open the final scene and run `LastDescent/Enemies/Setup + Bake NavMesh`
   (or `EnemiesNavMeshTool.SetupAndBake(true)`). Dry run on AncientDungeon: 921 triangles, complete paths from room 2 to every room.

## Known gaps

- Bot and host share `OwnerClientId`; gold for a hit with the host's id goes to the human avatar. Needs a Core way to tell bot hits apart.
- Default Humanoid agent type (radius 0.5) is used for the bake; corridors are wide enough, but a smaller agent type would hug walls better (ProjectSettings change, not done).
- No hurt flash / damage numbers here (FX feature listens to `Health.Damaged`). Audio: none (no hooks needed beyond `Health`/`AnyKilled`).
- Collider sizes are estimates for the pack sprites (2.6 scale); check in play.
