# Presentation: camera, game feel FX, post-processing, audio hooks

Branch `feature/presentation`. Namespaces `LastDescent.CameraSystem`, `LastDescent.FX`, `LastDescent.Audio`.
Everything here is local presentation. It runs on every machine from Health client events and `GameEvents`, and it never changes gameplay state.

## Build

`LastDescent/Build/Presentation` or `-executeMethod LastDescent.EditorTools.PresentationBuilder.Build`. The build is idempotent and touches no scenes.
It keeps the clips already assigned to SoundCues and the MusicLibrary.

| Asset | Path |
|---|---|
| CameraRig prefab | `Assets/_Project/Prefabs/CameraSystem/CameraRig.prefab` |
| PresentationFX prefab | `Assets/_Project/Prefabs/FX/PresentationFX.prefab` |
| FX particle prefabs (8) | `Assets/_Project/Prefabs/FX/FX_<Type>.prefab` |
| DamageNumber prefab | `Assets/_Project/Prefabs/FX/DamageNumber.prefab` |
| FXCatalog, DamageNumberSettings, HitStopSettings | `Assets/_Project/Data/FX/` |
| Volume profiles | `Assets/_Project/Data/FX/PostFX_Global.asset`, `PostFX_LowHealth.asset` |
| Materials / shaders | `Assets/_Project/Data/FX/FX_*.mat`, `Data/FX/Shaders/` (`SpriteFlash`, `ParticleAdditive`) |
| AudioService prefab | `Assets/_Project/Prefabs/Audio/AudioService.prefab` |
| SoundCues (empty clips) | `Assets/_Project/Data/Audio/SFX_<Id>.asset` (Hit, Shoot, Explosion, TrapTrigger, ShardCollect, GateSlam, BossRoar, Footstep, Coin) |
| SoundLibrary, MusicLibrary | `Assets/_Project/Data/Audio/` |

None of these prefabs is networked, so none needs a NetworkObject.

## Camera (Cinemachine 3)

The CameraRig prefab contains:
- **Main Camera** with `Camera` (ortho), URP data (post-processing on), `PixelPerfectCamera` (32 PPU, 768x432, upscale RT, same as the map), `CinemachineBrain` and `AudioListener`.
- **CM Gameplay** (priority 10) with `CinemachinePositionComposer` (dead zone 0.12, damping 0.6), `CinemachineConfiner2D`, `CinemachineImpulseListener` and `CinemachinePixelPerfect`.
- **CM Focus** (priority -10) is the cutscene camera.
- **Target Group** and **Aim Lead**.
- On the root:
  - `CameraFollowTarget`: on `GameEvents.LocalPlayerSpawned` it tracks a target group made of the player (weight 1) and an aim-lead point (weight 0.3, 3 units ahead). The lead direction comes from `IPlayerIntent.Move`, then Rigidbody2D velocity, then zero.
  - `RoomConfiner`: swaps the Confiner2D shape to the `ConfinerZone` the local player is in. The most recently entered zone wins.
  - `CameraShaker`: turns `GameEvents.ShakeRequested` into a uniform impulse with quadratic distance falloff (`ShakeMath`, radius 16).
  - `CameraDirector`: plays cutscene shots.

**Confiner zones:** `LastDescent/Presentation/Wire Camera Confiners (open scene)` (`CameraSceneWiring.Wire()`) creates `CameraConfiners/Confiner_RoomN` from each `RoomController` BoxCollider2D. It creates `Confiner_CorridorN` from the two gates of each corridor, extended 2 units into the rooms and padded 1 unit vertically. The zones are trigger PolygonCollider2D shapes on layer RoomTrigger.
`CameraSceneWiring.BuildTestScene()` builds `Assets/_Project/Scenes/Presentation_Test.unity`, a copy of the map. That copy has the three prefabs, GameTime, the zones and a `LocalPlayerAnnouncer` test helper, and its old camera is removed.

**Static entry points (`CameraShots`):**
- `Focus(Transform, hold, blend)` and `FocusAt(Vector2, hold, blend)` start a shot. `Cancel()` stops it.
- Presets: `GateSlam(pos)` (look + shake 0.8), `BossIntro(boss)` and `SealAssembly(pos)`.
- Events `ShotStarted` and `ShotEnded`, and the property `IsPlaying`, let other features freeze input or open letterboxing.
- Times are real seconds.

## FX

`FXEvents` (static):
- `Spawn(FXType, pos, dir, scale)`. The types are HitSpark, EnemyDeathPuff, DodgeDust, GoldSparkle, ShardGlow, RuneGlyphs, DustFall and Explosion.
- `DamageNumber(pos, amount, kind)`.
- `Tremor(strength, seconds)`.

