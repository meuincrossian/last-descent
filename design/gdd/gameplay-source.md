# Last Descent — Gameplay (bản gốc từ Gameplay.docx)

> Chuyển nguyên văn từ Gameplay.docx. Hình minh họa nằm trong file .docx gốc.

	•	thể loại game: roguelike - co-op - dungeon raiders - lower defense

	•	style: dark fantasy

	•	game pixel art 2D (Top - down)

	•	gameplay: (3 màn: easy - medium - hard + 1 boss)

	•	2 thằng spawn ở lobby. sẽ có hành lang và có đường nối. 2 nhân vật không có gì trong tay. trong sảnh có kệ chứa đồ công và giáp.
	•	round 1: cả 2 cùng công những quái dễ => đánh lừa người chơi. hầm có biến động bất ngờ (rung chuyển).
	•	sau khi đi qua cửa ở đầu round 2, người chơi đi trước sẽ có vai trò công (đi tiếp / có đồ khỏe hơn khi tấn công xa và gần). cửa đóng lại tách đôi 2 thằng. sẽ có 2 rương (bên trong vũ khí công / thủ khác nhau) rơi xuống.
	•	công sẽ công phòng 2 và thủ sẽ thủ cái hành lang thay vì thủ phòng (thủ sẽ thủ ở hành lang giữa 1 và 2). 

#Giải thích: khi attacker đánh nhau với quái được spawn từ trụ trong các phòng, trụ sẽ dừng trong một khoảng thời gian nhất định. sau đó, attacker sẽ sang phòng khác để công thì tại hành lang của phòng vừa chiến thắng với phòng mới, defender sẽ đứng ở hành lang giữa 2 phòng để thủ quái được tiếp tục spawn từ trụ của căn phòng vừa chiến thắng để attacker tấn công tiếp.

	•	round 3 (sau khi dọn xong tất cả quái), thủ sẽ được mở tất cả các cổng để gặp công. hai người đi chung đến hành lang nghỉ và vào trader room để mua đồ trước khi đánh round 4.
	•	round 4 là phòng boss, trong đó có 4 trụ tạo thành hình vuông để tạo giáp cho boss (mỗi 1 trụ sẽ tạo thành 1/4 giáp ảo của boss) và spawn quái nhỏ. công sẽ trực tiếp đánh boss, thủ có nhiệm vụ đi phá trụ và đặt bẫy chặn quái được spawn từ trụ. thủ vẫn có đồ để chủ động chiến đấu (được mua hoặc trade từ attacker ở phòng trader room). 2 thằng không có thời gian chờ nên sẽ vừa đánh vừa đặt bẫy.
	•	phòng đó sẽ có sẵn boss. 2 thằng cùng đánh boss trước. trong quá trình chơi, sau 10s đầu có vài quái nhỏ đến từ các trụ => th đặt bẫy sẽ nhận ra và đi đặt bẫy ở các trụ đó. sau 30s sẽ spawn nhiều quái hơn và thêm giáp cho boss.
	•	đánh boss xong thì thắng.


	•	cốt truyện:
