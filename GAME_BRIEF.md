# GAME DESIGN & TECHNICAL BRIEF: TRAIN SIMULATOR (SURVIVAL CO-OP)

## 1. TỔNG QUAN DỰ ÁN & KIẾN TRÚC KỸ THUẬT
- **Engine & Pipeline:** Unity 2022.3.62f3 LTS, Universal Render Pipeline (URP), DirectX 11.
- **Thể loại:** Sinh tồn góc nhìn thứ nhất (First-Person Survival), Khai thác & Chế tạo trên tàu hỏa (Mobile Base), Phòng thủ ban đêm (Wave Defense), Đánh trùm cuối (Boss Rush). Hỗ trợ 1-10 người chơi (giai đoạn Prototype Stage 1-3 xây dựng lõi Single-player chuẩn kiến trúc tách biệt Input/Logic để dễ mở rộng Netcode về sau).
- **Bối cảnh & Cốt truyện nền:** Đại dịch tinh thể ký sinh đỏ (*Huyết Thạch*) biến sinh vật thành quái vật dị dạng nhiều tay. Người chơi điều khiển chuyến tàu bọc thép cuối cùng chở lõi năng lượng vượt qua Vùng Chết trong 5 ngày để tới thành trì nhân loại.
- **Quy tắc kỹ thuật bắt buộc (Strict Rules):**
  1. **Shader:** 100% Material mới tạo qua code/MCP bắt buộc dùng `"Universal Render Pipeline/Lit"`. Cấm dùng `"Standard"`.
  2. **Physics & Collision:** Mọi sàn toa tàu, vách tàu, địa hình, cây cối, mỏ quặng bắt buộc có Collider (`BoxCollider` / `MeshCollider`) và gán đúng Layer (`Default`, `TrainFloor`, `Resource`, `Enemy`, `Interactable`).
  3. **Kiến trúc dữ liệu:** Tách toàn bộ thông số cân bằng game ra `ScriptableObject` lưu tại `Assets/_Project/ScriptableObjects/`.
  4. **Cấu trúc thư mục chuẩn:**
     - `Assets/_Project/Scripts/Core` (GameManager, TimeManager, EventBus)
     - `Assets/_Project/Scripts/Train` (TrainController, TrainStats, Furnace, Workbench, BarricadeSlot)
     - `Assets/_Project/Scripts/Player` (FirstPersonController, PlayerStats, Inventory, InteractionSystem, Combat)
     - `Assets/_Project/Scripts/World` (TrackGenerator, StopNode, ResourceNode, MapTable)
     - `Assets/_Project/Scripts/AI` (EnemyAI, BloodMoonSpawner, BossController)
     - `Assets/_Project/Scripts/UI` (HUDController, CraftingUI, MapUI)
     - `Assets/_Project/Prefabs`, `Assets/_Project/ScriptableObjects`, `Assets/_Project/Materials`, `Assets/_Project/Scenes`.
  5. **Kiểm tra lỗi:** Sau mỗi lần tạo/sửa Script C#, bắt buộc chạy tool `read_console` để đảm bảo 0 Compile Errors trước khi chuyển bước.

---

## 2. HỆ THỐNG THỜI GIAN & NHỊP ĐỘ TRẬN ĐẤU
- **Tỷ lệ thời gian thực:** Tổng hành trình tới Boss = **5 ngày trong game = 30 phút ngoài đời thực** (nếu tàu chạy liên tục không dừng).
  - **1 ngày trong game = 6 phút thực tế (360 giây).**
  - **Ban ngày (06:00 - 18:00):** 4 phút thực tế (240 giây) — Ánh sáng sương mù u ám, tầm nhìn trung bình, quái vật thưa thớt ở các khu bỏ hoang.
  - **Ban đêm / Trăng Máu (18:00 - 06:00):** 2 phút thực tế (120 giây) — Trời chuyển đỏ sẫm (Blood Moon), quái vật dị dạng xuất hiện theo đợt tấn công tàu.
- **Tạm dừng hành trình:** Khi người chơi kéo cần phanh dừng tàu để khai thác tài nguyên hoặc khám phá sự kiện, bộ đếm quãng đường tới Boss tạm dừng, nhưng **đồng hồ Ngày/Đêm vẫn tiếp tục chạy** (buộc người chơi phải tính toán thời gian quay lại tàu trước khi trời tối).

