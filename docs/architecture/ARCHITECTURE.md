# Last Descent — Kiến trúc kỹ thuật (Unity 6.6)

Tài liệu này là "hợp đồng" chung cho mọi người (và mọi agent) viết code. Thiết kế gameplay gốc: `design/gdd/gameplay-source.md`. Quyết định thiết kế đã chốt: `design/gdd/decisions.md`.

## 1. Nguyên tắc

- **OOP rõ ràng, ngắn gọn.** Một class = một trách nhiệm. Kế thừa khi có quan hệ "là một" (Weapon → GunWeapon), còn lại dùng composition (component).
- **Không thư viện DI.** Nối bằng `[SerializeField]` kéo thả trong Inspector. Manager trong scene dùng `SceneSingleton<T>` (chỉ cho vài manager toàn cục). Giữa các hệ thống thì dùng C# `event` / `Action` và ScriptableObject.
- **Dùng tính năng có sẵn của Unity:** `Rigidbody2D`, `Collider2D`, `OnCollisionEnter2D`, `OnTriggerEnter2D/Stay2D/Exit2D`, `Animator`, `UnityEngine.Pool.ObjectPool`, Input System, Cinemachine 3, URP 2D `Light2D` + `Volume`, NavMeshPlus, Netcode for GameObjects (NGO).
- **Dữ liệu = ScriptableObject.** Không hardcode chỉ số gameplay; mọi con số chỉnh được trong Inspector.
- **Không có UI thật.** Logic phát event qua `GameEvents`, teammate gắn UI vào. Chỉ có `DebugOverlay` (IMGUI) để test.
- **Comment XML (`/// <summary>`)** trên mọi public API, viết tiếng Anh ngắn gọn.

## 2. Thư mục

```
Assets/
  _Project/
    Scripts/
      Runtime/                 LastDescent.Runtime.asmdef
        Core/                  (namespace LastDescent.Core)      — hợp đồng chung, KHÔNG agent nào khác sửa
        Player/                (LastDescent.Player)              — di chuyển, input, role, potion, interact
        Combat/                (LastDescent.Combat)              — vũ khí, đạn, auto-aim, lựu đạn
        Traps/                 (LastDescent.Traps)               — đặt bẫy theo lưới, 6 bẫy, Scrap
        Enemies/               (LastDescent.Enemies)             — quái, FSM, NavMesh, trụ spawn, đợt quái
        Flow/                  (LastDescent.Flow)                — round, phòng, cửa, chia vai, lõi phong ấn, ấn thạch, trader, thắng/thua, hồi sinh
        Boss/                  (LastDescent.Boss)                — Guardian, 4 trụ giáp
        CameraSystem/          (LastDescent.CameraSystem)        — Cinemachine
        FX/                    (LastDescent.FX)                  — hit-stop, flash, số sát thương, particle, post-process
        Audio/                 (LastDescent.Audio)               — AudioService + SoundCue (chưa có clip)
        Net/                   (LastDescent.Net)                 — Relay/Sessions, host offline, spawn người chơi
        Bot/                   (LastDescent.Bot)                 — bot đồng đội
        DebugTools/            (LastDescent.DebugTools)          — DebugOverlay (IMGUI), cheat
      Editor/                  LastDescent.Editor.asmdef — builder tạo prefab/asset/scene bằng code
    Data/                      ScriptableObject assets (.asset) theo hệ thống
    Prefabs/                   prefab theo hệ thống
    Input/                     LastDescent.inputactions
    Settings/                  URP asset, 2D renderer, Volume profile
    Scenes/                    Game.unity (dựng từ Assets/Scenes/AncientDungeon.unity)
    Tests/EditMode/            LastDescent.Tests.EditMode.asmdef
```

Code art pack giữ nguyên ở `Assets/Scripts/**` (namespace `AncientDungeon`, `AncientDungeon.Traps`), đóng gói bằng `AncientDungeon.Art.asmdef` để code của mình tham chiếu được (`DoorController`, `RoomController`, `MapLayers`, `FlickerLight2D`, `YSortOrder`…). **Không sửa** file trong `Assets/Scripts/**`; cần hành vi khác thì bọc lại (wrapper) trong `_Project`.

## 3. Mạng (NGO) — luật chung