Từ một biến cố bí ẩn, những cánh cổng hầm ngục bắt đầu xuất hiện rải rác khắp thế giới. Bên trong chúng là những sinh vật kỳ dị, kho báu và nguồn tài nguyên quý giá.
Theo thời gian, nền kinh tế của thế giới dần phụ thuộc vào những vật phẩm thu được từ hầm ngục. Những người mạo hiểm tiến vào đó được gọi là Dungeon Raiders.
Hai nhân vật chính là những nhà thám hiểm nhận nhiệm vụ khám phá các hầm ngục để kiếm tiền, thu thập trang bị và tìm kiếm những vật phẩm quý hiếm.
Tuy nhiên, trong một lần thám hiểm, họ gặp phải một hiện tượng chưa từng được ghi nhận: Hầm ngục biến đổi.

	•	rương của 2 thằng:
	•	defense: bẫy gai, bẫy rìu, bẫy làm chậm,...
	•	attack: kiếm, súng, cung, bom, giáp,...
	•	notes: 
	•	2 nvat ban đầu sẽ có một vũ khí cận chiến trước
	•	2 rương không chỉ cho trang bị ngẫu nhiên. nên khóa role trong suốt quá trình chơi để tạo sự khác biệt
	•	2 ng chơi đều sẽ có MỘT vật phẩm hồi phục ngay từ đầu game - bình máu (được mua thêm trong trader room, nhưng trên người không có bình khác). Luôn chỉ được cầm 1 bình máu trên người.

	•	role người chơi:

	•	defender: (trap specialist)
	•	đặt bẫy / công trình
	•	nâng cấp bẫy
	•	quản lý tài nguyên và phòng  thủ
	•	ngăn quái vật phá vỡ căn phòng vừa chiếm
	•	hỗ trợ làm chậm boss  / tấn công + phòng thủ map cuối

	•	attacker:
	•	sử dụng vũ khí chiến đấu
	•	tiêu diệt quái vật
	•	thu thập tiền và vật phẩm
	•	khám phá các phòng mới 
	•	đối đầu trực tiếp với boss

	•	map: 
	•	6 phòng tất cả: 4 phòng chính + 1 lobby + 1 giao dịch
	•	giữa các phòng có 1 trụ (trừ phòng boss) => spawn quái

	•	cơ chế sinh tồn (các vấn đề có thể xảy ra khi chơi game):

	•	một trong hai nhân vật chết thì nhân vật kia cũng chết theo 
	•	màn cuối 1 thằng bị thương / chết có thể đc cứu bởi thằng còn lại. cứu trong 5s. thằng cứu bị đánh như bth. đứng tank 5s và chỉ được cứu th còn lại. 
	•	mỗi lần thằng chết được gọi lại trừ tỉ lệ 20% máu tối đa của thằng được cứu.

