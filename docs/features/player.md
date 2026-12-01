# Player feature (`LastDescent.Player`, branch `feature/player`)

The player character (human and bot), all Attacker combat, and player pickups.
Code lives in `Assets/_Project/Scripts/Runtime/Player/`, the builder in `Assets/_Project/Scripts/Editor/Player/`,
tests in `Assets/_Project/Tests/EditMode/Player/`.

## Classes
| Folder | Class | Role |
|---|---|---|
| Avatar | `PlayerAvatar` | `IPlayerAvatar`. Registers in `PlayerRegistry`; synced role / control / bot flag / lobby skin; `ServerAssignRole`, `ServerTeleport` (RPC to the owner, NetworkTransform.Teleport), `ServerSetControlEnabled`, `MarkAsBot()`, `SetIntent(IPlayerIntent)`. Raises `GameEvents.RoleAssigned` / `LocalPlayerSpawned`. |
| Avatar | `PlayerAbility` | Base class for components that subscribe to the driver's `IPlayerIntent`. Rebinds when the intent changes. |
| Avatar | `PlayerMotor`, `PlayerMovementSettings` | Rigidbody2D `linearVelocity` + acceleration on the driver. Shift dodge roll with i-frames (owner-written synced flag, checked in `Health.CanBeDamaged` on the server) and a cooldown. Server mirrors `StatusEffects.SpeedMultiplier` to the owner. The owner applies knockback for client-owned players. |
| Combat | `WeaponDefinition` → `MeleeWeaponDefinition`, `GunWeaponDefinition` | Weapon data (ScriptableObjects). |
| Combat | `Weapon` → `MeleeWeapon`, `GunWeapon` | Runtime weapons (plain C#). Fire rate (`FireCooldown`), energy check, `ServerAttack`, `PlayFeedback`. |
| Combat | `WeaponHolder` | 2 slots (F swaps), synced by item id through an `ItemDatabase`. Energy `NetworkVariable`s (`Energy`/`MaxEnergy`). A new weapon fills an empty slot; when both are full it replaces the active one and drops the old one as a `WeaponPickup`. The Defender gets `_defenderLoadout` (dagger) when the role is assigned. |
| Combat | `AutoAim` | Driver only. Nearest living `Team.Enemy` `IDamageable` in range with line of sight (raycast vs `Layers.ProjectileBlockers`). If there is none, aims along the movement / facing direction. |
| Combat | `AttackController` | While Fire is held: owner → `FireRpc` → the server validates rate and energy → `ServerAttack` → `AttackFeedbackRpc` to every machine. |
| Combat | `Projectile` | Pooled, non-networked. See the network model below. |
| Combat | `GrenadeDefinition`, `GrenadeThrower`, `Grenade` | R throws a grenade: limited count, PrimeTween flight, area damage on the server, `GameEvents.RaiseShake`. The Attacker gets +3 when the role is assigned. |
| Combat | `CombatMath.cs` | Pure logic: `DamageCalculator`, `FireCooldown`, `EnergyRules`, `ShotPattern`, `AutoAimSelector`, `MeleeArc`. |
| Items | `PotionDefinition`, `PotionSlot`, `PotionRules` | Exactly 1 potion. Q drinks it and heals X% of max HP. A second potion is refused. |
| Items | `PlayerItemReceiver` | The player's `IItemReceiver`. Routes weapons, potions and grenades. Other item types go to the other `IItemReceiver` components on the player (for example the Traps inventory). |
| Items | `Interactor` | E uses the nearest `IInteractable` (OverlapCircle). `PromptChanged` event for the HUD. The server searches again around its own copy of the player, so interactables don't need a NetworkObject. |
| Items | `GoldGifter` | G gives 20 gold to the teammate via `Wallet.TransferGold`. Static `Gifted` event. |
| Pickups | `Pickup` → `CurrencyPickup`, `EnergyPickup`, `HealPickup`, `WeaponPickup` | Networked (server NetworkTransform). Trigger on layer Pickup. The server pulls them toward the nearest eligible player (magnet). `ServerSetRecipient(IPlayerAvatar)` / `ServerSetRecipientClient(ulong)` make gold go to the killer. A `WeaponPickup` is taken by walking over it if a slot is empty; otherwise press E to swap. |
| Visuals | `PlayerAnimator`, `PlayerVisuals`, `HunterSkinSheet`, `CharacterAnim`, `PooledFx` | See below. |

## Network model
- Position: `NetworkTransform` with `AuthorityMode = Owner`, plus `NetworkRigidbody2D` (the body is kinematic on non-owners).
- Actions: owner → `[Rpc(SendTo.Server, InvokePermission = Owner)]` → server validates.
- **Projectiles:** the server spawns the real (authoritative) projectile from `PoolRegistry`. It is a Dynamic Rigidbody2D with a trigger on layer PlayerProjectile; `OnTriggerEnter2D` applies `DamageInfo` (it skips its own team and stops on walls). Every other machine receives `(origin, dir, seed)` and spawns a cosmetic twin, which follows the same deterministic spread (`ShotPattern`). On the host, the server copy is also what you see.
- Animation: no `NetworkAnimator`. The pack controllers have no parameters or transitions, so `PlayerAnimator` plays states by name (`Move_Left`, …) on every machine. It works from synced data: position, attack RPC, Health events.
- Looks: before the split, the Hunter_A skin goes to the first registered player and Hunter_B to the second (frames are cut at runtime). Attacker uses `Attacker.controller`, or `Attacker_Blaster.controller` while holding a gun. Defender uses `Defender.controller`.
- Death: `CanAct` is false while dead, so control stops and the death animation plays. On revive, control returns and status effects are cleared. Flow decides the rules; this feature does not raise `GameEvents.PlayerDowned`.

## Builder
`LastDescent/Build/Player` or `-executeMethod LastDescent.EditorTools.PlayerBuilder.Build -quit`. It is idempotent. It creates:
- `Assets/_Project/Data/Player/`: `Weapons/Melee_Sword|Melee_Dagger|Gun_Pistol|Gun_Shotgun|Gun_Rifle|Gun_Bow|Gun_Cannon.asset`, `Grenade_Bomb.asset`, `Potion_Health.asset`, `PlayerMovement.asset`, `PlayerItemDatabase.asset`, and `Sprites/*.png` (placeholders and icons cropped from the pack).
- `Assets/_Project/Prefabs/Player/`: `Player.prefab`, `Pickups/{Weapon,Gold,Scrap,Energy,Heal}Pickup.prefab` (networked), `Projectiles/{Bullet,Pellet,Arrow,Cannonball,Grenade}.prefab`, `FX/{Slash,Impact,Explosion}Fx.prefab` (pooled, not networked).

## Scene integration
1. Register these in the NetworkManager prefab list: `Player.prefab` and the 5 pickup prefabs (`PlayerBuilder.NetworkPrefabPaths`).
2. Net: spawn `Player.prefab` for each client. For the bot, call `avatar.MarkAsBot()` **before** `Spawn()`, add the bot's `IPlayerIntent` component (or call `SetIntent`), and give the server ownership.
3. Flow: call `ServerAssignRole`, `ServerTeleport` and `ServerSetControlEnabled`. React to `Health.Died` and call `Health.Revive`.
4. Enemies: spawn pickup prefabs on death, then call `pickup.ServerSetRecipientClient(info.SourceClientId)` and optionally `ServerToss(...)`. A Core interface is needed for this (see the report).
5. Chests / Trader: call `GetComponent<IItemReceiver>().TryReceive(item)` on the player.
6. If a global `ItemDatabase` is created, register the Player items in it and point `WeaponHolder._itemDatabase`, `PotionSlot._itemDatabase` and `WeaponPickup._itemDatabase` at it.

## Tunables
Weapon, grenade and potion assets; `PlayerMovement.asset`; `Health` on the prefab (100 HP, 0.5 s i-frames); `WeaponHolder` (energy 200/200, starting sword, Defender dagger); `GrenadeThrower` (starts with 0, Attacker +3, max 5); `Interactor` radius; `GoldGifter` amount; pickup magnet radius and speed.

## Known gaps
- `DamageInfo.SourceClientId` cannot tell the host apart from the bot (both are client 0). Kill credit prefers the human.
- The grenade type is not synced if a chest gives a different `GrenadeDefinition`. Clients draw the default grenade.
- Item icons for the guns are tinted copies of `Blaster_Pickup.png`. Projectile and FX sprites are procedural placeholders.
- Not tested in play mode or over the network. Only compile, builder and EditMode tests were run.
