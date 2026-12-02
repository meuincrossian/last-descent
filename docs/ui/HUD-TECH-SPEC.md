# Last Descent — Spec kỹ thuật HUD (cho người code UI)

> **Nguồn:** bản thiết kế `HUD.zip` (Spec.pdf + asset) của designer và code gameplay hiện có trên nhánh `develop`.
> Spec này chỉ ra: **vẽ cái gì, đặt ở đâu, lấy số liệu từ đâu trong code, khi nào cập nhật**.
> **Đã chốt:** gameplay được sửa **theo đúng thiết kế HUD** (phím, skill Shift, 3 ô vũ khí, bẫy trả vàng có hồi chiêu…), và lượt chơi **bắt đầu ngay ở hành lang 2**, bỏ lobby và phòng Easy như prototype. Tóm tắt thay đổi ở **mục 7**. Cột "Trạng thái" ở mục 1 cho biết API nào đã có trên `develop` và API nào đang làm.

---

## 0. Quy ước chung

| Mục | Quy định |
|---|---|
| Unity | 6000.6.11f1, URP 2D. Mở project, scene `Assets/_Project/Scenes/Game.unity`, bấm Play (tự vào Solo with Bot). |
| Nhánh | Tạo `feature/ui` từ `develop`. Xong thì mở PR vào `develop`. Không push thẳng vào `main`. |
| Thư mục | `Assets/_Project/UI/` gồm `Art/`, `Fonts/`, `Prefabs/`, `Scripts/`. |
| Assembly | Tạo `Assets/_Project/UI/Scripts/LastDescent.UI.asmdef`, tham chiếu `LastDescent.Runtime`, `Unity.TextMeshPro`, `Unity.InputSystem`, `PrimeTween.Runtime`, `Unity.Netcode.Runtime`. Namespace `LastDescent.UI`. |
| Nguyên tắc | UI **chỉ đọc và nghe event**, không bao giờ sửa trạng thái gameplay. Cần số liệu mà code chưa có thì ghi vào **mục 8** và nhờ phía gameplay thêm API, **không tự sửa** code trong `Scripts/Runtime`. |
| Công nghệ | **uGUI + TextMeshPro** (khớp với mockup pixel, dễ 9-slice). Không dùng UI Toolkit. |
| Tween | **PrimeTween** (đã có trong project). Không thêm DOTween. |
| Mạng | Mỗi máy chỉ vẽ HUD cho **nhân vật của máy mình**. Mọi số liệu (máu, ví, năng lượng, vai, phase) là `NetworkVariable` nên event cũng bắn trên máy client. |
| Debug tạm | `DebugOverlay` (F1) và `ControlsHint` (góc trái dưới, F3 ẩn/hiện) là UI tạm. Khi HUD thật xong thì tắt `ControlsHint` (xóa dòng `AddComponent<ControlsHint>` trong `DebugBoot.cs`; việc này nhờ phía gameplay). |

### Phím (đã chốt theo thiết kế)

| Phím | Attacker | Defender |
|---|---|---|
| WASD | di chuyển | di chuyển |
| Chuột trái / Space / J (giữ) | đánh/bắn, tự ngắm | đánh bằng vũ khí (ô 1). Khi đang chọn bẫy thì chuột trái **đặt bẫy** |
| 1 / 2 / 3 | chọn ô vũ khí 1/2/3 | 1 = vũ khí |
| 2 / 3 / 4 | — | chọn bẫy ô 2/3/4 |
| Chuột phải | — | hủy đặt bẫy (cầm lại vũ khí) |
| R | đổi sang vũ khí kế tiếp | — |
| E | nhặt / mở / tương tác | nhặt / mở / tương tác |
| Shift | skill **Lướt** (hồi 4 s) | skill **Giáp ảo** 5 s (hồi 6 s) |
| H | uống bình máu | uống bình máu |
| F | ném lựu đạn (phụ, không có trong HUD) | — |
| G | tặng 20 vàng cho đồng đội | như Attacker |
| T | — | gửi tiếp tế cho Attacker |
| ESC | tạm dừng | tạm dừng |

UI **không ghi cứng** chữ phím: đọc từ `InputActionAsset` (`Assets/_Project/Input/LastDescent.inputactions`, map `Player`) bằng `action.GetBindingDisplayString()`.

### 0.1 Canvas
- 1 Canvas `HUD` (Screen Space - Overlay). **Canvas Scaler**: Scale With Screen Size, Reference **1920×1080**, Match = 0.5. Pixel Perfect = bật.
- Chia các canvas con theo tần suất cập nhật, để không bắt cả HUD vẽ lại mỗi frame:
  - `HUD_Static`: khung, avatar, minimap nền.
  - `HUD_Dynamic`: thanh máu, năng lượng, số, cooldown.
  - `HUD_Popups`: banner, cảnh báo, popup mảnh ấn, nhận vai.
- Máu quái là **World Space** (mục 6.9), không nằm trong Canvas HUD.
- Đặt prefab `HUD.prefab` vào scene Game dưới `[Systems]`, hoặc tự sinh qua `RuntimeInitializeOnLoadMethod`. Khuyến nghị đặt vào scene.

