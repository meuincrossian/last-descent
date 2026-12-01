# Bộ bẫy v1 — Ancient Dungeon

6 loại bẫy người chơi tự đặt, vẽ theo phong cách pixel art của map Ancient Dungeon
(vẽ 16 px rồi phóng 2 lần, 32 PPU), kèm hệ thống đặt bẫy và quái test.

## Các bẫy (`Assets/Prefabs/Traps`)

| Prefab | Bẫy | Tác dụng |
|---|---|---|
| `Trap_Spikes` | Bẫy gai | 5 lỗ trên sàn, gai thuôn dài trồi lên theo nhịp (chu kỳ 2,2 s): 8 sát thương. |
| `Trap_BearTrap` | Kẹp gấu | **Dùng 1 lần.** Sập vào kẻ địch đầu tiên (animation 3 khung): 25 sát thương, kéo vào giữa kẹp và ghim đứng yên vĩnh viễn. Quái khác đi xuyên qua. Khi con bị kẹp chết, kẹp mờ dần, biến mất và trả lại ô. |
| `Trap_CrossbowTower` | Tháp nỏ | Tháp đá cao 2,25 ô, nỏ tự xoay, ngắm đón đầu, bắn tên trong tầm 6 ô: 10 sát thương. Tường chặn tên. |
| `Trap_SpinningAxe` | Rìu xoay | Cán dài 3 ô × rộng 1 ô, mỗi đầu là rìu 2 lưỡi lưỡi liềm, xoay quanh trụ: 12 sát thương, tầm khoảng 1,5 ô. |
| `Trap_SawBlade` | Lưỡi cưa (3 ô) | Lưỡi cưa dựng đứng quay trong khe ray, chạy qua lại dọc 3 ô: 6 sát thương mỗi lần cắt. |
| `Trap_Bramble` | Bụi gai sống | Rình với mắt lim dim; có quái lọt vào thì thức dậy, vươn 2 tay dây leo móc giữ, dây gai quấn lên chân con mồi. Làm chậm 55 % và 2 sát thương/giây. Mắt phát sáng đỏ (Light2D). |

Mọi chỉ số đều là trường chỉnh được trong Inspector trên từng prefab.

## Script (`Assets/Scripts/Traps`, namespace `AncientDungeon.Traps`)

- `Health` — máu + làm chậm (`ApplySlow`) và giữ chân (`Root`). **Mọi thứ bẫy gây sát thương được đều cần component này.**
- `TrapBase` — hàm dùng chung; bẫy tìm mục tiêu bằng overlap query (không dùng trigger callback) nên không phụ thuộc ma trận va chạm layer.
- `SpikeFloorTrap`, `BearTrap`, `CrossbowTower` + `CrossbowBolt`, `SpinningAxeTrap`, `SawBladeTrap`, `ThornBrambleTrap`.
- `TrapPlacer` — phím 1-6 / cuộn chuột chọn bẫy, chuột trái đặt lên ô sàn trống, chuột phải gỡ. Gọi bằng code: `TryPlace(index, cell)` / `TryRemove(cell)`.
- `TrapEnemy` + `EnemySpawner` — quái test đi theo các điểm đường, có thanh máu (gán sprite sheet trên spawner).

Kèm theo (phụ thuộc): `FlickerLight2D` (ánh sáng lửa bập bùng / nhịp / lung linh), `YSortOrder`, `MapLayers`.

## Cài vào project khác

1. URP dùng **2D Renderer** (ánh mắt bụi gai và đèn nhấp nháy là `Light2D`).
2. Tạo sorting layer **`Floor`** và **`Objects`** (bẫy sát sàn vẽ trên `Floor`, bẫy cao và quái trên `Objects`).
3. Tùy chọn: physics layer `Wall`, `Cover`, `Door` (tên nỏ dừng khi chạm) và `Enemy`.
4. Quái cần `Health`, `Rigidbody2D` và collider. Kẹp gấu chuyển body của con bị kẹp thành Kinematic và collider thành trigger trong lúc ghim.

## Art

Sprite ở `Assets/Art/Traps` (Single sprite, 32 PPU, Point filter, không nén).
Pivot: `crossbow_base`, `axe_post`, `saw_0..2` ở giữa đáy; `spikes_*` tùy chỉnh (0.5, 1/3); còn lại ở giữa.
`Source/trap_art.py` vẽ lại toàn bộ sprite (cần Python + Pillow):

```
python trap_art.py <thư mục xuất> <ảnh preview.png>
```