Từ một biến cố bí ẩn, những cánh cổng hầm ngục bắt đầu xuất hiện rải rác khắp thế giới. Không ai biết chính xác chúng đến từ đâu. Có người tin rằng chúng là di tích còn sót lại của một nền văn minh cổ đại. Có người cho rằng chúng được tạo ra bởi những thực thể vượt ngoài hiểu biết của con người. Một số học giả lại tin rằng các hầm ngục vốn là những hệ thống phong ấn được tạo ra để giam giữ một thứ gì đó.
Dù nguồn gốc thực sự vẫn chưa được xác định, một điều chắc chắn là bên trong những cánh cổng ấy tồn tại những sinh vật kỳ dị, kho báu và nguồn tài nguyên vô cùng quý giá.
Theo thời gian, nền kinh tế của thế giới dần phụ thuộc vào những vật phẩm thu được từ hầm ngục. Những người mạo hiểm tiến vào đó được gọi là Dungeon Raiders. Họ khám phá những căn phòng chưa được khai phá, tiêu diệt quái vật, thu thập tài nguyên và mang những món đồ quý hiếm trở về.
Trong số đó có hai người bạn thân là Knight và Engineer đã đồng hành cùng nhau qua nhiều chuyến thám hiểm. Một người có khả năng chiến đấu và ứng biến tốt, người còn lại có đầu óc chiến thuật, giỏi tận dụng tài nguyên và bố trí bẫy để kiểm soát chiến trường.
Họ đã cùng nhau vượt qua nhiều hầm ngục nguy hiểm. Đối với cả hai, một chuyến đi chỉ là một nhiệm vụ kiếm tiền và tìm kiếm những món đồ giá trị.
Cho đến chuyến thám hiểm lần này.
Hai người nhận được một nhiệm vụ khám phá một hầm ngục mới xuất hiện. Như những chuyến đi trước, mục tiêu của họ khá đơn giản: tiến sâu vào bên trong, tiêu diệt quái vật, thu thập vật phẩm và tìm kiếm kho báu.
Khi bước qua cánh cổng, cả hai xuất hiện tại một căn phòng trống rỗng của hầm ngục. Trước mắt họ là chiếc kệ chứa những trang bị dành cho chiến đấu và phòng thủ.
Không có dấu hiệu nào cho thấy nơi này khác biệt so với những hầm ngục mà họ từng khám phá.
Hai người bắt đầu tiến vào căn phòng đầu tiên. Những sinh vật xuất hiện không quá nguy hiểm, khiến cả hai có thể phối hợp chiến đấu tương đối dễ dàng.
Tuy nhiên, khi họ dọn dẹp xong căn phòng, mặt đất bất ngờ rung chuyển. Đây không giống một hiện tượng sụp đổ thông thường. Chính hầm ngục dường như đang tự thay đổi cấu trúc bên trong.
Hai người nhận ra rằng nơi này có điều gì đó bất thường, nhưng họ không có nhiều thời gian để tìm hiểu. Cánh cửa phía trước đã mở ra, buộc họ phải tiếp tục tiến sâu hơn.  
Nhưng khi Knight bước qua cánh cửa đầu căn phòng thứ ba một biến cố khác xảy ra.
Cánh cửa đóng sầm lại, ngăn cách hai người. Những lối đi phía sau biến mất, và cấu trúc hầm ngục thay đổi hoàn toàn.
Lần đầu tiên trong những chuyến thám hiểm của mình, hai người bạn bị chia cắt bởi chính hầm ngục mà họ đang khám phá.
Sau sự cố, hầm ngục dường như đã phân chia nhiệm vụ của hai người.
Knight được dẫn sâu hơn vào bên trong, nhận được những trang bị chiến đấu mạnh hơn, phù hợp với việc tiêu diệt quái vật và đối đầu trực tiếp với những mối nguy hiểm phía trước.
Còn Engineer bị giữ lại tại khu vực hành lang giữa căn phòng đầu tiên và căn phòng tiếp theo. Tại đây, Engineer tìm thấy những trang bị và công cụ phòng thủ, có thể sử dụng để bố trí bẫy và kiểm soát những đợt quái vật xuất hiện.
Hai chiếc rương chứa những trang bị khác nhau xuất hiện, một dành cho hướng tấn công và một dành cho hướng phòng thủ.
Dù không hiểu tại sao hầm ngục lại sắp đặt mọi thứ như vậy, cả hai buộc phải tiếp tục nhiệm vụ của mình. Họ biết rằng nếu muốn gặp lại nhau, cách duy nhất là tiến sâu hơn và tìm cách vượt qua những căn phòng phía trước.
Knight tiến vào căn phòng thứ hai. Những quái vật tại đây nguy hiểm hơn trước, đòi hỏi khả năng sử dụng vũ khí và phản ứng nhanh để sống sót.
Trong khi đó, Engineer không trực tiếp tiến vào căn phòng này. Thay vào đó, anh phải giữ vững hành lang nối giữa hai khu vực.
Những trụ nằm giữa các phòng tiếp tục tạo ra quái vật, khiến hành lang trở thành một điểm phòng thủ quan trọng. Engineer phải sử dụng bẫy, công trình và tài nguyên hợp lý để ngăn quái vật tràn qua, đồng thời bảo vệ khu vực vừa được chiếm giữ.
Dù không thể nhìn thấy nhau, hai người vẫn đang hỗ trợ cho cùng một mục tiêu: mở đường để có thể đoàn tụ.
Knight tập trung tiêu diệt quái vật, thu thập tiền và vật phẩm để tiến sâu hơn. Engineer quản lý tài nguyên, nâng cấp và bố trí bẫy, đảm bảo những đợt quái vật không phá vỡ tuyến phòng thủ.
Cả hai đều hiểu rằng chỉ cần một người thất bại, người còn lại cũng sẽ phải đối mặt với hậu quả.

