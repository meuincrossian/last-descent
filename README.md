# Last Descent

Game **co-op 2 người**, pixel art 2D góc nhìn từ trên xuống, phong cách dark fantasy.
Thể loại: roguelike · co-op · dungeon raiders · tower defense. Làm bằng **Unity 6.6 (URP 2D)**, chơi được trên **trình duyệt (WebGL)** và **Windows**.

**▶ Chơi ngay trên trình duyệt:** https://last-descent.ast-escent.workers.dev
(máy tính, không cần cài đặt; lần tải đầu có thể hơi lâu)

> Từ một biến cố bí ẩn, cổng hầm ngục xuất hiện khắp thế giới. Hai Dungeon Raider vào hầm kiếm tiền và trang bị —
> rồi gặp một hiện tượng chưa từng được ghi nhận: **hầm ngục biến đổi**.

## Các map

| Map | Scene | Nội dung |
|---|---|---|
| **THE DESCENT** | `Assets/_Project/Scenes/Game.unity` | Lượt chơi chính: lobby → round 1 cùng đánh → cửa sập tách đôi, một người **Công** (Attacker), một người **Thủ** (Defender, đặt bẫy giữ hành lang) → trader room → phòng boss Guardian có 4 trụ tạo giáp. |
| **MAYA TEMPLE** | `Assets/Scenes/PuzzleDungeon.unity` | Đền Maya giải đố co-op, 8 phòng. Gợi ý và chỗ thao tác nằm ở hai phía, hai người phải nói cho nhau nghe mới giải được. Mở bằng **NEXT MAP** sau khi thắng THE DESCENT hoặc chọn trong co-op lobby. |

Chế độ chơi: **Online** (host tạo phòng, bạn nhập mã 6 ký tự) hoặc **Solo + Bot** (chạy local, không cần mạng).
Có voice chat (Vivox), kể cả trên web.

## Điều khiển (bàn phím + chuột)

| Hành động | Phím |
|---|---|
| Di chuyển | WASD / phím mũi tên |
| Bắn / đánh | Chuột trái, Space, J |
| Đòn phụ | Chuột phải |
| Lăn né | Left Shift |
| Lựu đạn / kỹ năng | F |
| Tương tác | E |
| Chọn vũ khí / bẫy | 1 – 6 |
| Uống bình máu | H |
| Tặng vàng / gửi tiếp tế cho đồng đội | G / T |
| Ping | Z, X, C |
| Tạm dừng | Esc |
| Overlay debug (bản dev) | F1 |

Tay cầm gamepad cũng được hỗ trợ. Bảng đầy đủ: `Assets/_Project/Input/LastDescent.inputactions`.

## Bắt đầu

**Yêu cầu:** Unity **6000.6.11f1** (Unity 6.6).

1. Clone repo, mở thư mục gốc bằng Unity Hub.
2. Mở scene `Assets/_Project/Scenes/Game.unity` và bấm Play. Chọn **Solo with Bot** để chơi ngay.
3. Muốn chơi **online**: link project với Unity Cloud và bật Relay + Lobby — làm một lần, xem `docs/features/net-bot.md` (mục *Online setup*).

Chơi 2 người trên một máy để test: build bản Windows (dưới đây), mở song song với Editor.

## Build bằng dòng lệnh

Mọi asset, prefab và scene đều dựng lại được bằng code (không cần kéo thả):

```bash
# Dựng lại toàn bộ asset, prefab, danh sách prefab mạng và scene Game.unity
Unity -batchmode -nographics -projectPath . -executeMethod LastDescent.EditorTools.GameIntegration.BuildAll -quit
```

Trong Editor: menu **LastDescent → Build → ALL (integration)**.

Build game (các scene bật trong *File → Build Settings*):

```bash
# WebGL → Builds/Web
Unity -batchmode -nographics -projectPath . -executeMethod LastDescent.EditorTemp.RemoteRunner.BuildWebGL -quit
```

```bash
# Windows 64-bit → Builds/Windows/LastDescent.exe
Unity -batchmode -nographics -projectPath . -executeMethod LastDescent.EditorTemp.RemoteRunner.BuildWindows -quit
```

