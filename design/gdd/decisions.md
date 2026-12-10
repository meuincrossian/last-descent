# Last Descent — Các quyết định thiết kế đã chốt (01/12/2026)

Bổ sung cho `gameplay-source.md`. Khi hai tài liệu mâu thuẫn, ưu tiên **gameplay-source.md** cho luật chơi, còn **file này** cho những gì bản gốc chưa nói.

## Chế độ chơi
- **2 người online** bằng mã phòng (NGO + Relay/Sessions), có thêm chế độ **chơi với bot**: bot là đồng đội, đi sau khoảng 3 giây giống prototype.
- **PC bàn phím + chuột**, có hỗ trợ tay cầm qua Input System.

## Vai trò
- Ở lobby và round 1, 2 người giống nhau: chỉ có vũ khí cận chiến và 1 bình máu.
- **Ai qua cửa đầu round 2 trước thì thành Attacker (Knight)**, người còn lại là **Defender (Engineer)**. Vai khóa đến hết lượt chơi. Khi chia vai, nhân vật đổi sang skin tương ứng.
- Cửa sập tách đôi, 2 rương rơi xuống: rương công cho Attacker, rương thủ cho Defender.

## Attacker
- **Tự ngắm (auto-aim)** con quái gần nhất trong tầm nhìn, giữ Space/J/chuột trái để bắn.
- Cầm **2 vũ khí**, F để đổi. Súng mạnh tốn **năng lượng**, nhặt viên năng lượng xanh do quái rơi.
- Shift lăn né (có i-frame), R ném lựu đạn, E nhặt/mở/tương tác, Q uống bình máu.
- Các loại vũ khí: kiếm, súng lục, shotgun, súng trường, cung, pháo (tất cả là ScriptableObject).

## Defender
- Đặt bẫy **theo ô lưới**, có bóng mờ xem trước. Phím 1–6 chọn bẫy, chuột trái đặt, E nâng cấp bẫy đang trỏ, chuột phải bán (hoàn lại một phần).
- 6 bẫy theo art pack: Spikes, BearTrap, Bramble (làm chậm), SawBlade, SpinningAxe, CrossbowTower.
- Có vũ khí cận chiến (dao) tự ngắm, yếu hơn của Attacker.
- Giữ **Lõi Phong Ấn** đặt ở mỗi hành lang. Lõi có thanh máu, quái lọt qua bẫy sẽ đánh lõi. **Lõi vỡ = cả đội thua.**

## Kinh tế
- **Vàng** riêng từng người: ai hạ quái thì người đó nhận, vàng tự bay về. Dùng để mua đồ ở Trader. G để chuyển 20 vàng cho đồng đội, chuyển được cả khi đang bị tách.
- **Scrap** của Defender: rơi từ quái chết ở hành lang. Dùng để xây và nâng cấp bẫy.
- Mỗi người chỉ cầm **1 bình máu**, mua lại ở Trader.

## Roguelike
- Map 6 phòng **cố định** (theo art pack). **Ngẫu nhiên:** đồ trong rương, đồ rơi, hàng ở Trader, đội hình quái (theo nhóm có cân bằng).
- Thua (1 người chết ở phòng thường, hoặc lõi vỡ) thì **chơi lại từ đầu**. Không có nâng cấp vĩnh viễn.
- Một lượt chơi trọn vẹn dài khoảng **15–20 phút**.

## Boss Guardian
- Làm đủ cơ chế: 4 trụ tạo giáp (mỗi trụ ¼ giáp), spawn quái nhỏ ở giây 10, sau 30 giây spawn nhiều hơn và thêm giáp, phá trụ thì mất phần giáp tương ứng. Hồi sinh trong 5 giây, mất 20% máu tối đa của người được cứu.
- **Sprite tạm**: phóng to quái có sẵn và thêm hiệu ứng, art đổi sau.

## Hiệu ứng
- Combat feel: rung màn hình, hit-stop, nháy trắng, knockback, số sát thương, particle.
- Light2D theo phòng, bloom, vignette, đổi màu khi máu thấp.
- Hiệu ứng cốt truyện: hầm rung chuyển, cửa sập tách đôi, đường sáng cổ ngữ, 4 mảnh Ấn Thạch → Cổ Ấn, chiếu bản đồ.
- **Âm thanh:** chỉ cắm sẵn chỗ (`SoundCue` chưa có clip). Sau này lấy từ Epidemic Sound qua MCP.

## UI
- Teammate làm sau. Hiện chỉ có `DebugOverlay` để test, logic phát event qua `GameEvents`.