- **Luôn chạy qua NGO, kể cả chơi với bot:** chơi với bot = `NetworkManager.StartHost()` trên transport local, bot là một player object do server sở hữu. Như vậy chỉ có một đường code.
- **Server-authoritative:** máu, sát thương, quái, bẫy, ví tiền, round/flow, boss, ấn thạch.
- **Owner-authoritative:** vị trí người chơi (`NetworkTransform` với `AuthorityMode = Owner`), `NetworkAnimator` owner.
- **Hành động của người chơi** gửi bằng `[Rpc(SendTo.Server)]`, server kiểm tra rồi thực hiện.
- **Hiệu ứng thuần hình ảnh** (particle, số sát thương, đạn bay) chạy local trên mọi máy: server gửi `[Rpc(SendTo.ClientsAndHost)]` hoặc client tự phản ứng theo `NetworkVariable.OnValueChanged`. Đạn: server giữ bản "thật" tính va chạm, client spawn bản trang trí từ pool.
- Code chỉ chạy logic khi `IsServer` (hoặc `IsOwner` cho input). Kiểm tra `IsSpawned` trước khi dùng `NetworkVariable`.

## 4. Hợp đồng trong `Core` (đã viết sẵn, các nhóm khác chỉ dùng)

| Kiểu | Vai trò |
|---|---|
| `Team`, `PlayerRole`, `RoundPhase` | enum dùng chung |
| `DamageInfo` (struct, `INetworkSerializable`) | lượng sát thương, hướng, knockback, phe, người gây |
| `IDamageable` | ai nhận được sát thương: `Team`, `IsAlive`, `ApplyDamage(in DamageInfo)` |
| `Health : NetworkBehaviour, IDamageable` | máu đồng bộ mạng, event `Damaged`, `Healed`, `Died`; server-only `ApplyDamage/Heal/Revive` |
| `StatusEffects : MonoBehaviour` | làm chậm / trói chân → `SpeedMultiplier` (bẫy, boss dùng) |
| `Wallet : NetworkBehaviour` | `Gold`, `Scrap` (NetworkVariable), `TrySpend`, `Add` (server) |
| `ItemDefinition : ScriptableObject` | lớp cha cho mọi thứ mua/nhặt được (vũ khí, bẫy, bình máu): id, tên, icon, giá |
| `IItemReceiver` | ai nhận item (player) — Trader và rương gọi vào |
| `IInteractable` | thứ bấm E được (rương, Trader, trạm nghỉ) |
| `GameEvents` (static) | event toàn cục cho UI/FX: role, round, ấn thạch, lõi phong ấn, thắng/thua, thông báo |
| `SceneSingleton<T>` | singleton cho manager trong scene |
| `Layers` | tên physics/sorting layer (trùng `MapLayers` của art pack) + mask tiện dùng |
| `PoolRegistry` | `ObjectPool<GameObject>` theo prefab cho object **không** network (FX, đạn trang trí) — `Get(prefab, pos, rot)`, `Release(go)` |
| `IPooled` | object pool tự reset khi lấy ra (`OnTakenFromPool`) |
| `GameTime` | hit-stop an toàn (scale thời gian toàn cục) |

## 5. Vật lý & layer

- Rigidbody2D **Dynamic**, `gravityScale = 0`, `freezeRotation = true`, `interpolation = Interpolate`, `collisionDetectionMode = Continuous` cho đạn nhanh. Di chuyển bằng `linearVelocity`, knockback bằng `AddForce(..., ForceMode2D.Impulse)`.
- Thân người/quái: collider thường (`OnCollisionEnter2D` khi cần). Đạn, vùng chém, bẫy, đồ nhặt, cửa, vùng phòng: **trigger** (`OnTriggerEnter2D/Stay2D/Exit2D`).
- Layer: `Wall, Cover, Obstacle, Hazard, Door, Walkable, Player, Enemy, Projectile` (+ `PlayerProjectile`, `EnemyProjectile`, `Trap`, `Pickup`, `RoomTrigger`). Ma trận va chạm do `ProjectSetup` đặt.
- Sorting layer: `Floor` < `Objects` (+ `FX`, `Overhead`). Nhân vật dùng `YSortOrder`/`SortingGroup` theo Y.

## 6. Quy ước code

- `PascalCase` cho type/method/property, `_camelCase` cho field private, `[SerializeField] private` thay cho field public.
- Không `GameObject.Find` theo tên. Tìm manager bằng `SceneSingleton<T>.Instance`, còn lại kéo thả.
- Không `Update()` rỗng. Logic vật lý trong `FixedUpdate`.
- Mỗi hệ thống có **builder trong Editor** (`[MenuItem("LastDescent/Build/...")]` + static method gọi được bằng `-executeMethod`) để tạo prefab/ScriptableObject bằng code. Nhờ vậy dựng lại được từ đầu và không ai phải kéo thả tay.
- Test EditMode cho logic thuần (công thức sát thương, ví tiền, FSM, điều kiện thắng/thua) trong `Assets/_Project/Tests/EditMode/<System>/`.
- Commit theo Conventional Commits (`feat:`, `fix:`, `chore:`…), mỗi hệ thống một branch `feature/<system>`, merge vào `develop` qua Pull Request.
