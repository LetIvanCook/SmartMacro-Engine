# ADR 0002: Gợi ý bài tập theo luật (BMR/TDEE/MET)

- Ngày: 2026-12-07
- Trạng thái: Đã chấp nhận (S3-02, backend)
- Liên quan:
  - `docs/walkthroughs/2026-12-07_S3-01-step0.md`: khảo sát, luật R0–R7, ví dụ số, câu hỏi Q1–Q18;
  - `docs/walkthroughs/2026-12-07_S3-02.md`: thực hiện.

## 1. Bối cảnh

Trước S3, repo chưa tính BMR hay TDEE ở đâu. `DailyTarget` do người dùng tự nhập. Bảng `user_body_metrics` (cân nặng, chiều cao) đã có từ `InitialCreate` nhưng chưa có API nào đọc hay ghi.

Luận văn cần phần "đề xuất luyện tập" (AGENTS.md §11, mục 3). Phần này phải:
- dựa trên công thức có nguồn;
- dễ giải thích;
- test được;
- không đổi schema.

## 2. Quyết định

1. **0 migration.** Dùng bảng `user_body_metrics` có sẵn. Không lưu `BmrKcal`: BMR được tính mỗi lần đọc, nên luôn khớp công thức đang dùng.
2. **Dữ liệu MET là JSON nhúng** (`SmartMacro.Api/Data/Seed/compendium_2024_adult_activities.json`, `EmbeddedResource` với `LogicalName` cố định), đọc bằng `Compendium2024Data` giống `VtnFct2007Data`. Không tạo bảng DB (phương án (a) của S3-01 bị loại).
3. **Chỉ gợi ý, không lưu nhật ký tập** (phương án (c1)).
4. **Tính toán là hàm thuần** trong `Engines/` (AGENTS.md §7):
   - `IEnergyCalculator`: tuổi, BMR, PAL, TDEE;
   - `IWorkoutSuggestionEngine`: luật R0–R7.
5. **Service nạp dữ liệu**:
   - `BodyMetricService`: số đo cơ thể;
   - `WorkoutSuggestionService`: lấy hồ sơ, cân nặng mới nhất, chiều cao mới nhất khác null, và `DailyTarget` hôm nay cùng tổng kcal đã ăn qua `IMealLogService.GetDailySummaryAsync`, nên dùng cùng nguồn với `GET /api/meal-logs/summary`.
6. **Hằng số** (PAL, ngưỡng, trần thời lượng, F, văn bản) nằm trong lớp tĩnh `Engines/EnergyRuleConstants.cs`, mỗi nhóm có comment ghi nguồn hoặc ghi "lựa chọn thiết kế".
7. **API** (userId lấy từ `ClaimTypes.NameIdentifier`, không có trong URL):

   | Phương thức | Route | Kết quả |
   |---|---|---|
   | `GET` | `/api/body-metrics/latest` | 200 với bản ghi mới nhất (tính đến hôm nay); 404 nếu chưa có |
   | `PUT` | `/api/body-metrics/{date}` | Upsert theo `(user_id, recorded_date)`. 400 nếu `date` > hôm nay, cân nặng ngoài (20, 300] kg hoặc chiều cao ngoài [100, 250] cm |
   | `GET` | `/api/workout-suggestions/today` | Ngày luôn là `IAppClock.Today` ở server. 200 kể cả khi `not_applicable`; 404 nếu chưa có số đo nào |

   Lỗi dùng `NotFoundException` và `ArgumentException` có sẵn, không thêm case nào vào `GlobalExceptionHandler`.

## 3. Nguồn

### 3.1 MET: 2024 Adult Compendium of Physical Activities

> Herrmann SD, Willis EA, Ainsworth BE, Barreira TV, Hastert M, Kracht CL, Schuna Jr. JM, Cai Z, Quan M, Tudor-Locke C, Whitt-Glover MC, Jacobs DR. *2024 Adult Compendium of Physical Activities: A third update of the energy costs of human activities.* Journal of Sport and Health Science, 2024;13(1):6-12. doi:10.1016/j.jshs.2023.10.010. Website: https://pacompendium.com/

