# PROGRESS — STAGE 1: Core Train, Survival & Crafting Prototype

Trạng thái thực thi Stage 1 theo `GAME_BRIEF.md` (Autonomous Mode).

## Danh sách các bước thực hiện

- [x] **Bước 1: Khởi tạo cấu trúc dự án, Layers, URP Materials & Scene**
  - Tạo đầy đủ cây thư mục chuẩn `Assets/_Project/` (`Scripts/Core`, `Scripts/Train`, `Scripts/Player`, `Scripts/World`, `Scripts/AI`, `Scripts/UI`, `Prefabs`, `ScriptableObjects`, `Materials`, `Scenes`).
  - Cấu hình Unity Layers: `TrainFloor`, `Resource`, `Enemy`, `Interactable`.
  - Tạo bộ Material chuẩn `"Universal Render Pipeline/Lit"` cho tàu, đường ray, rừng u ám, cây, quặng than/sắt, tinh thể xanh và công cụ.
  - Tạo và mở Scene `Assets/_Project/Scenes/Stage1_TrainPrototype.unity`.

- [x] **Bước 2: Kiến trúc Core, ScriptableObjects & TimeManager**
  - Tạo `EventBus.cs`, `GameManager.cs`, `TimeManager.cs` (1 ngày = 360s: 240s ngày / 120s đêm; phím `F1` tua nhanh thời gian; chuyển đổi ánh sáng URP & Fog ngày/đêm).
  - Tạo các lớp ScriptableObject: `GameBalanceConfig.cs`, `ToolItemData.cs`, `CraftingRecipeData.cs`, `ResourceNodeData.cs`.
  - Khởi tạo các asset ScriptableObject trong `Assets/_Project/ScriptableObjects/`.

- [x] **Bước 3: Hệ thống Tàu hỏa & Trạm chế tạo (`Train`)**
  - Tạo `TrainStats.cs` và `TrainController.cs` (cần gạt 3 mức Dừng/Chậm/Tối đa, tiêu hao Nhiên liệu, áp suất lò hơi & van xả áp, quá áp >95 trong 10s gây nổ mất 20 Độ bền, sửa chữa bằng Búa).
  - Tạo các trạm tương tác (`IInteractable`): `ThrottleLever.cs`, `PressureValve.cs`, `FuelFirebox.cs`, `FurnaceStation.cs`, `WorkbenchStation.cs`, `BookshelfStation.cs`.

- [x] **Bước 4: Hệ thống Nhân vật, Sinh tồn, Kho đồ & Công cụ (`Player`)**
  - Tạo `FirstPersonController.cs` (di chuyển FPS mượt mà, đồng bộ chuyển động khi đứng trên tàu đang chạy qua layer `TrainFloor`, chạy nhanh Shift, nhảy Space).
  - Tạo `PlayerStats.cs` (Máu, Thể lực, Độ đói, Tinh thần với đầy đủ cơ chế tiêu hao/hồi phục).
  - Tạo `Inventory.cs`, `InteractionSystem.cs` (phím `E` tương tác), `PlayerToolController.cs` (Hotbar 4 ô phím `1-4`, chuột trái dùng công cụ/khai thác/sửa tàu, chuột phải ngắm/đỡ đòn, hiển thị model công cụ trên tay).

- [x] **Bước 5: Môi trường Rừng u ám, Đường ray, Đoàn tàu & Tài nguyên (`World`)**
  - Tạo `ResourceNode.cs` (Cây gỗ, Mỏ than, Mỏ quặng sắt, Mỏ tinh thể xanh; Collider + Layer `Resource`; rơi/thu hoạch tài nguyên).
  - Dựng Scene `Stage1_TrainPrototype`: môi trường rừng u ám (URP Lighting + Exponential Fog), mặt đất có Collider, đường ray thẳng dài, đoàn tàu gồm Đầu máy + Toa chế tạo (đủ sàn `TrainFloor`, vách, cửa sổ, đèn ấm bên trong, đầy đủ trạm tương tác).
  - Đặt cạnh đường ray: 5 Cây gỗ, 3 Mỏ than/quặng sắt (bao gồm cả than và quặng sắt), 2 Mỏ tinh thể xanh.