### 0.2 Font
- Font: `Font/Press_Start_2P/PressStart2P-Regular.ttf` (giấy phép OFL, nhớ copy cả `OFL.txt`).
- Tạo TMP Font Asset: Render Mode **RASTER_HINTED**, Sampling Point Size 16, Padding 2, Atlas 1024, Filter **Point**. Ký tự: ASCII + `•—/%!?`. Font này không có dấu tiếng Việt, nên HUD **dùng tiếng Anh** như mockup.
- Cỡ chữ trong Spec (9, 13, 15, 18, 21, 34) đo trên mockup 1920×1080. Dùng đúng số đó làm cỡ TMP, kiểm tra ở 1080p rồi làm tròn lên bội số của 8 nếu chữ bị nhòe (Press Start 2P nét nhất ở 8/16/24/32).

### 0.3 Import ảnh
- Texture Type Sprite, Filter **Point**, Compression **None**, Mesh Type Full Rect.
- Các khung (`HUD_Frame_450x160`, `HUD_Frame_390x140`, khung ô vũ khí): đặt **Sprite Border (9-slice)** ở góc, Image Type = Sliced.
- Ảnh gốc rất to (chân dung 1312×1199, mảnh ấn ~450×850). **Đừng scale trong Canvas**: resize ảnh xuống đúng kích thước hiển thị (avatar ~96×88, mảnh ấn cao 40 trong túi đồ) hoặc đặt Max Size cho phù hợp.

---

## 1. Lấy dữ liệu: điểm vào

```csharp
// Nhân vật của máy mình xuất hiện (cả khi chơi lại):
GameEvents.LocalPlayerSpawned += (GameObject go) => {
    var avatar  = go.GetComponent<IPlayerAvatar>();          // Role, Health, Wallet, IsBot
    var player  = go.GetComponent<LastDescent.Player.PlayerAvatar>(); // RoleChanged
    var weapons = go.GetComponent<LastDescent.Player.WeaponHolder>(); // vũ khí + năng lượng
    var potion  = go.GetComponent<LastDescent.Player.PotionSlot>();   // bình máu
    var traps   = go.GetComponent<LastDescent.Traps.TrapPlacer>();    // bẫy (Defender)
    var interact= go.GetComponent<LastDescent.Player.Interactor>();   // dòng "[E] ..."
};
// Đồng đội: nhân vật còn lại trong PlayerRegistry.All (có thể là bot).
PlayerRegistry.Added += ...; PlayerRegistry.Removed += ...;
```

**Bảng nguồn dữ liệu** (tên đều là code thật; "đang làm" = sẽ có trên `develop` trước khi bạn làm tới phần đó):

| Dữ liệu | Đọc | Event báo thay đổi | Trạng thái |
|---|---|---|---|
| Máu người chơi | `Health.Current`, `Health.Max` | `Health.Changed(cur, max)` | có |
| Vai | `IPlayerAvatar.Role` (`None/Attacker/Defender`) | `PlayerAvatar.RoleChanged(role)`, `GameEvents.RoleAssigned(go, role)` | có |
| Vàng (cả 2 vai; Defender còn dùng để mua bẫy) | `Wallet.Get(Currency.Gold)` | `Wallet.Changed(currency, old, new)` | có |
| Vũ khí (3 ô; Defender chỉ dùng ô 1) | `WeaponHolder.SlotCount` (=3), `GetWeapon(i)`, `ActiveSlot`, `ActiveDefinition` | `WeaponHolder.WeaponsChanged` | có |
| Năng lượng (mana) | `WeaponHolder.Energy`, `MaxEnergy` (=180) | `WeaponHolder.EnergyChanged(cur, max)` | có |
| Giá mana của vũ khí | `WeaponDefinition.EnergyCost` (0 = vũ khí thô sơ) | — | có |
| Bình máu | `PotionSlot.HasPotion`, `Potion` | `PotionSlot.PotionChanged(def)`, `PotionSlot.Drank(healed)` | có |
| 3 ô bẫy (Defender) | `TrapPlacer.GetTrap(0..2)` (null = trống), `TrapPlacer.TrapSlotCount` (=3) | `TrapPlacer.TrapsChanged` | có |
| Ô đang chọn (Defender) | `TrapPlacer.SelectedSlot` (1 = vũ khí, 2..4 = bẫy), `Selected` | `TrapPlacer.SelectedSlotChanged(key, def)` | có |
| Giá / hồi chiêu bẫy | `TrapDefinition.Price` (vàng), `TrapPlacer.CooldownRemaining(i)`, `CooldownDuration(i)` | đọc mỗi frame khi đang hồi | có |
| Ô đặt bẫy hợp lệ | `TrapPlacer.Preview` | `TrapPlacer.PlacementValidityChanged(ok, result)` | có |
| Thiếu vàng / đang hồi | | `TrapPlacer.ActionResult(action, result)` (`NotEnoughScrap` = thiếu vàng, `OnCooldown`) | có |
| Skill Shift | component `IPlayerSkill` trên người chơi có `IsCurrent == true` → `SkillName`, `CooldownRemaining`, `CooldownDuration` | đọc mỗi frame | đang làm |
| Dòng tương tác | | `Interactor.PromptChanged(text)` (rỗng = ẩn) | có |
| Phase / round | `RunDirector.Instance.Phase` (`RoundPhase`) | `GameEvents.PhaseChanged(prev, cur)` | có |
| Số round đã qua (PASS x/4) | `RunDirector.Instance.RoundsCleared` (0..4) | `RunDirector.RoundsClearedChanged(n)` | có |
| Mục tiêu hiện tại | `RunDirector.Instance.GuideStep` | `RunDirector.GuideStepChanged(step)` | có |
| Mảnh Ấn Thạch | `ShardSystem.Inventory.Has(i)`, `.Count` | `GameEvents.ShardCollected(index, total)`, `ShardSystem.InventoryChanged(inv)` | có |
| Máu Lõi Phong Ấn (= thanh REMAINING) | | `GameEvents.SealCoreChanged(cur, max)` | có |
| Boss | `Guardian.Health`, `ArmorFraction`, `ActivePylonCount`, `Phase` | `Health.Changed`, `GameEvents.BossArmorChanged(fraction, pylons)`, `BossEncounter.Started / PhaseChanged / Enraged / Defeated` (namespace `LastDescent.Boss`) | có |
| Gục / hồi sinh | | `GameEvents.PlayerDowned(go)`, `GameEvents.ReviveProgress(go, 0..1)` | có |
| Thông báo chung | | `GameEvents.Notify(text, seconds)` | có |
| Kết thúc lượt | | `GameEvents.RunEnded(victory)` | có |
| Pause | | `PlayerInputReader.PausePressed` | có |
| Quái chết | | `Enemy.AnyKilled(enemy, killer)` | có |