Kết quả build ghi vào `Logs/ld-result-build.txt`.

### Đưa bản web lên Cloudflare

Bản WebGL được host bằng Cloudflare Workers (static assets, cấu hình trong `wrangler.jsonc`).
Cần `npx wrangler login` một lần, sau đó:

```bash
tools/deploy-web.sh
```

Script tự chia file data thành các phần 20 MiB (`tools/split-web-data.py`) để vừa giới hạn 25 MiB/file của Cloudflare.

## Kiểm thử

```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults Logs/tests.xml
```

```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml
```

- **EditMode** (`Assets/_Project/Tests/EditMode/`): công thức sát thương, tự ngắm, lưới bẫy, đợt quái, state machine, giáp boss, luật hồi sinh, shop, mã phòng, bot, voice…
- **PlayMode** (`Assets/_Project/Tests/PlayMode/`): `GameSmokeTests` chạy scene thật solo + bot tới Victory; `BossPylonTests`.

## Cấu trúc thư mục

```text
Assets/
├── _Project/                 # Code và dữ liệu của game
│   ├── Scripts/Runtime/      # Core, Player, Traps, Enemies, Flow, Boss, Maya, Net, Bot, FX, Audio, CameraSystem…
│   ├── Scripts/Editor/       # Builder dựng asset/prefab/scene bằng code
│   ├── Data/                 # ScriptableObject: mọi số liệu gameplay
│   ├── Scenes/               # Game.unity + các scene test từng hệ thống
│   ├── Input/  Audio/  UI/  Prefabs/  Art/
│   └── Tests/                # EditMode + PlayMode
├── Scenes/PuzzleDungeon.unity  # Map MAYA TEMPLE
└── LastDescent*/  Art/  …    # Gói art (nhân vật, animation, lobby, map)
design/gdd/                   # Thiết kế gameplay (gameplay-source.md, decisions.md)
docs/                         # Tài liệu kỹ thuật
tools/                        # Script deploy web, generator dungeon
.claude/                      # Agent và skill của Claude Code Game Studios
```

## Công nghệ

Unity 6.6 · URP 2D (Light2D, post-process) · Netcode for GameObjects · Multiplayer Services (Sessions, Relay, Lobby) ·
Vivox voice · Cinemachine 3 · Input System · AI Navigation + NavMeshPlus · PrimeTween · Unity Test Framework.

Kiến trúc: mỗi hệ thống một namespace, chỉ nói chuyện qua hợp đồng trong `Core` (`Health`, `Wallet`, `GameEvents`, các interface…);
số liệu nằm trong ScriptableObject; mạng server-authoritative. Người chơi và bot dùng chung code nhân vật qua `IPlayerIntent`.

## Tài liệu

| Tài liệu | Nội dung |
|---|---|
| `docs/TECH-SUMMARY.md` | Tổng hợp kỹ thuật: package, tính năng Unity dùng ở đâu, việc còn thiếu |
| `docs/architecture/ARCHITECTURE.md` | Kiến trúc chi tiết |
| `docs/features/*.md` | Ghi chú từng hệ thống: player, enemies, traps, flow, boss, presentation, net-bot |
| `docs/ui/HUD-TECH-SPEC.md` | Đặc tả HUD |
| `docs/maya-temple/` | Danh sách câu đố và ảnh các phòng của MAYA TEMPLE |
| `design/gdd/` | Thiết kế gameplay gốc và các quyết định |

## Quy trình làm việc

- Nhánh: `main` (bảo vệ) / `develop` / `feature/*`, merge qua Pull Request.
- Commit theo [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `docs:`, `chore:`…
- Dự án dùng template **Claude Code Game Studios** (`.claude/`, `CLAUDE.md`): các agent và skill hỗ trợ thiết kế, code, QA.
  Hướng dẫn: `docs/WORKFLOW-GUIDE.md`.

## Giấy phép và ghi công

- Code: MIT — xem `LICENSE`.
- Âm thanh: CC0 (Kenney, Juhani Junkala) — xem `Assets/_Project/Audio/CREDITS.txt`.