Những biến động của hầm ngục ngày càng nghiêm trọng. Quái vật trở nên mạnh hơn, số lượng nhiều hơn và các hành lang cũng không còn ổn định.
Knight tiếp tục khám phá những căn phòng mới, đối đầu với những sinh vật nguy hiểm hơn. Engineer phải duy trì phòng tuyến và tận dụng mọi nguồn lực còn lại để ngăn quái vật tràn qua.
Sau khi tất cả quái vật trong khu vực được tiêu diệt, sự biến đổi của hầm ngục tạm thời dừng lại.
Các cánh cổng được mở ra,Engineer cuối cũng có thể gặp lại Knight.
Sau một khoảng thời gian dài bị chia cắt, hai người bạn cuối cùng đã đoàn tụ.
Cả hai cùng tiến đến hành lang tiếp theo và tìm thấy căn phòng giao dịch của hầm ngục.
Tại đây, họ gặp một  thương nhân và sử dụng số tiền, tài nguyên thu thập được để mua thêm trang bị trước khi tiến vào khu vực cuối cùng.
Dù đã đoàn tụ, cả hai đều nhận ra rằng sự biến đổi của hầm ngục không phải một tai nạn thông thường. Cấu trúc nơi này dường như đã chủ động chia cắt họ, thử thách từng người theo một cách khác nhau.
Phía trước chỉ còn một cánh cửa dẫn đến căn phòng cuối cùng.
Họ quyết định không tiếp tục suy đoán nữa. Muốn tìm ra câu trả lời, họ phải tiến vào bên trong.
Cánh cửa mở ra một căn phòng rộng lớn. Ở trung tâm là một sinh vật khổng lồ đang chờ sẵn.
Đó là Guardian – kẻ bảo vệ hầm ngục.
Xung quanh căn phòng có bốn trụ được sắp xếp thành hình vuông. Chúng phát ra năng lượng kỳ lạ, tạo thành một lớp giáp bao quanh Guardian. Đồng thời, từ những trụ này, các sinh vật nhỏ liên tục được sinh ra.
Hai người không có thời gian để chờ đợi. Họ lập tức bước vào trận chiến.
Ban đầu, cả hai tập trung tấn công Guardian. Knight trực tiếp đối đầu với Boss, sử dụng vũ khí để gây sát thương. Engineer cũng tham gia chiến đấu bằng vũ khí cận chiến của mình, đồng thời quan sát cách các trụ hoạt động.
Sau 10 giây đầu tiên, một số quái vật nhỏ bắt đầu xuất hiện từ các trụ.
Engineer nhanh chóng nhận ra nguồn gốc của chúng. Nếu không xử lý những trụ này, số lượng quái vật sẽ liên tục tăng và gây khó khăn cho cả hai.
Engineer bắt đầu di chuyển quanh chiến trường, đặt bẫy tại những vị trí thích hợp để ngăn chặn các đợt quái vật được sinh ra từ trụ. Trong khi đó, Knight tiếp tục gây sát thương lên Guardian.
Sau 30 giây, tình hình trở nên nguy hiểm hơn.
Số lượng quái vật được sinh ra tăng lên. Đồng thời, Guardian nhận thêm giáp năng lượng từ các trụ. Mỗi trụ còn hoạt động sẽ tạo ra một phần giáp ảo tương ứng trên cơ thể Guardian.
Engineer nhận ra rằng việc chỉ đặt bẫy để ngăn quái vật là chưa đủ. Họ phải trực tiếp phá hủy các trụ để loại bỏ nguồn sinh quái và làm suy yếu lớp giáp của Guardian.
Mỗi khi một trụ bị phá hủy, phần giáp tương ứng trên Guardian biến mất và trụ đó không còn sinh ra quái vật nữa.
Knight tiếp tục tập trung vào Guardian, tận dụng những khoảng thời gian Boss suy yếu để gây sát thương. Engineer vừa chiến đấu, vừa đặt bẫy và phá hủy những trụ còn lại.
Hai người phải phối hợp liên tục. Không ai có thể chỉ đứng chờ người còn lại hoàn thành nhiệm vụ.
Khi các trụ lần lượt bị phá hủy, Guardian mất dần lớp giáp bảo vệ. Nguồn sinh quái cũng giảm đi, giúp hai người có thêm cơ hội tập trung vào mục tiêu chính.
Dù vậy, trận chiến vẫn vô cùng nguy hiểm. Chỉ cần một người gục ngã, người còn lại cũng có thể mất đi cơ hội sống sót.
Đó là cơ hội cuối cùng để hai người không phải bỏ lại nhau trong căn phòng này.
Cuối cùng, khi lớp giáp của Guardian bị phá vỡ và những mối nguy hiểm xung quanh được kiểm soát, hai người phối hợp dồn toàn bộ sức lực vào đòn tấn công cuối cùng.
Guardian gục xuống.
Căn phòng dần trở nên yên tĩnh. Những trụ còn lại ngừng phát sáng, năng lượng bao phủ căn phòng biến mất. Lần đầu tiên kể từ khi bước vào hầm ngục, cả hai không còn phải chiến đấu để bảo vệ mạng sống của mình.
Họ đã chiến thắng.
Sau khi Guardian bị đánh bại, hầm ngục ngừng biến đổi. Những hành lang trở lại trạng thái ổn định và cánh cổng dẫn ra thế giới bên ngoài mở ra.
Hai người bạn cùng nhau bước ra khỏi hầm ngục, mang theo những vật phẩm và kho báu thu thập được trong chuyến thám hiểm.
Họ đã hoàn thành nhiệm vụ, sống sót qua một hầm ngục chưa từng được ghi nhận và đánh bại kẻ bảo vệ nơi này.
Đối với thế giới bên ngoài, đó chỉ là một chuyến thám hiểm thành công khác của hai Dungeon Raiders.
Nhưng đối với họ, chuyến đi này đã thay đổi cách họ nhìn nhận về những cánh cổng hầm ngục.
Chúng không đơn thuần là những nơi chứa kho báu và quái vật. Có lẽ chúng còn ẩn giấu một bí mật lớn hơn nhiều so với những gì con người từng tưởng tượng.
Dù chưa thể tìm ra toàn bộ câu trả lời, cả hai vẫn quyết định tiếp tục đồng hành cùng nhau.
Bởi vì sau tất cả, điều quan trọng nhất không phải là họ đã tìm được bao nhiêu kho báu, mà là cả hai đã cùng nhau trở về.
BỔ SUNG GAMEPLAY – HỆ THỐNG BỐN MẢNH ẤN THẠCH (BẢN ĐỘC LẬP ĐÃ SỬA LỖI)
Mục đích tài liệu: Đây là tài liệu bổ sung tách riêng hoàn toàn khỏi file Gameplay gốc để tiện quản lý và chuyển giao cho đội ngũ thiết kế/lập trình. Tài liệu bao gồm toàn văn nội dung Hệ thống Bốn Mảnh Ấn Thạch kèm đầy đủ hình ảnh minh họa theo bản đã duyệt mới nhất.
NỘI DUNG BỔ SUNG GAMEPLAY HOÀN CHỈNH – HỆ THỐNG BỐN MẢNH ẤN THẠCH
LƯU Ý: Đây là phần bổ sung độc lập, không thay thế hay viết lại luật chơi gốc. Giữ nguyên map 6 phòng, prototype, bố cục phòng, tuyến đường, cơ chế chiến đấu, phân vai Attacker/Defender từ đầu Round 2, cơ chế hồi sinh tại phòng Boss và điều kiện thắng/thua gốc.
1. Ý tưởng tổng thể: Hành trình tìm lại Cổ Ấn
Trong hành trình vượt qua hầm ngục, hai người chơi thu thập bốn Mảnh Ấn Thạch cổ. Bốn mảnh mang ngoại hình, chất liệu và màu sắc đa dạng nhưng đều là bộ phận của cùng một cổ vật phong ấn hầm ngục. Người nhặt: Mảnh 1 và Mảnh 4 ai nhặt cũng được; Mảnh 2 do Defender nhặt; Mảnh 3 do Attacker nhặt.
	•	Mảnh 1 (Ember): Thu thập tự động tại phòng 1 – Easy (Round 1), sau khi cả hai cùng clear phòng; ai nhặt cũng được
	•	Mảnh 2 (Arcane): Defender nhặt, tại hành lang giữa phòng 2 (Medium) và phòng 3. Sau khi Defender thủ xong quái spawn từ trụ của phòng Medium, mảnh xuất hiện và được thu thập ngay.
	•	Mảnh 3 (Crimson): Attacker nhặt, ngay sau khi Attacker công xong phòng Hard (phòng 3, Round 3); khi đó toàn bộ cổng mở để hai người gặp nhau.
	•	Mảnh 4 (Abyss): Do Boss Guardian canh giữ (round 4), ai nhặt cũng được. Không có vật phẩm thứ năm hay lõi riêng biệt.