`RoundPhase`: `Lobby, Round1Easy, RoleSplit, Round2Medium, Round3Hard, Reunion, Trader, BossVestibule, Round4Boss, Victory, Defeat`.

---

## 2. Bố cục: tam giác ngược

```
┌─────────────────────────────────────────────────────────────┐
│ [HP cluster]          [Banner round / cảnh báo]   [Minimap] │
│ góc trên trái           giữa trên                  [Vàng+Ấn]│
│                                                             │
│                 [Popup giữa: nhận vai / mảnh ấn]            │
│                                                             │
│                     [ [E] Open attack chest ]               │
│              [Shift][1][2][3]  + thanh ENERGY               │
└─────────────────────────────────────────────────────────────┘
```

| Cụm | Neo (anchor) | Khung asset | Kích thước |
|---|---|---|---|
| HP | Top-Left, lề 24 px | `Cụm HP/HUD_Frame_450x160_NoPadding.png` | 450×160 |
| Minimap | Top-Right, lề 24 px | `Cụm Map/HUD_Frame_390x140_NoPadding.png` | 390×140 |
| Vàng + Ấn Thạch | Top-Right, ngay dưới minimap | cùng khung, 9-slice thấp | 390×~48 |
| Vũ khí / bẫy | Bottom-Center, lề 24 px | khung ô (mục 6.4) | — |
| Banner / cảnh báo | Top-Center | không khung, nền đen mờ 60% | rộng ~900 |
| Popup giữa | Center | — | — |

---

## 3. Trục 1: theo vai (bất đối xứng)

| Vị trí | Trước khi chia vai | Attacker | Defender |
|---|---|---|---|
| Trên trái | HP xám `#c7bdc5`, avatar tân binh, bình máu | HP đỏ `#ff3131`, avatar Kỵ sĩ, bình máu | HP xanh `#5ce1e6`, avatar Robot, bình máu |
| Dưới giữa | Shift + ô 1 (vũ khí thô sơ) | Shift + 1, 2, 3 + **ENERGY** | Shift + 1 (vũ khí) + 2, 3, 4 (bẫy) + **REMAINING** |
| Trên phải | Minimap + vàng | Minimap + vàng + Ấn | Minimap + vàng + Ấn |

## 4. Trục 2: theo round (lấy từ `GameEvents.PhaseChanged`)

| Phase | HUD thay đổi |
|---|---|
| `Lobby` → `RoleSplit` (bắt đầu lượt) | Lượt chơi **bắt đầu ở hành lang 2**: `Lobby` chỉ tồn tại vài khung hình rồi nhảy thẳng sang `RoleSplit`. Mảnh 1 (Ember) được trao ngay lúc bắt đầu (`ShardCollected(0, 1)`), `RoundsCleared` = 1. Lúc này chưa có vai: HP xám, avatar tân binh, chỉ ô 1 vũ khí thô sơ. Thông báo "Run through the gate…" qua `Notify`. |
| `RoleSplit` → `Round2Medium` | Người chạy qua cổng trước thành Attacker: popup nhận vai (6.7). Đổi màu HP, avatar, bố cục thanh dưới theo vai. `Round1Easy` **không còn xảy ra** (nhưng vẫn để code xử lý cho chắc). |
| `Round2Medium`, `Round3Hard` | Banner "ROUND 2 / MEDIUM", "ROUND 3 / HARD". Defender thấy thanh REMAINING = máu Lõi Phong Ấn của hành lang đang giữ. Hiện mục tiêu. |
| `Reunion`, `Trader`, `BossVestibule` | Vào `Trader`: cảnh báo "QUICKLY UPGRADE YOUR WEAPONS…" |
| `Round4Boss` | Banner "ROUND 4 / BOSS", thanh máu boss, cảnh báo đòn đánh. |
| `Victory` / `Defeat` | Màn kết thúc (`GameEvents.RunEnded`). |

