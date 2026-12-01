# Last Descent — Tổng hợp kỹ thuật (Unity 6.6)

Tài liệu này liệt kê **những gì đã dùng** trong project và **dùng ở đâu**, để cả team nắm nhanh.
Thiết kế gameplay: `design/gdd/gameplay-source.md` + `design/gdd/decisions.md`. Kiến trúc chi tiết: `docs/architecture/ARCHITECTURE.md`.
Ghi chú từng hệ thống: `docs/features/*.md`.

## 1. Phiên bản và package

| Thứ | Phiên bản | Dùng cho |
|---|---|---|
| Unity Editor | 6000.6.11f1 (Unity 6.6) | |
| Universal RP (URP) + 2D Renderer | 17.6.0 | Đồ họa 2D, `Light2D`, post-process `Volume` |
| 2D Sprite / Tilemap / Tilemap Extras / Animation / Pixel Perfect | 1.0 / 1.0 / 9.0.1 / 16.0.1 / 6.0.0 | Map tilemap, sprite nhân vật, camera pixel-perfect |
| Input System | 1.20.1 | Toàn bộ input (file `Assets/_Project/Input/LastDescent.inputactions`) |
| Cinemachine | 3.1.8 | Camera bám nhân vật, giới hạn theo phòng, rung, cutscene |
| Netcode for GameObjects (NGO) | 2.14.0 | Chơi online 2 người, server-authoritative |
| Multiplayer Services (Sessions + Relay + Lobby) | 2.5.0 | Tạo/vào phòng bằng mã |
| AI Navigation + **NavMeshPlus** (git) | 2.0.16 / commit d615919 | NavMesh 2D cho quái, bot |
| **PrimeTween** (OpenUPM) | 1.3.3 | Tween (thay DOTween vì DOTween chỉ có trên Asset Store) |
| Test Framework | 1.8.0 | 198 test EditMode + 2 test PlayMode |
| Claude Code Game Studios | template 1.3.0 | 49 agent + ~78 skill trong `.claude/` |

## 2. Tính năng Unity đã dùng — ở đâu

**Vật lý 2D**
- `Rigidbody2D` Dynamic (gravity 0, freeze rotation): người chơi (`Player/Avatar/PlayerMotor`), quái (`Enemies/EnemyMotor`), boss (`Boss/Guardian`), đạn (`Player/Combat/Projectile`, `Enemies/EnemyProjectile`, `Boss/BossProjectile`).
  Di chuyển bằng `linearVelocity`; đẩy lùi bằng `AddForce(..., ForceMode2D.Impulse)` (`Core/Health`).
- `OnCollisionEnter2D/Stay2D`: va chạm thân (boss gây sát thương khi chạm — `Guardian`, slime — `Enemy`).
- `OnTriggerEnter2D/Stay2D/Exit2D`: đạn trúng, vùng chém, bẫy (`Traps/ContactTrap` + `TrapTriggerRelay`), đồ nhặt (`Player/Pickups/Pickup`), vùng camera (`CameraSystem/ConfinerZone`), vùng đặt bẫy (`Core/BuildZone`).
- `Physics2D.OverlapCircle/OverlapBox/Raycast`: tự ngắm + tầm nhìn (`Player/Combat/AutoAim`), tháp nỏ (`Traps/CrossbowTowerTrap`), kiểm tra ô đặt bẫy (`Traps/TrapPlacer`), bot (`Bot/BotSenses`).
- Layer Collision Matrix đặt bằng code: `Editor/ProjectSetup` (layer Player, Enemy, PlayerProjectile, EnemyProjectile, Trap, Pickup, RoomTrigger…).