The PresentationFX prefab performs these requests through `FXSpawner` (pooled with `PoolRegistry`), `DamageNumberSpawner`, `HitStopDirector`, `DungeonTremor`, a global post Volume and a low-health Volume with `LowHealthVignette`.

- `HitFeedback`: add it to anything with a Core `Health`. It produces:
  - a white flash, made by swapping in the unlit `SpriteFlash` material for 0.08 s, so the Sprite-Lit material is restored afterwards (children named "Shadow" are skipped)
  - a PrimeTween punch-scale squash
  - hit sparks along the hit direction
  - a damage or heal number (crits are 1.5x with a "!")
  - `SoundId.Hit`
  - on death, a puff and a 0.3 shake
  - hit-stop on big hits and kills.
- **Hit-stop** uses `GameTime.HitStop`. It changes only this machine's `Time.timeScale`, and NGO ticks on real time, so the server is unaffected. By default only hits the local player dealt or took trigger it. The defaults are 25% of max HP or a crit → 0.05 s, kill → 0.08 s (`HitStopSettings`). It briefly slows the local owner-authoritative movement too. That is intended feel, not a desync.
- **Post-processing** (`PostFX_Global`): Bloom (threshold 0.85, intensity 0.9), purple-black Vignette 0.35, Film Grain Thin1 0.15, and Color Adjustments (contrast +12, saturation -12).
- **Low health:** below 30% HP (with 3% hysteresis), a red vignette pulses. It gets stronger and faster as HP drops.
- **Tremor:** decaying shakes every 0.25 s, dust bursts above the camera, and a flicker on every Light2D (`FlickerLight2D.boost` when a light has one).

## Audio (hooks only)

- `SoundCue` asset: clips[], volume and pitch ranges, spatial on/off, min/max distance, cooldown, mixer group.
- `SoundEvents.Play(SoundId, pos)` and `SoundEvents.Play(SoundCue, pos)`. The `AudioService` scene singleton plays them from pooled AudioSources (12 to 32, stealing the oldest when full).
- `MusicDirector` crossfades on `GameEvents.PhaseChanged` using `MusicPhaseMap`: Lobby, Combat (rounds 1–3), Tension (role split, vestibule), Calm (reunion, trader), Boss, Victory, Defeat.
- To add sound, drop clips into the `SFX_*` and `MusicLibrary` assets. No code changes are needed.

## Scene integration (lead)

1. Put the `CameraRig`, `PresentationFX` and `AudioService` prefabs in the game scene. Delete the map's old `Main Camera` (it has `CameraFollow2D` and its own PixelPerfectCamera) or disable it.
2. Make sure one `LastDescent.Core.GameTime` exists in the scene, which hit-stop needs. Do not put it inside these prefabs: a duplicate SceneSingleton destroys its whole GameObject.
3. Run `CameraSceneWiring.Wire()` on the game scene (after any room/door changes).
4. Add `HitFeedback` to the player, enemy, boss, pylon and seal-core prefabs (next to `Health`).
5. The Player feature must raise `GameEvents.LocalPlayerSpawned` for the local avatar, and the avatar must have a Rigidbody2D (needed for the confiner triggers). Implementing `IPlayerIntent` on the avatar or a child improves the aim lead.
6. Optional calls from other features:
   - Flow: `CameraShots.GateSlam`, `CameraShots.SealAssembly`, `FXEvents.Tremor`
   - Boss: `CameraShots.BossIntro`, `SoundEvents.Play(SoundId.BossRoar, …)`
   - Player: `FXEvents.Spawn(FXType.DodgeDust, …)`
   - Wallet/pickups: `FXEvents.Spawn(FXType.GoldSparkle, …)` and `SoundId.Coin`
   - Shards: `FXType.ShardGlow` and `FXType.RuneGlyphs`.

## Verification

- Compiles with 0 `error CS`. `PresentationBuilder.Build` and `CameraSceneWiring.BuildTestScene` both run.
- The test scene got 6 room zones and 5 corridor zones. For example, Corridor1 spans x 31–47 and y 28–39.
- 36/36 EditMode tests pass: 30 Presentation tests and 6 existing Core tests.

## Known gaps

- If the Library was copied from another checkout, its cache can be stale: the art-pack MonoScripts no longer map to their classes, and `RoomController`/`DoorController` load as null components. `CameraSceneWiring.EnsureArtScriptsResolved()` force-reimports `Assets/Scripts` to fix this, and `BuildTestScene` calls it.

- Damage numbers use the legacy `TextMesh` with the built-in font, because the Runtime asmdef does not reference TextMeshPro. They work but are not pixel-crisp; a pixel font or TMP can replace it later.
- Particles are square pixels (no texture). Swap the texture on `FX_Additive.mat` / `FX_Alpha.mat` for sprite particles.
- Nothing here has been checked on screen: the batch runs prove only that the code compiles, the builder runs and the tests pass. Colors, sizes and timings need a play-mode pass.