Khi ghép đủ bốn mảnh, chúng hợp nhất thành Cổ Ấn hoàn chỉnh hoành tráng và uy quyền. Cổ Ấn kích hoạt bệ phong ấn cuối màn để trao cổ vật gợi mở cốt truyện, đồng thời chiếu bản đồ và cánh cổng cổ dẫn đến khu vực chưa được khám phá cho chương tiếp theo.
2. Phân bố bốn mảnh trong tiến trình
Khu vực / Giai đoạn
Vật phẩm / Sự kiện
Minh họa Ấn Thạch
Vai trò & Điều kiện kích hoạt
Phòng 1 (Easy)
Mảnh Ấn Thạch 1 (Shard I: Ember)

Xuất hiện ngay sau khi cả hai người chơi cùng clear xong phòng Easy (độc lập với biến động chia role đầu Round 2). Ai nhặt cũng được. Bắt đầu tiến trình thu thập (1/4).
Hành lang 2–3 (chặn quái từ trụ phòng Medium)
Mảnh Ấn Thạch 2 (Shard II: Arcane)

Defender nhặt. Defender hoàn thành đợt phòng thủ vốn có ở hành lang 2–3 (chặn quái từ trụ của phòng Medium) trong khi Attacker công phòng 3. Trụ phát sáng nhả Mảnh 2 (2/4).
Phòng 3 (Hard)
Mảnh Ấn Thạch 3 (Shard III: Crimson)