- [x] **Bước 6: Giao diện HUD & UI Chế tạo (`UI`)**
  - Tạo `HUDController.cs`:
    - Góc trên trái: 3 thanh Nhiên liệu / Áp suất / Độ bền tàu + Ngày/Giờ + Tốc độ tàu.
    - Góc dưới trái: 4 thanh Máu / Thể lực / Độ đói / Tinh thần.
    - Góc dưới phải: Hotbar 4 ô (1-4) + Kho tài nguyên hiện có.
    - Tâm màn hình: Crosshair + Gợi ý tương tác phím `[E]` / `[LMB]`.
  - Tạo `StationUIController.cs`: Giao diện Nạp nhiên liệu, Lò nung (Quặng sắt + Than -> Thỏi sắt), Bàn chế tạo (Đúc Rìu chiến / Kiếm sắt / Dụng cụ), và Giá sách công thức.

- [x] **Bước 7: Kết nối toàn bộ Scene, Lưu Scene & Kiểm thử Play Mode**
  - Kết nối đầy đủ tham chiếu Prefab/ScriptableObject/UI trong `Stage1_TrainPrototype.unity`, thêm Scene vào Build Settings.
  - Kiểm tra Console: 0 Compile Errors, 0 Warnings nghiêm trọng.
  - Chạy Play Mode kiểm thử tự động các luồng cốt lõi: đi lại trên tàu khi tàu chạy, bấm `F1` tua thời gian, khai thác tài nguyên, nạp nhiên liệu, nung sắt, đúc vũ khí mới, kiểm tra Console sạch lỗi Runtime.

---

# PROGRESS — STAGE 2: Procedural Track, Random Stops & Night Wave Defense

Trạng thái thực thi Stage 2 theo `GAME_BRIEF.md` (Autonomous Mode).

## Danh sách các bước thực hiện

- [x] **Bước 2.1: Mở rộng Core, Enums, BalanceConfig & Vũ khí/Vật phẩm Stage 2**
  - Cập nhật `GameEnums.cs`, `EventBus.cs`, `GameBalanceConfig.cs`, `Inventory.cs`, `SoundManager.cs` (thêm Shotgun, đạn, thực phẩm, thuốc, chỉ số tiến độ 5 ngày, điểm dừng ngẫu nhiên, âm thanh súng & zombie).
  - Tạo ScriptableObject cho Shotgun, đạn Shotgun và công thức chế tạo Tier 2/3.

- [x] **Bước 2.2: Hệ thống Sinh đường ray vô tận & Điểm dừng ngẫu nhiên (`World`)**
  - Tạo `TrackGenerator.cs` sinh vô tận mặt đất, đường ray (phong cách Koryoin), rừng cây `European Forests` và 3 loại điểm dừng ngẫu nhiên (`ResourceClearing`, `AbandonedVillage`, `SafeOutpost`).
  - Tạo `SupplyChest.cs` (rương tiếp tế + sách bản vẽ), `OutpostTrader.cs` (thương nhân khu an toàn) và `MapTable.cs` (bàn bản đồ trong buồng lái).

- [x] **Bước 2.3: Hệ thống Phòng thủ Toa tàu & Búa sửa chữa (`Train`)**
  - Tạo `BarricadeSlot.cs` cho phép dùng Búa (phím `3`) đóng ván gỗ (2 Gỗ, 100 HP) hoặc bọc tấm sắt (2 Sắt, 300 HP) lên các ô cửa sổ/cửa hông toa tàu.
  - Tạo `WoodenSpikes.cs` và cơ chế dùng Búa (chuột phải) đặt hàng rào chông gỗ quanh tàu trên mặt đất.

- [x] **Bước 2.4: Hệ thống AI Zombie Trăng Máu & Chiến đấu (`AI` & `Player`)**
  - Tạo `ZombieProceduralAnimator.cs` (chuyển động xương Humanoid cho `ShirtlessZombie_FREE_URP`), `EnemyAI.cs` (tấn công rào chắn cửa sổ, phá ván, tấn công tàu và người chơi) và `BloodMoonSpawner.cs` (chu kỳ Đêm Trăng Máu bầu trời đỏ sẫm + mặt trăng máu).
  - Cập nhật `PlayerToolController.cs` hỗ trợ cận chiến (Rìu/Kiếm) và tầm xa (`Pandazole Shotgun`, ngắm bắn chuột phải, nạp/bắn đạn), cùng phím `F` ăn thực phẩm / `H` dùng thuốc.

- [x] **Bước 2.5: Giao diện Bản đồ, Thương nhân & HUD Stage 2 (`UI`)**
  - Cập nhật `HUDController.cs` (tiến độ hành trình 5 ngày, đạn/thực phẩm/thuốc, cảnh báo Trăng Máu / Safe Zone).
  - Cập nhật `StationUIController.cs` bổ sung giao diện Bàn Bản đồ 5 ngày (`MapTable`) và Thương nhân Trạm an toàn (`Trader`).

