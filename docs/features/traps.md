# Traps (Defender build system)

Branch `feature/traps`, namespace `LastDescent.Traps`. Re-implements the art pack's trap set
(`Assets/Scripts/Traps`, untouched) on top of Core `Health` / `DamageInfo` / `StatusEffects` / `Wallet`,
server-authoritative under NGO. Traps only damage `Team.Enemy`.

## Classes

| Folder | Class | Role |
|---|---|---|
| Data | `TrapDefinition : ItemDefinition` | prefab, ghost sprite, footprint cells, Scrap cost, sell refund, per-level `TrapLevelStats` (damage, cooldown, range, slow, duration, speed, tint, scale), `BlocksMovement` |
| Data | `TrapLoadout` | 6 trap slots (1..6), `ScrapRules`, ghost cursor sprite |
| Data | `ScrapRules` | starting scrap, upgrade curve, corridor kill bounty, supply drop price/contents/cooldown |
| Logic | `GridMath`, `ScrapMath`, `PlacementRules` (+ `BuildResult`), `LeadAim`, `TrapMotion` | pure, unit-tested math |
| Runtime | `Trap` (abstract `NetworkBehaviour`) | level `NetworkVariable`, `ServerUpgrade`, `ServerSell`, `TryHit` (enemy-only, per-target cooldown), level tint/scale + punch tween |
| Runtime | `ContactTrap : Trap` | trigger-collider occupancy (`OnTriggerEnter2D/Exit2D`, child hitboxes via `TrapTriggerRelay`), server `ServerTick` |
| Runtime | `SpikesTrap`, `BearTrap`, `BrambleTrap`, `SawBladeTrap`, `SpinningAxeTrap` | contact traps |
| Runtime | `CrossbowTowerTrap` + `CrossbowBolt` | Physics2D overlap + line-of-sight, lead aim, pooled bolts (server bolt deals damage, walls stop bolts), `NavMeshObstacle` carve |
| Runtime | `TrapRegistry` | cell → trap occupancy, filled on every machine from spawned traps |
| Placement | `TrapPlacer` | on the player: intent → ghost (owner) → server RPC validate/spawn/sell/upgrade, UI events |
| Placement | `PlacementGhost` | local place_cursor + faded trap sprite, green/red |
| Placement | `SupplySender` | T: Defender spends Scrap, Attacker gets gold; `SupplyDelivered` static event for energy |
| Placement | `ScrapRewards` | `ServerGrantToDefender(amount)` for whoever pays the scrap bounty |
| Placement | `IntentBinding` | follows the enabled `IPlayerIntent` on the player |

Animation (spike rhythm, saw position, axe angle) is evaluated from `NetworkManager.ServerTime`, so it
matches on every machine without NetworkTransforms. Bear trap / bramble state is a NetworkVariable; vine
wraps and bolts are local visuals driven by RPCs.

## Assets (`LastDescent/Build/Traps` → `TrapsBuilder.Build()`)

- `Assets/_Project/Data/Traps/`: `ScrapRules.asset`, `TrapLoadout.asset`, `Trap_Spikes/BearTrap/Bramble/SawBlade/SpinningAxe/CrossbowTower.asset`
- `Assets/_Project/Prefabs/Traps/`: `Trap_Spikes`, `Trap_BearTrap`, `Trap_Bramble`, `Trap_SawBlade`,
  `Trap_SpinningAxe`, `Trap_CrossbowTower` (**NetworkObject — register in the network prefab list**),
  `CrossbowBolt` (plain pooled prefab, no NetworkObject).

## Wiring (lead)

1. Player prefab: add `TrapPlacer` (`_loadout` = `TrapLoadout.asset`) and `SupplySender`
   (`_rules` = `ScrapRules.asset`, optional `_supplyPickupPrefab` = energy pickup). Needs `IPlayerAvatar`, `Wallet`
   and an `IPlayerIntent` on the same object.
2. Scene: one `BuildZone` (Core) per corridor, BoxCollider2D covering the walkable corridor floor, `corridorId`
   matching the doors. Flow calls `BuildZone.SetActive(true)` on every machine for the corridor being defended.
3. Scrap source: when an enemy dies in a corridor, the server calls
   `ScrapRewards.ServerGrantToDefender(rules.ScrapPerCorridorKill)` (Enemies or Flow).
4. Energy: listen to `SupplySender.SupplyDelivered(attacker, energy, gold)` (Combat), or wire a pickup prefab.
5. Enemies must have `Health` (Team.Enemy), a `Rigidbody2D` and a collider on layer Enemy (trap triggers are on
   layer Trap), and should honour `StatusEffects.SpeedMultiplier` (slow / root). NavMesh surface must rebuild
   carving (NavMeshObstacle carve on the tower).
6. UI: `TrapPlacer.SelectedSlotChanged`, `PlacementValidityChanged`, `NotEnoughScrap`, `ActionResult`;
   `Trap.AnySpawned/AnyDespawned`, `Trap.LevelChanged`; `Wallet.Changed` for scrap.

## Tunables (defaults)

| Trap | Cost | L1 → L3 | Notes |
|---|---|---|---|
| Spikes | 20 | 8 → 17 dmg, period 2.2 → 1.8 s | up 0.9 s, one hit per thrust |
| BearTrap | 15 | 25 → 60 dmg | single use, roots until the victim dies, then frees its cell |
| Bramble | 25 | 2 → 4.5 dmg/tick, slow 45% → 35% speed | tick 1 → 0.8 s, red Light2D eyes |
| SawBlade | 35 | 6 → 13 dmg, 2.4 → 3.2 cells/s | 3-cell footprint |
| SpinningAxe | 40 | 12 → 26 dmg, 220 → 300°/s | blades reach ~1.9 units |
| CrossbowTower | 50 | 10 → 22 dmg, 1.1 → 0.8 s, range 6 → 7.5 | blocks movement, carves navmesh |

ScrapRules: start 60, upgrade L→L+1 = cost × (0.75 + 0.25 × (L−1)), refund 50 % of invested,
supply drop 15 scrap → 5 gold + 25 energy, 8 s cooldown, corridor kill bounty 3.

## Known gaps

- E (Interact) always tries to upgrade the trap under the cursor; the Player feature's own interact also fires.
- No path check: the Defender could wall off a corridor with towers (corridors are wide enough in practice).
- Upgrading saw/axe speed makes the moving part jump to the new phase (clock-based motion).
- Starting scrap is granted on `GameEvents.RoleAssigned` (server) — Flow/Player must raise it on the server.