**Camera — Cinemachine 3** (`Runtime/CameraSystem`, prefab `Prefabs/CameraSystem/CameraRig`)
- `CinemachineBrain` + `PixelPerfectCamera` (32 PPU).
- `CinemachineCamera` + `CinemachinePositionComposer` (dead zone, damping) bám **nhân vật của máy mình** (`CameraFollowTarget`, nghe `GameEvents.LocalPlayerSpawned`).
- `CinemachineTargetGroup`: nhân vật (weight 1) + điểm "nhìn trước" theo hướng ngắm/di chuyển (weight 0.3).
- `CinemachineConfiner2D`: đổi vùng giới hạn khi sang phòng/hành lang (`RoomConfiner`, zone tạo bằng `CameraSceneWiring`).
- `CinemachineImpulseSource/Listener`: rung màn hình khi bắn, nổ, cửa sập, hầm rung chuyển (`CameraShaker`).
- Camera cutscene ưu tiên cao + blend: `CameraDirector` / `CameraShots` (boss xuất hiện, cửa sập, ghép Cổ Ấn).

**Input System** — `Core/PlayerInputReader` đọc action map "Player" và phát qua interface `IPlayerIntent`.
Bot cũng implement `IPlayerIntent` (`Bot/BotIntent`), nên người và bot chạy **cùng một code** nhân vật.

**Animation** — `Animator` + controller có sẵn trong gói asset (Idle/Move/Attack/Hit/Death × 4 hướng).
`Player/Visuals/PlayerAnimator`, `Enemies/EnemyAnimationDriver`, `Boss/Visuals/GuardianVisual`.

**AI** — NavMeshPlus `NavMeshSurface` (bake bằng `Editor/Enemies/EnemiesNavMeshTool`) + `NavMeshAgent` (lập đường) + Rigidbody2D (di chuyển).
Quái dùng **State Machine** OOP: `EnemyState` → `IdleState`, `ChaseState`, `AttackState`, `StunnedState`, `DeadState`.
Tháp nỏ dùng `NavMeshObstacle` (carve) để quái phải đi vòng. Bot: `Bot/BotStateMachine` + `BotNavigator` (`NavMesh.CalculatePath`).

**Mạng — NGO** (`Runtime/Net`, prefab `Prefabs/Net/NetworkBootstrap`)
- `NetworkManager` + `UnityTransport`, connection approval (tối đa 2), scene management.
- `NetworkObject`, `NetworkBehaviour`, `NetworkVariable` (máu, ví tiền, vai, phase, mảnh ấn…), `[Rpc(SendTo.Server)]` / `[Rpc(SendTo.ClientsAndHost)]`.
- `NetworkTransform` (người chơi: owner-authoritative; quái/boss: server), `NetworkRigidbody2D`, `NetworkAnimator`.
- Sessions + Relay: `SessionService` (Host Online → mã phòng, Join bằng mã). **Solo + bot** chạy host local, không cần dịch vụ.

**Đồ họa URP 2D**
- `Light2D`: đuốc, mắt bụi gai, trụ spawn lóe sáng, boss phát sáng, tia cộng hưởng.
- `Volume` + profile (`Data/FX/PostFX_Global`): Bloom, Vignette, Film Grain, Color Adjustments; vignette đỏ khi máu thấp (`FX/LowHealthVignette`).
- Shader tự viết: `SpriteFlash` (nháy trắng khi trúng đòn), `ParticleAdditive`.
- `ParticleSystem` tạo bằng code (`PresentationBuilder`): tia lửa, khói chết, bụi lăn né, lấp lánh vàng, ký tự cổ ngữ, bụi rơi, nổ.

**Khác**
- `ScriptableObject` cho **mọi số liệu**: vũ khí, bẫy, quái, đợt quái, boss, đòn đánh, mảnh ấn, pool rương/shop, tuning, âm thanh.
- `UnityEngine.Pool.ObjectPool` qua `Core/PoolRegistry`: đạn trang trí, hiệu ứng, số sát thương.
- `SortingGroup` + sắp lớp theo trục Y (`YSortOrder`) cho nhân vật/quái/bẫy.
- PrimeTween: nháy/squash khi trúng đòn, cửa, mảnh ấn bay, nâng cấp bẫy.
- `AudioSource` pooled (`Audio/AudioService`), `SoundCue` SO, nhạc đổi theo phase (`Audio/MusicDirector`) — **chưa có file âm thanh**, sẽ lấy từ Epidemic Sound sau.