- **Dữ liệu:** 13 hoạt động. Chủ dự án chọn và đối chiếu từng dòng (mã, MET, mô tả gốc) với pacompendium.com, gửi ngày 2026-12-07. Agent chép đúng các giá trị này, không thêm hay đổi.
- **Các trường của mỗi mục:**
  - `compendiumCode`: chuỗi 5 chữ số, giữ số 0 đầu;
  - `descriptionEn`: mô tả gốc, nguyên văn;
  - `nameVi`: bản dịch mô tả;
  - `met`;
  - `category` (`aerobic` hoặc `strength`): do dự án gán;
  - `sourceRef`: `2024 Adult Compendium, mã <mã>`.
- **Giấy phép và điều kiện sử dụng** (đã đọc ở S3-01):
  - Bài báo theo giấy phép **CC BY-NC-ND 4.0** (trang PMC10818145).
  - Trang chủ pacompendium.com ghi Adult, Older Adult và Wheelchair Compendia "are free to use for commercial purposes", và yêu cầu "Please do not change MET values or combine activities with different MET levels".
  - Dự án giữ nguyên MET, không gộp hoạt động, ghi mã và trích dẫn cho từng mục.
  - Đây không phải ý kiến pháp lý.
- **Phạm vi tuổi:** Compendium "tailored for adults 19–59 years of age". Ngoài khoảng này engine trả `not_applicable` nhưng vẫn hiện BMR/TDEE.
- **Định nghĩa:** 1 MET ≈ 1 kcal/kg/giờ lúc ngồi yên. Bài báo lưu ý Compendium "does not reflect precise individual EE values".

### 3.2 BMR: Mifflin-St Jeor

> Mifflin MD, St Jeor ST, và cộng sự. *A new predictive equation for resting energy expenditure in healthy individuals.* Am J Clin Nutr. 1990;51(2):241-247.

BMR = 10 × kg + 6,25 × cm − 5 × tuổi + s, với s = +5 (nam) hoặc −161 (nữ). Tuổi là số năm tròn tính đến `IAppClock.Today`. Người sinh 29/2 được tính thêm tuổi từ ngày 1/3 ở năm không nhuận.

### 3.3 PAL: FAO/WHO/UNU 2004