Attacker nhặt. Attacker công xong phòng Hard (dọn sạch quái), Mảnh 3 xuất hiện (3/4), toàn bộ cổng mở để hai người đoàn tụ.
Trader Room
Mua sắm / Chuẩn bị
—
Giữ nguyên chức năng giao dịch và chuẩn bị trang bị; không có Mảnh Ấn Thạch.
Trước cửa phòng Boss (Hành lang nghỉ)
Ba mảnh cộng hưởng
—
Bắt buộc đủ 3 mảnh mới vào được phòng Boss: kích hoạt cơ chế cộng hưởng mở khóa cánh cửa phòng Boss (không cần thêm phòng mới); chưa tạo thành Cổ Ấn hoàn chỉnh.
Phòng 4 (Boss – Guardian)
Mảnh Ấn Thạch 4 (Shard IV: Abyss)

Mảnh cuối cùng nhận được ngay sau khi Boss Guardian bị đánh bại (4/4). Ai nhặt cũng được.
Sau Boss
Ghép Cổ Ấn hoàn chỉnh
—
Tự động hợp nhất 4 mảnh thành Cổ Ấn hoàn chỉnh (xem minh họa ở Mục 7), mở bệ phong ấn chứa cổ vật gợi mở và chiếu bản đồ/cánh cổng Chương tiếp theo.
3. Cơ chế xuất hiện và thu thập (Chống Soft-lock)
	•	Giai đoạn Easy (Mảnh 1): Cả hai người chơi cùng tiêu diệt hết quái phòng 1 (ROUND 1); Mảnh 1 lập tức xuất hiện và tự động nhập vào kho chung. Việc rung chuyển biến đổi hầm ngục và chia vai ở đầu Round 2 diễn ra độc lập ngay sau đó theo đúng luật gốc.
	•	Giai đoạn Medium & Hard (Mảnh 2 & Mảnh 3): Attacker công phòng mới; Defender đứng thủ ở hành lang giữa hai phòng (không thủ trong phòng), chặn quái do trụ spawn của phòng vừa dọn tạo ra. Mảnh 2: khi Defender hoàn thành đợt quái phòng thủ vốn có của trụ phòng Medium, trụ phát sáng và làm lộ ra Mảnh 2 cho Defender nhặt. Mảnh 3: khi Attacker công xong phòng Hard, Mảnh 3 xuất hiện cho Attacker nhặt và toàn bộ cổng mở để hai người gặp nhau.
	•	Thu thập tự động (Auto-collect): Mảnh bật ra với hiệu ứng phát sáng nổi bật trong khoảng 1 giây rồi tự động hút thẳng về nhân vật được chỉ định nhặt (Mảnh 1 và Mảnh 4: ai nhặt cũng được) và ghi nhận vào kho chung của cả đội. Cơ chế này không yêu cầu nút bấm phụ, không bắt Attacker quay lại phòng cũ và đảm bảo tuyệt đối không xảy ra lỗi bỏ sót mảnh gây kẹt cổng Boss (soft-lock).
	•	Tiến độ chung: HUD cập nhật tiến độ chung 1/4, 2/4, 3/4, 4/4. Mảnh luôn được tính vào kho chung của đội; vai nhặt chỉ khác nhau ở Mảnh 2 (Defender) và Mảnh 3 (Attacker).