Round ↔ phòng: Round 1 = phòng 2 (bỏ qua, tính là đã xong), Round 2 = phòng 3, Round 3 = phòng 4, Round 4 = phòng 6. Banner "ROUND 1 / EASY" không còn hiện.

## 5. Trục 3: mức khẩn cấp

| Mức | Hiển thị | Kích hoạt |
|---|---|---|
| Bình thường | HP, năng lượng, minimap, ô trang bị đứng yên | — |
| Có thay đổi | Số giây hồi chiêu, Lõi mất máu, chấm quái trên minimap | event tương ứng |
| Cần phản ứng ngay | Popup nhận vai, mục tiêu mới, viền đỏ khi máu < 10%, viền tím khi boss ra đòn | mục 6.6 |

---

## 6. Chi tiết từng cụm

### 6.1 Cụm HP (trên trái)
- **2 dòng:** bản thân ở trên (thanh **320×16**), đồng đội ở dưới (thanh **320×12**). Chữ cỡ 9: `ATTACKER • YOU   100/100`, `DEFENDER   100/100`. Trước khi chia vai thì ghi `PLAYER • YOU` / `PARTNER`.
- **Màu theo vai, không theo máy:** Attacker luôn đỏ `#ff3131`, Defender luôn xanh `#5ce1e6`, chưa có vai thì `#c7bdc5`. Đổi góc nhìn sang máy kia chỉ đổi **kích thước** (mình 16, bạn 12), không đổi màu.
- **Dữ liệu:** `Health.Changed(cur, max)` của mình và của đồng đội. Thanh dùng `Image.fillAmount` hoặc đổi width, tween 0.15 s. Thêm một lớp "ghost" màu trắng chạy chậm phía sau để thấy lượng máu vừa mất.
- **Avatar** (cắt vuông ~96 px):

  | Lúc | Ảnh |
  |---|---|
  | Trước khi chia vai (vài giây đầu ở hành lang) | `Chân dung tân binh tóc vàng tro.png` (mình). Đồng đội: `Chân dung tân binh tóc nâu.png` hoặc `Nữ tân binh bím tóc vàng tro.png` |
  | Attacker | `Kỵ sĩ giáp thép với mắt vàng.png` |
  | Defender | `Robot phòng thủ giáp cam, kính xanh.png` |

- **Bình máu:** icon bình ở cuối mỗi dòng. Có bình thì sáng, không có thì mờ 30%. Nguồn: `PotionSlot.HasPotion` / `PotionChanged`. Khi `Drank` thì icon nhấp nháy và tween máu.
- **Gục:** `GameEvents.PlayerDowned(go)` → thanh chuyển xám, chữ `DOWN`. `ReviveProgress(go, p)` → vòng tiến trình cạnh avatar.

### 6.2 Minimap (trên phải)
- **Nền:** `Cụm Map/d1409341-…webp` (sơ đồ 6 ô phòng nối bằng hành lang). Map cố định, không cần camera render.
- **Chữ:** `PASS x/4` (cỡ 9), x = `RunDirector.Instance.RoundsCleared`, cập nhật khi có `RoundsClearedChanged`. Bắt đầu lượt là 1 (phòng Easy tính là đã qua), dọn phòng 3 → 2, dọn phòng 4 → 3, boss chết → 4.
- **Ô phòng sáng lên** theo phòng đã qua.
- **Chấm:**

  | Đối tượng | Nguồn vị trí | Màu gợi ý |
  |---|---|---|
  | Mình / đồng đội | `PlayerRegistry.All[i].gameObject.transform.position` | đỏ/xanh theo vai |
  | Quái | `FindObjectsByType<LastDescent.Enemies.Enemy>()` mỗi 0.25 s (đừng quét mỗi frame) | đỏ sẫm |
  | Trụ spawn | `SpawnerRegistry` (Core) | tím |
  | Quầy giao dịch | `FindAnyObjectByType<LastDescent.Flow.Trader>()` (1 lần) | vàng |

- **Đổi tọa độ thế giới sang minimap.** Map nằm theo trục x, các phòng ở y ≈ 33.5:

  | Phòng | Tâm x | Kích thước |
  |---|---|---|
  | Lobby (1) | 23.5 | 17×17 |
  | Easy (2) | 54.5 | 17×17 |
  | Medium (3) | 85.5 | 17×17 |
  | Hard (4) | 116.5 | 17×17 |
  | Trader (5) | 144.5 | — |
  | Tiền sảnh boss | 162.5 | — |
  | Boss (6) | 186.5 | — |

  Ghép từng ô phòng trên ảnh minimap với tâm phòng ở bảng trên (nội suy tuyến tính theo x giữa các tâm phòng). Lấy số chính xác từ các object `Confiner_Room*` trong scene, hoặc nhờ gameplay thêm `DungeonMap` API (mục 8).

