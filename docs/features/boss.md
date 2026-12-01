# Boss — Guardian fight (Room 6)

Namespace `LastDescent.Boss`, code in `Assets/_Project/Scripts/Runtime/Boss/`, editor tools in
`Assets/_Project/Scripts/Editor/Boss/`, tests in `Assets/_Project/Tests/EditMode/Boss/`.

## What it does
The Guardian waits at `BossSpawn_r6_6`. When `BossEncounter.Request()` is called (by Flow, on the server):
1. **Intro.** `BossEncounter.IntroStarted(focus, seconds)` fires on every machine, and the boss roars (red shockwave, particles, glow spike, `GameEvents.RaiseShake`).
2. **Fight.** Four pylons turn on. Each one feeds 1/4 of the boss armor and shows a tether. The fight clock starts:
   - **10 s:** each standing pylon calls `IEnemySpawner.ServerBegin(SpawnerMode.BossPylon, null)`.
   - **30 s:** each standing pylon gets `+EscalationArmorPerPylon` armor and calls `ServerBegin` again (this is the escalation signal, see the gaps below). "Armor grows" notify.
   - **Enrage (180 s by default):** the boss attacks and moves faster.
3. **Phase 2** starts at 50 % HP: shorter windup, recover, idle and cooldowns (×0.75), +25 % move speed, +6 projectiles per ring, a bigger slam and a faster charge.
4. **Pylon destroyed** (Health reaches 0): its armor quarter is removed, `ServerStop(true)` runs (spawning stops and its minions die), it plays a big burst and shake, and it stays as dark rubble.
5. **Death.** `BossEncounter.DeathStarted(pos)` fires on all machines, followed by the death FX sequence (staggered bursts and growing shakes, a white flash, then the body fades). Every pylon calls `ServerStop(true)`. After `DeathSequenceDuration`, **`BossEncounter.Defeated(pos)` fires on the server only**, and Flow spawns Shard 4 at `pos`.

### Armor model: shield pool
`BossArmorPool` keeps one slice per pylon. Damage drains the armor first, spread evenly over the slices that still have armor, and only the overflow reaches HP (through `Health.ModifyIncoming`). A slice regenerates `ArmorRegenPerPylonPerSecond` once `ArmorRegenDelay` seconds pass with no armor hit. That is why the Defender has to destroy the pylons. A destroyed pylon's slice is gone for good.
`GameEvents.BossArmorChanged(fraction, activePylons)` is raised on every machine. `fraction` is current armor divided by the armor you would have with all 4 pylons standing, so each dead pylon lowers the cap by 25 %.

### Attack loop
`AttackCycle` runs Idle (walk to the nearest player) → choose → Windup (red telegraph, boss glows red) → Execute → Recover → Idle.
`AttackSelector` picks a weighted-random attack, respecting cooldown, minimum phase, range and `CanUse`.

| Attack | Asset | Behaviour |
|---|---|---|
| `SlamAttack` | Attack_Slam | Pulsing red circle, then AoE damage + knockback + shake |
| `ProjectileRing` | Attack_ProjectileRing | 2 rotated radial waves of `BossProjectile` (layer EnemyProjectile) |
| `ChargeAttack` | Attack_Charge | Red lane telegraph (cut short at walls), then a dash that hits each player once |
| `SummonPulse` | Attack_SummonPulse | Only while a pylon stands; every pylon burst-spawns (`ServerBegin` again) |

Contact damage applies when a player touches the boss body (cooldown per player).

## Classes
- Pure logic, unit tested: `BossArmorPool`, `BossTimeline` (+`BossCue`), `AttackSelector` (+`IAttackOption`), `AttackCycle` (+`AttackState`), `BossDefinition.PhaseFor`.
- Data: `BossDefinition` (SO), `BossAttack` (abstract SO) → `SlamAttack`, `ProjectileRing`, `ChargeAttack`, `SummonPulse`.
- Network: `Guardian` (implements `IBossAttackHost`), `ArmorPylon`, `BossProjectile`. All are server-authoritative. Clients get state through NetworkVariables and RPCs.
- Hooks: `BossEncounter` (static): `Request()`, `Requested`, `IntroStarted`, `Started`, `PhaseChanged`, `Enraged`, `DeathStarted`, `Defeated`, `IsActive`.
- Visuals (local only, pooled): `GuardianVisual`, `ArmorShieldVisual`, `BossFx`, `Telegraph` → `CircleTelegraph` / `LineTelegraph`, `ShockwaveFx`.

## Assets (from `LastDescent/Build/Boss` → `BossBuilder.Build()`)
- `Assets/_Project/Data/Boss/Guardian.asset` and `Data/Boss/Attacks/*.asset`. The builder keeps existing values: delete an asset to reset it.
- Networked prefabs (each has a NetworkObject): `Prefabs/Boss/Guardian.prefab`, `Prefabs/Boss/ArmorPylon.prefab`, `Prefabs/Boss/BossProjectile.prefab`.
- FX prefabs (not networked): `Prefabs/Boss/FX/{CircleTelegraph,LineTelegraph,Shockwave,BigBurst}.prefab`. Generated sprites and the particle material are in `Prefabs/Boss/Art/`.

## Scene integration
- `BossSceneWiring.Wire()` (menu `LastDescent/Wire/Boss (open scene)`) adds a `[Boss]` root to the open scene. It puts the Guardian at `BossSpawn_r6_6` and `ArmorPylon_0..3` at center ± (8, 8) (NW, NE, SE, SW), and fills `Guardian._pylons` and each `ArmorPylon._tetherTarget`. The scene is not saved.
- `BossSceneWiring.CreateTestScene()` copies the map to `Assets/_Project/Scenes/Boss_Test.unity` and wires it there.
- Each pylon needs an `IEnemySpawner` component on the same GameObject (Enemies feature).
- To debug without Flow, use the context menu **"Debug: Request fight"** on the Guardian while hosting.

## Swapping the temporary art
The boss body is the child `Guardian/Visual`: a SpriteRenderer plus an Animator with the Skeleton_Sword controller, scaled ×3 (7.8) and tinted purple. To use real art:
1. Replace the sprite and the controller.
2. Use states named `Idle_/Move_/Attack_/Hit_/Death_` + `Front/Back/Left/Right`, or change the prefixes on `GuardianVisual`.
3. Set the Visual's scale and the `GuardianVisual._tint` (white = no tint).

The aura (`Aura`), light (`Glow`) and armor bubble (`Shield`) are siblings of `Visual` and stay. If the body size changes, update the root `CircleCollider2D` and `Guardian._bodyRadius`. The pylon art is the map pack's 3×3 spawn-pillar tiles (`ArmorPylon/Visual/rRcC`) with its loop animator.

## Tunables
Everything is in `Guardian.asset`: HP 2400, speed 2.2, armor 150/pylon (+150 at 30 s), regen 12/s after 4 s, pylon HP 320, timings 10/30/180 s, phase 2 at 50 %, tempo values, idle range, intro 2.5 s, death 3 s. Weights, cooldowns, windup/recover and damage are on each attack asset.

## Known gaps
- `IEnemySpawner` has no "escalate" or "burst" API, so the 30 s escalation and SummonPulse call `ServerBegin(BossPylon)` again. The spawner must treat a repeated BossPylon begin as "send a wave now / raise the rate". The proposed Core addition is below.
- Boss movement steers straight at the target with `linearVelocity` (open room, no NavMesh), so it can get caught on cover props.
- Audio: there are no audio hooks beyond the events above.
- Nothing has been play-tested with players yet: there is no NetworkManager or player in this branch.