## 3. Kiến trúc OOP (ngắn)

- Mỗi hệ thống một thư mục + namespace: `Core, Player, Traps, Enemies, Flow, Boss, CameraSystem, FX, Audio, Net, Bot, DebugTools, Integration`.
- **Không dùng thư viện DI**: nối bằng `[SerializeField]`, C# event, ScriptableObject; `SceneSingleton<T>` cho vài manager (RunDirector, SessionService, AudioService, GameTime).
- Các hệ thống chỉ nói chuyện qua **hợp đồng trong Core**: `IDamageable`/`Health`, `Wallet`, `IPlayerAvatar` + `PlayerRegistry`,
  `IEnemySpawner` + `SpawnerRegistry`, `BuildZone`, `IInteractable`, `IItemReceiver`, `ItemDefinition`, `GameEvents`.
- Kế thừa khi thật sự "là một": `Weapon → MeleeWeapon/GunWeapon`, `Trap → SpikesTrap/BearTrap/...`, `EnemyState → ...`,
  `BossAttack → SlamAttack/ProjectileRing/ChargeAttack/SummonPulse`, `Pickup → CurrencyPickup/EnergyPickup/...`.
- Logic thuần (công thức, state machine, luật chơi) tách ra class C# thường để test được.
- **UI**: chưa làm (teammate). Mọi trạng thái phát qua `GameEvents` + event của component (`Health.Changed`, `Wallet.Changed`,
  `WeaponHolder.WeaponsChanged`, `TrapPlacer.SelectedSlotChanged`, `Interactor.PromptChanged`…). Tạm có overlay debug **F1**.

## 4. Làm mọi thứ bằng code (Unity CLI / batchmode)

Không cần kéo thả: mỗi hệ thống có builder Editor, chạy được bằng dòng lệnh.

```bash
# Dựng lại toàn bộ asset, prefab, danh sách prefab mạng và scene Game.unity
Unity -batchmode -nographics -projectPath . -executeMethod LastDescent.EditorTools.GameIntegration.BuildAll -quit
# Test
Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults Logs/tests.xml
Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml
```
Menu trong Editor: **LastDescent → Build → ALL (integration)**.

## 5. Kiểm thử đã chạy

- EditMode: **198/198 pass** (công thức sát thương, năng lượng, tự ngắm, lưới bẫy, giá nâng cấp, đợt quái, state machine, giáp boss, timeline 10s/30s, luật hồi sinh, mảnh ấn, shop, mã phòng, bot…).
- PlayMode (`Tests/PlayMode/GameSmokeTests`): **2/2 pass** — chạy scene thật, solo + bot, đi hết một lượt chơi tới **Victory** (dùng cheat giết quái) không có lỗi/exception.
- **Chưa kiểm tra bằng mắt**: màu sắc, kích thước, cảm giác điều khiển, online 2 máy thật.

## 6. Còn thiếu / cần làm tiếp

- UI thật (teammate). Âm thanh (Epidemic Sound). Art boss thật (thay `Guardian/Visual`).
- Món "giáp" ở kệ lobby chưa có item (pool giáp đang rỗng).
- Phím E vừa tương tác vừa nâng cấp bẫy dưới con trỏ (cần tách).
- Khi chơi lại, chưa reset trang bị và máu tối đa đã mất do hồi sinh.
- Boss di chuyển thẳng, không dùng NavMesh (có thể kẹt vật cản).
- Bảo vệ nhánh `main` cần GitHub Pro (repo private miễn phí không hỗ trợ).
- Online cần: liên kết project với Unity Cloud + bật Relay và Lobby (xem `docs/features/net-bot.md`).