### 6.3 Vàng + Ấn Thạch (dưới minimap)
- Icon đồng xu và số vàng (`Wallet.Changed`, `Currency.Gold`). Khi cộng: số nhảy và tween đếm lên.
- 4 ô Ấn Thạch, cao 40 px:
  - Đã có: `01_Ember.png`, `02_Arcane.png`, `03_Crimson.png`, `04_Abyss.png`.
  - Chưa có: bản `_uncaptured_colored.png` (khung trống viền màu).
- Nguồn: `ShardSystem.Inventory.Has(i)`; cập nhật khi có `GameEvents.ShardCollected(index, total)`. Index 0..3 ứng với Ember, Arcane, Crimson, Abyss.
- Không còn Scrap: Defender mua bẫy bằng **vàng**, nên chỉ cần hiện vàng.

### 6.4 Thanh vũ khí / bẫy (dưới giữa)
- **Khung ô:**

  | Trạng thái | Màu | Asset |
  |---|---|---|
  | Ô đang dùng | `#e6a100` | `Khung HUD pixel vàng trong suốt.png` |
  | Ô không dùng | `#545454` | `Khung pixel xám nền trong suốt.png` |
  | Skill Shift | `#0057ad` | `Khung HUD pixel xanh lam trong suốt.png` |
  | Hết năng lượng / không đủ tiền | đỏ | `Khung ô vuông đỏ trong suốt.png` |

  Ô vuông ~56×56, số phím ở góc trên trái (cỡ 9), icon vũ khí/bẫy ở giữa (`ItemDefinition.Icon`).
- **Trước khi chia vai:** `[Shift] [1]`. Ô 1 là vũ khí thô sơ (`GetWeapon(0)`).
- **Attacker:**
  - `[Shift] [1] [2] [3]`: phím 1/2/3 chọn ô, R đổi vòng sang ô tiếp theo có vũ khí.
  - Ô 1 luôn là vũ khí thô sơ (không tốn mana, không bao giờ bị thay). Ô 2-3 là vũ khí tiên tiến, từ rương công hoặc mua ở Trader; ô trống thì vẽ khung xám không icon.
  - Ô sáng = `WeaponHolder.ActiveSlot`, cập nhật khi `WeaponsChanged`.
  - **ENERGY** `#9440dd`, **350×12**, chữ `ENERGY  180/180`, từ `EnergyChanged(cur, max)`. Vũ khí có `EnergyCost > 0` mà năng lượng < giá → khung ô đỏ.
- **Defender:**
  - `[Shift] [1] [2] [3] [4]`: ô 1 = vũ khí (`GetWeapon(0)`), ô 2-4 = 3 bẫy (`TrapPlacer.GetTrap(0..2)`, rỗng cho tới khi mở rương thủ).
  - Ô sáng: `TrapPlacer.SelectedSlot` (1 = vũ khí, 2..4 = bẫy), cập nhật khi `SelectedSlotChanged`. Phím 1 hoặc **chuột phải** quay về vũ khí; phím 2-4 chọn bẫy rồi **chuột trái** đặt.
  - Mỗi ô bẫy hiện **giá vàng** (`TrapDefinition.Price`, cỡ 9 ở góc dưới) và **hồi chiêu** (`TrapPlacer.CooldownRemaining(i)` / `CooldownDuration(i)`, lớp phủ radial + số giây). Không đủ vàng → khung ô đỏ.
  - Thanh **REMAINING** `#e6a45b`, **380×12** = máu Lõi Phong Ấn của hành lang đang giữ, từ `GameEvents.SealCoreChanged(cur, max)`. Chỉ hiện khi đang giữ hành lang (Round 2-3), Lõi về 0 là thua.
- **Skill Shift** (khung `#0057ad`):
  - Attacker: **Dash** (lướt ngắn, có bất tử ngắn), hồi **4 s**. Defender: **Armor** (giáp ảo chặn sát thương **5 s**), hồi **6 s**. Trước khi chia vai dùng Dash.
  - Lấy component `IPlayerSkill` có `IsCurrent == true` trên nhân vật; chữ trong ô = `SkillName`. Hồi chiêu = lớp phủ tối Image Filled Radial360 theo `CooldownRemaining / CooldownDuration` + số giây ở giữa.
  - Khi Armor đang bật nên viền ô sáng nhấp nháy (đọc `IsActive` sẽ có trong interface, mục 8).
- **Vùng đặt bẫy:** lưới xanh/đỏ dưới chân **đã có trong thế giới** (bóng mờ của `TrapPlacer`). HUD chỉ cần đổi khung ô sang đỏ khi `PlacementValidityChanged(false, …)` hoặc khi `ActionResult` trả `NotEnoughScrap` (thiếu vàng) / `OnCooldown`.
- **Dòng tương tác** ngay trên thanh: `[E]  Open attack chest`, từ `Interactor.PromptChanged` (chuỗi rỗng thì ẩn).