4. Vệt sáng dẫn đường – Dấu Sáng Ấn Thạch
	•	Thiết kế trực quan: Khi mảnh được thu thập, một đường thẳng ánh sáng mảnh chạy sát mặt sàn đá (kèm các ký tự cổ ngữ phát sáng nhẹ và hạt ánh sáng liti) hiện ra, chỉ thẳng từ vị trí trụ spawn về hướng lối đi/cánh cổng cần tiến tới tiếp theo.
	•	Chỉ dẫn cố định trên sàn: Đường sáng là tín hiệu định hướng tĩnh trên mặt đất, không phải hiệu ứng đuôi sáng chạy bám theo sau lưng nhân vật, đảm bảo tầm nhìn chiến đấu luôn sạch sẽ và phù hợp không khí Dark Fantasy.
	•	Đồng bộ trạng thái khóa cửa: Trong lúc cửa chia cắt hai người vẫn đang khóa (từ đầu Round 2 đến khi dọn sạch quái ở Round 3), đường sáng chỉ hướng tới mục tiêu/hành lang tiếp theo đúng tuyến di chuyển của vai đó, tránh gây hiểu nhầm rằng cửa gặp đồng đội đã mở. Khi toàn bộ cổng mở ở cuối Round 3, đường sáng dẫn hai người vào Trader Room và hội tụ trước cửa phòng Boss.

Hình minh họa: Chi tiết đường vệt sáng cổ ngữ chạy thẳng dọc mặt sàn hầm ngục dẫn hướng tiến lên.
5. Điểm cộng hưởng trước cửa phòng Boss
Khi hai người chơi rời Trader Room và tiến đến hành lang nghỉ ngay trước cánh cửa phòng Boss với đủ ba Mảnh Ấn Thạch đầu tiên, ba mảnh tự động cộng hưởng với các dấu khắc cổ trên cổng. Ba luồng sáng hội tụ mở khóa cánh cửa dẫn vào phòng Boss Guardian. Nếu chưa đủ ba mảnh, cửa phòng Boss không mở. Đây là bước mở đường đến mảnh cuối, chưa tạo thành Cổ Ấn hoàn chỉnh.
6. Boss Guardian và Mảnh Ấn Thạch thứ tư
Trận chiến với Guardian giữ nguyên toàn bộ cơ chế gốc (4 trụ tạo giáp ảo và spawn quái ở các mốc 10s, 30s). Khi Guardian bị đánh bại, Mảnh Ấn Thạch 4 (Abyss) xuất hiện nổi bật tại vị trí Boss gục xuống và tự động nhập vào bộ sưu tập chung của đội sau một hiệu ứng ngắn. Mảnh thứ tư là phần thưởng kết nối cốt truyện sau chiến thắng, không làm thay đổi điều kiện thắng Boss.
7. Ghép đủ bốn mảnh: Mở bệ phong ấn & Gợi mở Chương tiếp theo
1. Khoảnh khắc hợp nhất tự động: Ngay khi diệt xong Boss và nhận Mảnh 4, bốn Mảnh Ấn Thạch trong bộ sưu tập cùng phát sáng, tự động bay lên trung tâm phòng Boss và liên kết vào nhau tạo thành Cổ Ấn hoàn chỉnh (The Ancient Seal) như hình minh họa bên dưới (không yêu cầu kéo thả thủ công).