---

## 3. THÔNG SỐ TÀU HỎA & VẬN HÀNH (TRAIN SYSTEMS)
Đoàn tàu là căn cứ di động gồm 3 phần nối liền: **Đầu máy (Locomotive)**, **Toa Chế tạo & Lò rèn (Workshop Car)**, và **Toa Kho & Phòng thủ (Cargo/Defense Car)**.

### 3.1. Chỉ số sống còn của Tàu (`TrainStats`)
1. **Nhiên liệu (Fuel: 0 - 100):**
   - Nạp bằng Gỗ (Wood: +5), Than đá (Coal: +15), Tinh thể năng lượng xanh (Blue Crystal: +35).
   - Tiêu hao: 0.5 đơn vị/giây khi tàu chạy; 0.05 đơn vị/giây ở chế độ chờ (Idle). Hết nhiên liệu tàu tự dừng.
2. **Áp suất lò hơi (Pressure: 0 - 100):**
   - Tăng khi đốt nhiên liệu và đóng van xả. Áp suất càng cao (vùng tối ưu 60-85), tốc độ tàu càng nhanh.
   - Nếu vượt ngưỡng 95 trong 10 giây mà không kéo cần xả áp -> nổ ống hơi, mất 20 Độ bền tàu.
3. **Độ bền thân tàu (Durability: 0 - 1000):**
   - Giảm khi bị quái vật tấn công vào ban đêm hoặc va chạm chướng ngại vật trên đường ray.
   - Sửa chữa bằng **Búa (Hammer) + Gỗ/Sắt**. Về 0 = Thua cuộc (Game Over).

### 3.2. Các trạm tương tác trên tàu
- **Buồng lái (Locomotive Cabin):**
  - *Cần gạt tốc độ (Throttle Lever):* 3 mức (Dừng / Chạy chậm / Chạy tối đa).
  - *Bàn Bản đồ lộ trình (Route Map Table):* Hiển thị tuyến đường 5 ngày, vị trí hiện tại của tàu, điểm đích Boss (cụm tinh thể đỏ lớn) và các điểm sự kiện sắp tới.
- **Toa Chế tạo (Workshop Car):**
  - *Lò nung (Smelter/Furnace):* Bỏ Quặng sắt + Than -> tạo Thỏi sắt / Sắt lỏng.
  - *Bàn đúc & Chế tạo (Workbench & Anvil):* Đổ sắt vào khuôn đúc vũ khí (Rìu chiến, Kiếm sắt, Đạn súng trường, Đạn Shotgun) và nâng cấp công cụ.
  - *Giá sách Kiến thức (Blueprint Bookshelf):* Đọc các cuốn *Nhật ký công nghệ* nhặt được để mở khóa công thức Tier 2, Tier 3 (Súng trường tự động, Giáp gai toa tàu, Tháp pháo tự động).
- **Hệ thống Phòng thủ Toa tàu (Barricade Slots):**
  - Các ô cửa sổ và lan can dọc toa tàu có thể đóng ván gỗ (tốn 2 Gỗ, 100 HP) hoặc bọc tấm sắt (tốn 2 Sắt, 300 HP) để chặn quái vật leo vào toa.
  - Có thể đặt hàng rào chông gỗ (Wooden Spikes) dưới mặt đất quanh tàu khi dừng đỗ ban đêm.

---

## 4. HỆ THỐNG NHÂN VẬT, SINH TỒN & TRANG BỊ (PLAYER SYSTEMS)
### 4.1. Chỉ số sinh tồn (`PlayerStats`)
- **Máu (Health: 100):** Hồi phục chậm khi Độ đói > 70% và Tinh thần > 50%, hoặc dùng Băng gạc/Thuốc.
- **Thể lực (Stamina: 100):** Tiêu hao khi chạy nhanh (Shift), nhảy (Space), vung rìu/cuốc. Tự hồi khi nghỉ.
- **Độ đói (Hunger: 100):** Giảm dần theo thời gian (100 -> 0 trong 12 phút). Dưới 20% bắt đầu rút Máu và giảm tốc độ di chuyển. Hồi bằng thực phẩm kiếm được ở làng bỏ hoang/trạm an toàn.
- **Tinh thần (Sanity: 100):** Giảm nhanh khi đứng trong bóng tối, ngoài vùng ánh sáng đèn tàu vào ban đêm hoặc khi thấy Trăng Máu. Dưới 30% màn hình xuất hiện ảo giác nhiễu hạt, tiếng thì thầm và giảm độ chính xác khi bắn. Hồi phục khi đứng gần đèn dầu/lò lửa trên tàu.