### 6.5 Banner round + mục tiêu (giữa trên)
- Khi `PhaseChanged` vào `Round2Medium`, `Round3Hard`, `Round4Boss` (`Round1Easy` đã bị bỏ qua, nếu có thì vẫn hiện "ROUND 1 / EASY"):
  - `ROUND n` cỡ 15, màu `#ffbd59`.
  - Dòng dưới cỡ 13: `EASY` / `MEDIUM` / `HARD` / `BOSS`.
  - Trượt xuống trong 0.3 s, giữ 2.5 s, rồi mờ dần.
- Dòng mục tiêu nhỏ (cỡ 9) lấy từ `RunDirector.GuideStepChanged`. Map từng `GuideStep` sang câu tiếng Anh, ví dụ "Defeat monsters and collect the fragments". Các giá trị nằm trong enum `GuideStep` (`Flow/FX/GuideDirector.cs`).

### 6.6 Cảnh báo (giữa trên + viền màn hình)
- Tiêu đề cỡ 18 (`WARNING!` hoặc `ATTENTION!`), nội dung cỡ 15. Viền màn hình là Image full-screen dạng vignette, alpha nhấp nháy 0.6 s.

  | Cảnh báo | Điều kiện | Viền | Câu chữ |
  |---|---|---|---|
  | Máu thấp | máu mình < 10% (`Health.Changed`) | đỏ sẫm, nhấp nháy | `WARNING!` – `YOUR HEALTH IS BELOW 10% — PRESS "H" TO USE A RECOVERY POTION QUICKLY!` |
  | Boss ra đòn | boss bắt đầu telegraph đòn | tím | `ATTENTION!` – `THE BOSS IS PREPARING TO STRIKE — BE CAREFUL` |
  | Chuẩn bị boss | vào `Trader` | không | `ATTENTION!` – `QUICKLY UPGRADE YOUR WEAPONS TO PREPARE FOR THE FINAL ASSAULT` |

- Game đã có sẵn `FX/LowHealthVignette` (post-process đỏ). Viền UI vẽ chồng lên được, nhưng đừng tắt cái có sẵn.
- **Boss ra đòn:** hiện chưa có event public (mục 8). Tạm thời đọc `Guardian.AttackState` mỗi frame khi đang đánh boss.

### 6.7 Popup nhận vai (giữa màn hình)
- Kích hoạt: `GameEvents.RoleAssigned(go, role)` **với `go` là nhân vật của mình**.
- Dải ngang full width, nền đen 80%, kẻ viền trên và dưới:
  - Attacker: viền `#ff3131`, chữ `YOU ARE THE ATTACKER!` cỡ 34, chữ "ATTACKER" màu đỏ. Dòng dưới cỡ 21, màu `#ffbd59`: `fight monsters, collect fragments, and unlock the next rooms`.
  - Defender: viền `#5ce1e6`, `YOU ARE THE DEFENDER!` ("DEFENDER" màu xanh), dòng dưới: `Protect the corridor from monsters and collect fragments`.
  - Mockup viết "DEFFENDER", phải sửa thành **DEFENDER**.
- Mở ra 0.25 s, giữ 3 s, đóng lại. Không chặn input.

### 6.8 Popup nhận Mảnh Ấn Thạch
- Kích hoạt: `GameEvents.ShardCollected(index, total)`.
- **Trình tự:**
  1. Nền đen mờ 70%.
  2. Mảnh to ở giữa, kèm tia sáng tỏa quanh, xoay chậm. Ảnh tia: `Ember tỏa sáng.png`, `Thánh vật mắt tím giữa tia tím.png`, `Mảnh đá đen rực lửa.png`, `Khiên rune xanh ngọc thức tỉnh.png`, chọn theo từng mảnh.
  3. Giữ 1.2 s.
  4. Mảnh thu nhỏ và bay thẳng vào ô của nó ở cụm 6.3 (tween position + scale 0.6 s, OutCubic).
  5. Ô chuyển từ bản uncaptured sang bản đã có.
- Thứ tự mảnh trong game:

  | Mảnh | Khi nào nhận |
  |---|---|
  | 1 Ember | **ngay lúc bắt đầu lượt** (phòng Easy bị bỏ qua). Popup Ember sẽ phát trong vài giây đầu |
  | 2 Arcane | Defender giữ xong hành lang 2–3 |
  | 3 Crimson | Attacker dọn xong phòng Hard |
  | 4 Abyss | boss chết |

  Trên đường đi, gameplay đã có hiệu ứng thế giới riêng: mảnh hút về nhân vật, đường sáng cổ ngữ. Popup UI phát **sau** đó.

### 6.9 Máu quái (trên đầu quái)
- Thanh đỏ sẫm `#661414` trên nền đen, cao ~3 px thế giới, rộng theo quái.
- Gắn khi quái xuất hiện, gỡ khi chết, dùng pool. Có 2 cách:
  - Lấy mỗi `LastDescent.Enemies.Enemy` trong scene và đọc `GetComponent<Health>()`.
  - Nhờ gameplay thêm event `Enemy.AnySpawned` (mục 8).