- [x] **Bước 2.6: Lắp ghép Scene Stage 2, Lưu Scene & Kiểm thử PlayMode toàn diện**
  - Tích hợp `TrackGenerator`, `BarricadeSlot`, `MapTable`, `BloodMoonSpawner`, `Shotgun` và `ShirtlessZombie_FREE_URP` vào Scene `Stage1_TrainPrototype.unity`.
  - Kiểm tra Console 0 Compile Errors và chạy PlayMode verification qua Unity Test Runner xác nhận: sinh đường ray vô tận, điểm dừng ngẫu nhiên, đóng ván cửa sổ & đặt chông, Đêm Trăng Máu spawn Zombie tấn công & tiêu diệt bằng vũ khí, 0 lỗi Runtime.

---

# PROGRESS — CO-OP 5 NGƯỜI: Đồng bộ thế giới dùng chung (nhánh `feature/multiplayer-5p`)

Mô hình: **host giữ quyền quyết định**, máy khách chỉ gửi yêu cầu và hiển thị lại trạng thái host công bố.

- [x] **Sửa lỗi gốc:** `SharedTrainSystem` trước đây là con của `NetworkManager` nên Netcode tự gỡ `NetworkObject` và đối tượng không bao giờ được spawn. Nay là đối tượng gốc của scene (menu `Tools/Repair Co-op Shared Train System`, `Tools/Setup 5-Player Co-op` đã sửa theo).
- [x] **Sảnh chờ:** trước khi Host/Join, đồng hồ, tàu và quái đứng yên.
- [x] **Host công bố:** đồng hồ ngày/đêm, vị trí/tốc độ/cần gạt tàu, nhiên liệu/áp suất/độ bền, số toa, cấp công nghệ, kho chung Gỗ/Quặng.
- [x] **Máy khách yêu cầu host:** kéo cần gạt, tua thời gian, nạp nhiên liệu, xả áp, sửa tàu, đóng/sửa rào chắn (host từ chối thì hoàn nguyên liệu), chặt cây/đào mỏ (người ra đòn cuối nhận tài nguyên), mở rương, đặt chông, nối toa bằng kho chung, đánh quái, mở khoá cấp công nghệ.
- [x] **Người chơi:** mỗi máy tự gửi vị trí của mình theo toạ độ tàu (đứng trên tàu đang chạy không bị trôi), hướng nhìn, công cụ đang cầm, đèn pin; máy khác hiện thân hình đơn giản. HUD và menu trạm gắn vào người chơi của máy đó.
- [x] **Quái:** AI chỉ chạy trên host, chọn mục tiêu là người chơi còn sống gần nhất; máy khách hiện bản sao theo ảnh chụp 10 lần/giây. Sát thương lên người chơi khác được chuyển về máy của người đó.
- [x] **Chết trong co-op:** hồi sinh trên tàu sau 5 giây thay vì Game Over cả đội; Game Over chỉ khi tàu hỏng và được báo cho mọi máy.
- [x] **Vào muộn:** người vào sau nhận đủ mỏ đã khai thác, rương đã mở, rào chắn, chông, nhà ga, số toa.

## Test (`Assets/_Project/Tests/Editor/`, chạy ở Test Runner > EditMode)

- `NetMathTests`, `NetMessagesTests`, `SharedWorldRulesTests`: luật và phép tính đồng bộ.
- `CoopHostSmokeTests`: tự mở scene, vào Play Mode, Host và chạy mọi hệ thống dùng chung.
- `CoopTwoInstanceTests`: hai Unity (Host + Client) kết nối qua localhost và đối chiếu trạng thái. Chạy bằng `Tools\Run-CoopTwoInstanceTest.ps1` (đóng Unity Editor của dự án trước khi chạy).

## Chưa làm

- Âm thanh, hiệu ứng vung công cụ và hoạt ảnh nhân vật của người chơi khác chưa đồng bộ.
- Kho đồ cá nhân, chế tạo, lò nung, thương nhân vẫn là của riêng từng người (không qua host kiểm tra).
- Chưa thử qua Unity Relay/Internet và chưa thử đủ 5 người; test hai phiên bản chạy trực tiếp qua localhost.
- Đã viết nhưng chưa được test hai phiên bản kiểm chứng: người vào muộn khi thế giới đã thay đổi, mở rương, và xả áp / sửa tàu / tua thời gian gửi từ máy khách.