### 4.2. Thanh công cụ nhanh (Hotbar 4 ô: Phím 1 - 4) & Chuột
- **Phím E:** Tương tác (Mở cửa, kéo cần gạt, nhặt đồ, đọc sách, mở giao diện Lò rèn/Bản đồ).
- **Chuột trái:** Sử dụng công cụ / Tấn công / Bắn súng.
- **Chuột phải:** Ngắm bắn (ADS) hoặc Đỡ đòn (Block) với vũ khí cận chiến.
- **Danh mục vật phẩm cơ bản:**
  1. *Rìu (Axe):* Chặt cây lấy Gỗ + vũ khí cận chiến.
  2. *Cuốc chim (Pickaxe):* Khai thác mỏ Than, Quặng sắt, Tinh thể xanh.
  3. *Búa sửa chữa (Repair Hammer):* Đóng ván gia cố cửa sổ, sửa Độ bền tàu, dựng chông phòng thủ.
  4. *Vũ khí tầm xa (Súng lục / Shotgun 2 nòng / Súng trường):* Tiêu diệt quái vật tầm xa.

---

## 5. THẾ GIỚI, ĐIỂM DỪNG SỰ KIỆN & QUÁI VẬT
### 5.1. Các loại điểm dừng dọc đường ray (Random Encounters)
Trên hành trình 5 ngày, bản đồ sinh ngẫu nhiên 3 loại khu vực cạnh đường ray:
1. **Bãi tài nguyên hoang dã (Resource Clearing):** Nhiều cây thông, mỏ than, mỏ sắt, tinh thể xanh lộ thiên. Rủi ro thấp vào ban ngày.
2. **Làng bỏ hoang & Nhà cao tầng (Abandoned Village / High-Rise):** Chứa rương tiếp tế (Thực phẩm, Thuốc, Phế liệu, Sách kiến thức/Bản vẽ mới) nhưng có sẵn quái vật ẩn nấp bên trong.
3. **Khu tập trung an toàn (Safe Outpost):** Có ánh sáng đèn điện, thương nhân trao đổi tài nguyên lấy đạn dược/khuôn đúc hiếm, miễn nhiễm quái vật tấn công.

### 5.2. Hệ thống Kẻ địch & Trùm cuối
- **Quái vật thường (Crawler / Mutant):** Di chuyển nhanh, tấn công theo bầy vào ban đêm, ưu tiên phá rào chắn cửa sổ để leo lên toa tàu.
- **Trùm cuối Ngày 5 (The Crimson Leviathan):** Xuất hiện tại ga cuối khi đồng hồ đạt mốc 5 ngày (hoặc quãng đường đạt 100%). Boss khổng lồ chặn ngang đường ray với 3 điểm yếu tinh thể đỏ phát sáng trên cơ thể, có đòn đập phá toa tàu và triệu hồi quái nhỏ.

---

## 6. LỘ TRÌNH THỰC THI 3 GIAI ĐOẠN (EXECUTION STAGES)