- Cập nhật theo `Health.Changed`. Chỉ hiện khi máu < max để đỡ rối (tùy designer).
- Nên dùng **World Space Canvas nhỏ gắn theo quái**, hoặc 2 `SpriteRenderer` (nhẹ hơn). Sorting layer `Overhead` (đã có).
- Boss dùng **thanh máu boss** riêng ở giữa trên: `BOSS HEALTH` + máu + phần giáp. Giáp lấy từ `BossArmorChanged(fraction, pylons)`, vẽ lớp trắng xanh chồng lên thanh máu, chia 4 đoạn theo số trụ. Hiện từ `BossEncounter.Started` đến `Defeated`.

### 6.10 Vật phẩm rơi (thế giới)
Thiết kế: viên mana tím 40×35, đồng xu vàng 40×35, bình máu 40×40. Đây là **sprite thế giới** của các pickup, không thuộc HUD. Người làm UI chỉ cần giao file sprite (chưa có trong zip). Phía gameplay sẽ thay vào prefab `Prefabs/Player/Pickups/*.prefab`.

### 6.11 Màn khác
- **Pause** (ESC, `PlayerInputReader.PausePressed`): Resume / Restart / Quit. Restart gọi `NetworkSceneFlow.RequestRestart()` (chỉ host).
- **Kết thúc** (`GameEvents.RunEnded(victory)`): VICTORY / DEFEAT + nút chơi lại.
- **Menu chính / phòng online:** sau này thay `DebugOverlay`. Gọi `SessionService.Instance`: `StartSoloWithBot()`, `CreateSessionAsync()` (trả mã phòng qua `JoinCodeReady`), `JoinByCodeAsync(code)`, nghe `StateChanged` và `Error`.

---

## 7. Đã chốt: gameplay theo thiết kế HUD

**Phím (bàn phím + chuột):**

| Phím | Tác dụng |
|---|---|
| WASD | di chuyển |
| Chuột trái / Space / J (giữ) | đánh / bắn, tự ngắm. Defender đang cầm bẫy: chuột trái = đặt bẫy |
| 1 / 2 / 3 | Attacker: chọn ô vũ khí |
| 1 / 2 / 3 / 4 | Defender: 1 = vũ khí, 2-4 = bẫy |
| Chuột phải | Defender: hủy đặt bẫy, cầm lại vũ khí |
| **E** | nhặt vũ khí / mở rương / tương tác (cả Trader) |
| **R** | đổi vũ khí (vòng qua các ô có vũ khí) |
| **H** | uống bình máu (hồi **25%** máu tối đa) |
| **Shift** | skill riêng: Attacker **Dash** hồi 4 s; Defender **Armor** 5 s, hồi 6 s |
| G | chuyển 20 vàng cho đồng đội |
| T | Defender gửi tiếp tế cho Attacker (tốn vàng) |
| F | ném lựu đạn (không có trong thiết kế, giữ lại làm phụ) |
| Z X C | tín hiệu nhanh |
| ESC | tạm dừng |
| F1 / F2 / F3 | debug panel / tự chơi (demo) / ẩn bảng phím tạm (chỉ trong Editor) |

**Luật đã đổi theo thiết kế:**

| # | Nội dung | Trạng thái |
|---|---|---|
| 1 | Bắt đầu ở hành lang 2, ai qua cổng trước thành Attacker (bỏ lobby + phòng Easy; Mảnh 1 trao ngay khi bắt đầu) | xong |
| 2 | Phím E/R/H, 1-2-3 (Attacker), 1-2-3-4 + chuột phải (Defender) | xong |
| 3 | Attacker 3 ô vũ khí, ô 1 là vũ khí thô sơ luôn giữ | xong |
| 4 | Năng lượng tối đa 180; vũ khí thô sơ miễn phí, vũ khí tiên tiến 1 mana/phát hoặc 1 mana/nhát chém | đang làm (số liệu) |
| 5 | Defender 1 vũ khí + 3 ô bẫy (từ rương thủ / Trader), đặt bẫy trả **vàng**, mỗi ô hồi chiêu theo giây. Không còn Scrap | xong |
| 6 | Shift: Attacker Dash hồi 4 s, Defender Armor 5 s hồi 6 s | đang làm |
| 7 | Bình máu hồi 25% | đang làm (số liệu) |
| 8 | Quái chết rơi đồng xu vàng tự hút về người giết | đang làm |
| 9 | REMAINING = máu Lõi Phong Ấn của hành lang | xong (event có sẵn) |
| 10 | Minimap `PASS x/4` (mockup ghi 2/7 là nhầm) | xong (`RoundsCleared`) |

Người làm UI vẽ theo thiết kế, nhưng **đọc số ô, số max, giá, cooldown từ dữ liệu**, đừng hard-code.

## 8. API phía gameplay còn sẽ thêm cho UI (gameplay làm, UI không tự sửa)