Hình minh họa: Cổ Ấn Hoàn Chỉnh (The Ancient Seal) sau khi 4 Mảnh Ấn Thạch tự bay lên liên kết vào nhau khi diệt xong Boss.
2. Mở bệ phong ấn chứa cổ vật gợi mở: Năng lượng của Cổ Ấn tách mở bệ đá phong ấn cổ trong phòng Boss, trao phần thưởng màn chơi kèm cổ vật dẫn đường / chìa khóa di tích mang ý nghĩa mở hướng phát triển cho các chương tiếp theo (không chỉ dừng ở một rương vàng đơn thuần).
3. Chiếu bản đồ & Cánh cổng Chương mới: Cổ Ấn chiếu luồng sáng lên bức tường đá phía sau, hé lộ bản đồ vùng đất chưa được khám phá cùng cánh cổng phong ấn thứ hai đang chờ phía xa, kết thúc bằng thông điệp: “The seal is restored. The next gate awaits.”
8. HUD, Hiệu ứng và Phản hồi âm thanh
	•	HUD thu thập: Hiển thị tiến độ chung 0/4, 1/4, 2/4, 3/4 và 4/4. Khi nhận mảnh, biểu tượng tương ứng sáng lên kèm thông báo ngắn tự biến mất. Hiển thị trạng thái “Ấn Thạch cộng hưởng” trước cửa Boss và “Cổ Ấn hoàn chỉnh” sau khi hạ Boss.
	•	Âm thanh & Hiệu ứng: Trụ phát sáng kèm tiếng tinh thể ngân nhẹ khi mảnh lộ diện; âm xác nhận ngắn khi mảnh tự hút vào HUD; đường sáng cổ ngữ chạy thẳng sát sàn; âm trầm cộng hưởng khi mở cửa Boss; hiệu ứng hội tụ và bùng sáng mạnh khi ghép thành Cổ Ấn hoàn chỉnh.
9. Tóm tắt luồng gameplay bổ sung
1. Easy: Hai người cùng clear phòng Easy → Mảnh 1 xuất hiện và tự thu thập (1/4). Đường sáng chỉ về phía trước.
2. Medium: Cửa đầu Round 2 chia vai. Attacker công phòng 2; Defender thủ ở hành lang 1–2 (chặn quái từ trụ phòng 1). Attacker sang phòng 3; Defender thủ ở hành lang 2–3 (chặn quái từ trụ phòng 2) → xong đợt thủ, Mảnh 2 xuất hiện, Defender nhặt (2/4).
3. Hard: Attacker công xong phòng 3 và dọn sạch quái → Mảnh 3 xuất hiện, Attacker nhặt (3/4), toàn bộ cổng mở để hai người gặp nhau.
4. Trader Room: Mua sắm/chuẩn bị trang bị như gốc; không có mảnh.
5. Trước cửa Boss: Ba mảnh cộng hưởng mở khóa cánh cổng vào phòng Boss.
6. Boss & Kết thúc: Hạ Guardian theo cơ chế gốc → nhận Mảnh 4 (4/4) → 4 mảnh tự bay lên liên kết thành Cổ Ấn hoàn chỉnh, mở bệ cổ vật gợi mở và chiếu bản đồ/cánh cổng Chương tiếp theo.
10. Những nguyên tắc gốc bắt buộc giữ nguyên
	•	Không sửa hoặc thiết kế lại map 6 phòng, prototype, bố cục phòng, vị trí cửa, trụ spawn hay tuyến đường hiện có.
	•	Không thay đổi thứ tự tiến trình và các khu vực hiện tại; không tự ý thêm phòng mới. Điều kiện bổ sung duy nhất: phải thu đủ 3 mảnh mới vào được phòng Boss.
	•	Không thay đổi cách xác định Attacker/Defender và khóa vai trong suốt quá trình chơi.
	•	Không tự thêm đợt quái, thời gian chờ hay điều kiện clear mới ngoài luật gốc; chỉ gắn sự kiện xuất hiện mảnh vào mốc hoàn thành vốn có.
	•	Không yêu cầu Attacker quay lại phòng cũ; mảnh luôn tính vào kho chung của đội, chỉ khác người nhặt theo vai (Mảnh 2: Defender, Mảnh 3: Attacker).
	•	Giữ nguyên quy tắc 1 người chết thì cả 2 cùng thất bại ở các phòng thường, và giữ nguyên cơ chế hồi sinh 5 giây (đứng tank, trừ 20% HP tối đa người được cứu) tại phòng Boss.
	•	Không thay đổi điều kiện chiến thắng Boss; không bắt buộc triển khai màn chơi Chương 2 ngay trong prototype hiện tại.