### STAGE 1: Core Train, Survival & Crafting Prototype (Mục tiêu đầu tiên)
- **Scene:** `Assets/_Project/Scenes/Stage1_TrainPrototype.unity`.
- **Nội dung xây dựng:**
  1. Dựng môi trường rừng u ám (URP Lighting + Fog) với đường ray thẳng dài và 1 đoàn tàu gồm Đầu máy + 1 Toa chế tạo (ghép từ các khối hình học sạch sẽ, có sàn, vách, cửa sổ, đèn chiếu sáng ấm bên trong).
  2. Lập trình `TimeManager` (1 ngày = 6 phút, hỗ trợ phím tắt tua nhanh thời gian `F1` để dễ test) và `TrainController` (cần gạt Chạy/Dừng, tiêu hao Nhiên liệu, hiển thị 3 thanh Nhiên liệu / Áp suất / Độ bền trên HUD góc trên bên trái giống ảnh concept 3).
  3. Lập trình `FirstPersonController` + `PlayerStats` (4 thanh Máu / Thể lực / Độ đói / Tinh thần ở góc dưới bên trái giống ảnh concept 2 & 3) + Hotbar 4 ô ở góc dưới bên phải.
  4. Dựng cạnh đường ray: 5 Cây gỗ, 3 Mỏ than/quặng sắt, 2 Mỏ tinh thể xanh; trên toa tàu đặt Lò nung, Bàn chế tạo và Giá sách công thức. Người chơi có thể dừng tàu -> xuống chặt cây/đào mỏ -> lên tàu nạp nhiên liệu và đúc một cây Rìu/Kiếm mới.
- **Tiêu chí nghiệm thu Stage 1:** Không lỗi Console; người chơi đi lại mượt mà trên toa tàu kể cả khi tàu đang di chuyển; chặt cây, đào mỏ, nạp nhiên liệu và chế tạo hoạt động trơn tru.

### STAGE 2: Procedural Track, Random Stops & Night Wave Defense
- **Nội dung xây dựng:**
  1. Hệ thống sinh đường ray vô tận theo chặng 5 ngày và rải ngẫu nhiên 3 loại điểm dừng (Bãi tài nguyên, Làng bỏ hoang có rương đồ & sách kiến thức, Khu an toàn).
  2. Bàn Bản đồ tương tác trên buồng lái hiển thị tiến độ 5 ngày và cảnh báo điểm dừng phía trước.
  3. Cơ chế Búa sửa chữa: đóng ván gỗ/sắt lên cửa sổ toa tàu và đặt chông gỗ quanh tàu.
  4. Chu kỳ Ngày/Đêm hoàn chỉnh: Khi chuyển sang đêm Trăng Máu, bầu trời đổi sắc đỏ, AI quái vật spawn quanh tàu, tìm đường phá ván chắn cửa sổ để tấn công người chơi; người chơi dùng Rìu/Súng chống trả.
- **Tiêu chí nghiệm thu Stage 2:** Sống sót qua ít nhất 1 chu kỳ Ngày/Đêm hoàn chỉnh với cơ chế dừng tàu khai thác ban ngày và thủ tàu ban đêm.

### STAGE 3: Day 5 Boss Fight, Audio/VFX & Complete Game Loop
- **Nội dung xây dựng:**
  1. Sự kiện Ga cuối Ngày 5: Tàu tự động phanh trước chướng ngại vật tinh thể đỏ khổng lồ và kích hoạt trận đấu Boss (`Crimson Leviathan` với thanh máu Boss trên màn hình, cơ chế phá hủy 3 lõi tinh thể).
  2. Hoàn thiện vòng lặp game: Main Menu -> Vào game -> Sinh tồn 5 ngày -> Đánh Boss -> Màn hình Victory / Game Over (thống kê số ngày sống sót, tài nguyên đã khai thác, quái đã diệt).
  3. Bổ sung hiệu ứng hạt (lửa lò rèn, tia lửa hàn/đúc kiếm, ánh sáng tinh thể, hiệu ứng trúng đạn) và âm thanh nền/hiệu ứng cơ bản.
- **Tiêu chí nghiệm thu Stage 3:** Chơi thông suốt từ đầu đến khi hạ gục Boss cuối mà không gặp lỗi nghiêm trọng.

---