| API | Dùng cho | Trạng thái |
|---|---|---|
| `IPlayerSkill` (`SkillName`, `IsCurrent`, `CooldownRemaining`, `CooldownDuration`) + `IsActive` | ô Shift | interface có, component đang làm |
| `Enemy.AnySpawned` / `AnyDespawned` (static event) | máu quái, chấm minimap, khỏi phải `FindObjectsByType` | sẽ thêm |
| `BossEncounter.AttackTelegraphed(attackName)` (static event) | cảnh báo viền tím | sẽ thêm |
| `DungeonMap` public: bounds từng phòng, id phòng hiện tại của mỗi người chơi | minimap | sẽ thêm |
| Text mục tiêu cho từng `GuideStep` | dòng mục tiêu | sẽ thêm |
| `GameEvents.LocalPlayerDespawned` | dọn HUD khi chơi lại | sẽ thêm |
| `RunDirector.RoundsCleared` + `RoundsClearedChanged` | `PASS x/4` | **có** |
| `TrapPlacer.GetTrap`, `TrapsChanged`, `CooldownRemaining/Duration` | ô bẫy | **có** |

## 9. Bảng asset (từ `HUD.zip`)

| File | Dùng ở |
|---|---|
| `Cụm HP/HUD_Frame_450x160_NoPadding.png` | khung cụm HP (9-slice) |
| `Cụm HP/Khung HP.jpg` | ảnh tham khảo khung (JPG có nền trắng, **không dùng in-game**) |
| `Cụm HP/Chân dung tân binh tóc vàng tro.png`, `…tóc nâu.png`, `Nữ tân binh bím tóc vàng tro.png` | avatar trước khi chia vai |
| `Cụm HP/Kỵ sĩ giáp thép với mắt vàng.png` | avatar Attacker |
| `Cụm HP/Robot phòng thủ giáp cam, kính xanh.png` | avatar Defender |
| `Cụm Map/HUD_Frame_390x140_NoPadding.png` | khung minimap, khung vàng |
| `Cụm Map/d1409341-….webp` | ảnh nền minimap. Unity không import WebP, nên **đổi sang PNG** trước |
| `Cụm vũ khi - bẫy/Khung HUD pixel vàng trong suốt.png` | ô đang dùng |
| `Cụm vũ khi - bẫy/Khung pixel xám nền trong suốt.png` | ô không dùng |
| `Cụm vũ khi - bẫy/Khung HUD pixel xanh lam trong suốt.png` | ô Shift |
| `Cụm vũ khi - bẫy/Khung ô vuông đỏ trong suốt.png` | ô báo lỗi / thiếu tiền |
| `Cụm vũ khi - bẫy/Khung góc cyan bán trong suốt.png` | khung chọn ô đặt bẫy (tùy chọn) |
| `Cụm vũ khi - bẫy/Túi ấn cổ phát sáng tím.png` | icon túi Ấn Thạch |
| `Cụm mảnh hóa thạch, vàng/0X_*.png` và `0X_*_uncaptured_colored.png` | 4 ô Ấn Thạch (đã có / chưa có) |
| `Cụm mảnh hóa thạch, vàng/{Ember tỏa sáng, Thánh vật…, Mảnh đá đen…, Khiên rune…}.png` | popup nhận mảnh (có tia sáng) |
| `Font/Press_Start_2P/*` | font toàn bộ HUD |
| `References/tham khảo.zip` | ảnh tham khảo của designer |

Các ảnh khung 1454×1082 có rất nhiều viền trong suốt thừa. Crop sát rồi mới đặt 9-slice.

## 10. Thứ tự làm đề xuất và tiêu chí xong

| Bước | Việc | Xong khi |
|---|---|---|
| 1 | Canvas, font, import asset, `HudRoot` nghe `LocalPlayerSpawned` | Play thấy khung 3 góc ở 1920×1080 và 1280×720 không vỡ |
| 2 | Cụm HP (mình + đồng đội + avatar + bình) | bị đánh thì thanh giảm. Chia vai thì đổi màu và avatar |
| 3 | Thanh vũ khí / bẫy + ENERGY + dòng `[E]` | bấm 1/2/3 hoặc R thì ô sáng đổi. Bắn súng thì energy giảm |
| 4 | Vàng + 4 ô Ấn + popup nhận mảnh | dọn phòng Easy thì popup Ember bay vào ô 1 |
| 5 | Banner round + popup nhận vai | qua cửa hành lang 2 thì hiện "YOU ARE THE ATTACKER!" |
| 6 | Minimap + chấm | chấm di chuyển đúng phòng. `PASS` tăng khi xong round |
| 7 | Cảnh báo + máu boss + máu quái | máu < 10% thì viền đỏ. Vào phòng boss có thanh boss |
| 8 | Pause, kết thúc | ESC dừng. Thắng/thua hiện màn kết |

- **Kiểm tra:** chơi Solo with Bot (bấm Play). Dùng F1 → cheat: +100 Gold, Kill all enemies, Skip (chọn phase), Restart run để đi nhanh qua các round.
- **Bằng chứng:** mỗi màn hình HUD chụp 1 ảnh, lưu vào `production/qa/evidence/ui/` (quy định của dự án).
- **Online:** test 2 máy bằng Host Online / Join mã phòng. Đồng đội phải thấy máu của nhau cập nhật.