> FAO/WHO/UNU. *Human energy requirements.* FAO Food and Nutrition Technical Report Series 1, Rome 2004, chương 5, Bảng 5.3 (https://www.fao.org/4/y5686e/y5686e07.htm).

TDEE = BMR × PAL. Năm hệ số dưới đây là **lựa chọn thiết kế** của dự án (chủ dự án duyệt ở S3-02), nằm trong các khoảng của Bảng 5.3. FAO không ánh xạ trực tiếp 5 mức vận động của frontend.

| `activity_level` | PAL | Căn cứ trong Bảng 5.3 |
|---|---|---|
| `sedentary` | 1,40 | Cận dưới nhóm "Sedentary or light activity lifestyle" (1,40–1,69) |
| `light` | 1,55 | Gần giữa nhóm 1,40–1,69 |
| `moderate` | 1,85 | Gần giữa nhóm "Active or moderately active" (1,70–1,99) |
| `heavy` | 2,20 | Giữa nhóm "Vigorous or vigorously active" (2,00–2,40) |
| `athlete` | 2,40 | Cận trên nhóm "Vigorous"; FAO ghi PAL > 2,40 khó duy trì lâu dài |

Bộ hệ số 1,2 / 1,375 / 1,55 / 1,725 / 1,9 hay gặp trên mạng không được dùng, vì chưa tìm được nguồn gốc kiểm chứng.

### 3.4 Ngưỡng an toàn F và mức thâm hụt 500 kcal

> Hướng dẫn 2013 AHA/ACC/TOS về quản lý thừa cân và béo phì ở người lớn. Circulation 129(25 Suppl 2):S102-S138. doi:10.1161/01.cir.0000437739.71477.ee. Bảng 4, khuyến nghị 3a.

Chủ dự án đã đọc trực tiếp khuyến nghị 3a và xác minh **cả hai** phần dự án dùng:
- chế độ giảm cân 1200–1500 kcal/ngày (nữ) và 1500–1800 kcal/ngày (nam); dưới 800 kcal/ngày chỉ dùng khi có giám sát y tế;
- thâm hụt 500 hoặc 750 kcal/ngày.

Dự án dùng:
- **F = max(BMR, 1200 kcal với nữ / 1500 kcal với nam)**, là cận dưới của chế độ giảm cân. F **chỉ là ngưỡng cảnh báo**, không phải "mức tối thiểu sinh lý" và không phải khuyến nghị ăn.
- **E = TDEE − 500** khi `goal_type = cutting` và không có `DailyTarget`. Đây là mức 500 kcal của cùng khuyến nghị.

### 3.5 Cường độ và mức vận động: WHO 2020

> WHO 2020 guidelines on physical activity and sedentary behaviour (Br J Sports Med 2020, PMC7719906).

- Mục Glossary (chủ dự án cung cấp): cường độ vừa là 3 đến < 6 MET; cường độ mạnh là từ 6,0 MET trở lên. Tập tăng sức mạnh cơ ở cường độ vừa trở lên, từ 2 ngày/tuần.
- Người trưởng thành: 150–300 phút/tuần hoạt động aerobic cường độ vừa, hoặc 75–150 phút cường độ mạnh, hoặc kết hợp tương đương. Đã xác nhận qua kết quả tìm kiếm ở S3-01.

Dự án dùng ngưỡng 6 MET để **chỉ gợi ý hoạt động MET < 6 cho `sedentary` và `light`**, tức không gợi ý hoạt động cường độ mạnh cho hai nhóm này.

## 4. Công thức và luật

**Ký hiệu**

| Ký hiệu | Ý nghĩa |
|---|---|
| `kg` | Cân nặng mới nhất |
| `cm` | Chiều cao mới nhất khác null |
| E | Mục tiêu năng lượng hôm nay |
| C | Tổng `KcalSnapshot` nhật ký bữa ăn hôm nay |
| G | Chênh lệch, G = C − E |
| T | Ngưỡng đạt, T = 5% × E. Đây là lựa chọn thiết kế, khớp biên ±5% của `MacroOptimizationEngine` |
| F | Ngưỡng an toàn (mục 3.4) |

**Mục tiêu E**
- Nếu có `DailyTarget` hôm nay: E = `TargetKcal` (`energyGoalSource = daily_target`).
- Nếu không:
  - `cutting`: E = TDEE − 500;
  - `maintenance`: E = TDEE;
  - `bulking`: E = TDEE, vì chưa có nguồn cho mức dư năng lượng.
  - `energyGoalSource = tdee_rule`.

**Năng lượng tập thêm dùng MET thuần**
- kcal = (MET − 1) × kg × giờ.
- Lý do: BMR × PAL đã gồm phần năng lượng lúc nghỉ (1 MET). Đây là **suy luận thiết kế** từ định nghĩa MET (S3-01 Q7), không phải công thức trích từ nguồn.
- Thời lượng = G / ((MET − 1) × kg) × 60, làm tròn **lên** bội số 5 phút, tối đa 60 phút mỗi hoạt động mỗi ngày. Trần 60 phút và bước 5 phút là lựa chọn thiết kế.
- `estimatedKcal` tính theo số phút sau khi làm tròn.

**Bộ luật** (áp dụng theo thứ tự)

| Mã | Điều kiện | Kết quả |
|---|---|---|
| R0 | Không có bản ghi số đo nào | 404 |
| R0 | Thiếu chiều cao; tuổi ngoài 19–59; `biological_sex` ∉ {male, female}; `activity_level` ∉ 5 mức; `goal_type` ∉ {cutting, maintenance, bulking}; hoặc BMR tính ra ≤ 0 | 200, `status = not_applicable`, kèm lý do. Vẫn trả BMR/PAL/TDEE nếu tính được. Giá trị hồ sơ so khớp sau khi bỏ khoảng trắng và chuyển chữ thường |
| R1 | E < F | Cảnh báo, **không** gợi ý tập (kể cả gợi ý sức mạnh của R6). `status` vẫn tính theo G |
| R2 | G > T và `goal_type` ∈ {cutting, maintenance} | `surplus`. Gợi ý tối đa 3 hoạt động aerobic, mỗi gợi ý là **một phương án thay thế** (xem cách chọn bên dưới) |
| R3 | G < −T | `below_target`. Ghi chú "còn thiếu \|G\| kcal", không gợi ý tập bù |
| R4 | \|G\| ≤ T (biên tính là đạt) | `on_target`. Nhắc khuyến nghị WHO 2020 hằng tuần |
| R5 | Mọi gợi ý bù | Trần 60 phút. Với `sedentary` và `light`, lọc MET < 6 **trước** khi xếp hạng. Nếu phương án tốt nhất vẫn còn thiếu: cảnh báo phần chưa bù, không bù bằng tập thêm và không ăn bớt xuống dưới F |
| R6 | `goal_type = bulking` | Chỉ gợi ý hoạt động nhóm `strength`, với `minutes = null` và `estimatedKcal = null`. Không bao giờ tính bù phần dư |
| R7 | Luôn luôn | Trả `disclaimer` (nguyên văn ở `EnergyRuleConstants.Disclaimer`) và danh sách nguồn |

**Cách chọn 3 hoạt động cho R2** (quyết định Q1a)
1. Xét nhóm `aerobic` sau bộ lọc của R5.
2. Ưu tiên các hoạt động có MET **thấp nhất** mà vẫn bù đủ G trong tối đa 60 phút. Xếp theo MET tăng dần; bằng MET thì xếp theo mã.
3. Nếu chưa đủ 3, thêm các hoạt động MET **cao nhất** (chạm trần 60 phút), xếp theo MET giảm dần.

`uncoveredKcal` là phần còn thiếu của phương án tốt nhất: bằng 0 nếu có hoạt động bù đủ, và null khi không tính bù. Phần thiếu của từng gợi ý bằng `gapKcal − estimatedKcal` khi `cappedAtLimit = true`.

Thông điệp thông tin (R3, R4, R6) nằm trong `notes`; cảnh báo (R1, R5) nằm trong `warnings` (quyết định Q2a).

**Làm tròn.** Tính trung gian bằng `decimal`, không làm tròn. Chỉ làm tròn 2 chữ số (`MidpointRounding.AwayFromZero`, giống `MealLogService`) khi xuất kết quả.

**Ví dụ kiểm chứng.** Hồ sơ A (S3-01 mục 6): BMR 1673,75; TDEE 3096,44; E 2596,44; G 303,56; T 129,82; F 1673,75. Với dữ liệu thật, gợi ý là:

| Mã | Hoạt động | Thời lượng | kcal |
|---|---|---|---|
| 15030 | Cầu lông | 60 phút | 315 |
| 17220 | Đi bộ rất nhanh | 60 phút | 315 |
| 18240 | Bơi chậm | 55 phút | 308 |

Hồ sơ này được kiểm bằng test và bằng lần chạy tay trên SQL Server LocalDB.

## 5. Giới hạn

- **Ghép Mifflin với PAL của FAO.** FAO tính BMR bằng phương trình Schofield (1985), còn dự án dùng Mifflin-St Jeor. Chủ dự án chấp nhận giới hạn này (S3-01 Q3); luận văn cần nêu.
- **MET không chính xác cho từng cá nhân** (chính bài báo đã lưu ý). Kết quả là ước tính cho người khỏe mạnh.
- **MET thuần là suy luận thiết kế.** Nếu dùng MET gộp (MET × kg × giờ), thời lượng sẽ ngắn hơn. Ví dụ hồ sơ A với M = 6: 45 phút thay vì 55 phút.
- **F lấy từ hướng dẫn giảm cân** cho người thừa cân/béo phì, chỉ dùng làm ngưỡng cảnh báo.
- **C là tổng đến thời điểm gọi API**, không phải cả ngày. Vì vậy R3 không cảnh báo "ăn quá ít".
- **Các giá trị là lựa chọn thiết kế, không phải số liệu khoa học:** 5 hệ số PAL, T = 5%, trần 60 phút, bước 5 phút, khoảng hợp lệ của cân nặng/chiều cao, và cách chọn 3 hoạt động.
- **Danh sách chỉ có 13 hoạt động**, và nhóm `aerobic`/`strength` do dự án gán, không phải phân loại của Compendium.

## 6. Phương án đã cân nhắc

| Chủ đề | Phương án được chọn | Phương án bị loại và lý do |
|---|---|---|
| Lưu MET | JSON nhúng | Bảng DB và seed: thêm migration và một lần đánh thức Azure SQL serverless, trong khi chưa cần khóa ngoại |
| Nhật ký tập | Chỉ gợi ý | Lưu vào `activity_logs`: cần migration (cột không Unicode) và dễ đếm trùng năng lượng với PAL |
| Công thức kcal tập thêm | MET thuần | MET gộp: đếm trùng phần năng lượng lúc nghỉ |
| Chọn 3 hoạt động | Q1a (MET thấp nhất mà bù đủ) | Q1b (3 hoạt động MET cao nhất): cho thời lượng ngắn nhất, nhưng với các mức vận động từ `moderate` trở lên luôn ưu tiên cường độ cao nhất (hồ sơ A: nhảy dây, chạy, đạp xe nhanh), kể cả khi hoạt động nhẹ hơn vẫn bù đủ trong 60 phút |
| Hệ số vận động | PAL của FAO | Bộ hệ số 1,2–1,9: không có nguồn kiểm chứng |

## 7. Hệ quả

- **Frontend** cần panel riêng và form nhập cân nặng/chiều cao (task S3-03). `UserDashboardResponseDto` không đổi.
- **Sửa danh sách MET:** sửa file JSON, rồi sửa test `CompendiumActivityDataTests` (test này khóa đúng 13 mã, MET và nhóm), rồi deploy. Không cần migration.
- **Chương 3:** wireframe dashboard và bảng `macro_adjustment_rules`/`training_cycle_types` mô tả một thiết kế khác (S3-01 Q16), cần chỉnh trong luận văn.
- **Upsert số đo:** hai lệnh `PUT` đồng thời cho cùng một ngày có thể vi phạm unique index `UQ_metrics_user_date` và trả 500. Trường hợp này hiếm và chưa xử lý.
- **Azure:** không có migration, seed hay App Settings mới.

## 8. Nguồn còn cần chủ dự án xác minh

- **Mifflin 1990:** công thức và cỡ mẫu lấy từ tóm tắt và nguồn thứ cấp. Chưa đọc toàn văn; danh sách tác giả đầy đủ cần đối chiếu.
- **WHO 2020:** ngưỡng MET và liều tập sức mạnh do chủ dự án cung cấp từ mục Glossary. Agent không tự đọc văn bản này.
- **Hướng dẫn AHA/ACC/TOS:** năm in của số tạp chí cần đối chiếu. Theo hiểu biết của agent (chưa kiểm chứng trong phiên), số 129(25 Suppl 2) thuộc năm 2014, còn bản trực tuyến ra năm 2013. Vì vậy code và ADR tạm không ghi năm ở phần tạp chí.
- **pacompendium.com:** các trang "Unit Conversions" và "Corrected METs" chưa đọc.