## 7. DANH SÁCH ASSET 3D ĐÃ TÍCH HỢP
- **Gói Môi trường Rừng Thông (100% chủ đạo cho địa hình & rừng Stage 1–2):** `Pine forest set` (`Assets/pineForset_MayoGames_free/`)
  - **Prefabs chuẩn hóa (`Assets/_Project/Prefabs/`):** `PF_Pine_TreeTall.prefab` (`furTree`), `PF_Pine_TreeSmall.prefab` (`furTreeSmall`), `PF_Pine_TreeDead.prefab` (`furTree_dead`), `PF_Pine_FallenTrunk.prefab`, `PF_Pine_Rock.prefab` (`rock_1`), `PF_Pine_Branch1..3.prefab` (`brunch_1..3`, tắt Cast Shadows), `PF_Pine_Fern.prefab` (`fern`, tắt Cast Shadows).
  - **Terrain & Thung lũng (`Assets/_Project/Terrain/PineValleyTerrain.asset`):** Dùng 3 lớp địa hình `NewLayer` (`earth_pine_needles_2`), `NewLayer 1` (`earth_moss`), `NewLayer 2` (`earth_sand`) và tích hợp đồng bộ vào `TrackGenerator.cs` cho tuyến đường vô tận Stage 2.
  - **Ánh sáng & URP Post-Processing (`Assets/_Project/Settings/VP_MistyPineForest.asset`):** Global Volume (`ACES Tonemapping`, `Vignette`, `ColorAdjustments`, `Bloom`), Fog `Exponential Squared` (`#3A4856`, mật độ `0.048`), `Environment Lighting Intensity = 0.2` và bầu trời mù `Mat_MistySkybox.mat`.
- **Gói Quái vật Đêm Trăng Máu:** `FREE Zombie Male AAB | 1.0` (`Assets/ZombieMale_AAB/`)
  - **Prefab & Animation (`Assets/_Project/Prefabs/PF_ZombieMale_AAB.prefab`):** Kế thừa `ZombieMale_AAB_URP.prefab` chuẩn URP Lit (đã chuyển đổi toàn bộ Material gốc sang URP Lit, gán Layer `Enemy`, `CapsuleCollider`, `EnemyAI.cs`), đi kèm `AC_ZombieMale.controller` và 5 Humanoid clips (`Zombie_Idle`, `Zombie_Walk`, `Zombie_Run`, `Zombie_Attack`, `Zombie_Death` tại `Assets/_Project/Animations/`) gán cho `BloodMoonSpawner`.
- **Gói `Fabulous Trees - Lowpoly Style` (`Assets/Fabulous Trees - Lowpoly Style/`):** Đã cài đặt trong dự án ở chuẩn URP, không trộn cây low-poly vào Scene để giữ đồng bộ phong cách tả thực với `Pine forest set`.
- **8 Bộ Model PBR 1k Đạo cụ & Công cụ (`Assets/_Project/Models/Props/` -> `Assets/_Project/Prefabs/Props/`):** Toàn bộ Material đã trích xuất ra thư mục con `Materials/` dùng `"Universal Render Pipeline/Lit"` (`_BaseMap = *_diff*`, `_BumpMap = *_nor_gl*` chuẩn NormalMap, `_MetallicGlossMap = *_metal*/*_rough*`):
  - `PF_Prop_BarrelStove.prefab` (`barrel_stove_1k`): Lò sưởi thùng phuy đặt trên sàn toa tàu kèm `Point Light` (`#FF9E44`, Intensity `2.5`, Range `6`) và hiệu ứng tàn lửa/khói.
  - `PF_Prop_Lantern.prefab` (`Lantern_01_1k`): Đèn bão treo trên đầu máy, toa chế tạo và toa kho kèm `Point Light` vàng ấm dẫn đường.
  - `PF_Prop_WoodenCrate.prefab` (`wooden_crate_01_1k`) & `PF_Prop_PlasticCrate.prefab` (`plastic_crate_01_1k`): Thùng chứa đồ xếp trên toa kho và rải dọc hai bên đường ray kèm `SupplyChest` tương tác `[E]`.
  - Công cụ cầm tay gắn `Grip` kết nối `PlayerToolController`: `PF_Tool_WoodenAxe.prefab` (`wooden_axe_02_1k`), `PF_Tool_Pickaxe.prefab` (`picke_dirty_01_1k`), `PF_Tool_PipeWrench.prefab` (`pipe_wrench_1k`), `PF_Tool_Flashlight.prefab` (`small_plastic_torch_1k`, bật/tắt bằng phím `[L]`).
- **Tàu hỏa & Vật phẩm tương tác:** Prefab đoàn tàu, máy móc, vật phẩm và quặng cơ bản (`Assets/_Project/Prefabs/`, vật liệu URP Lit tại `Assets/_Project/Materials/`).

