# ADR 0006: Nhật ký bài tập Cardio và Strength

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (F3)
- Liên quan: ADR 0002 (`0002-workout-suggestions.md`, công thức MET thuần và danh mục Compendium), ADR 0005 (`0005-daily-log.md`, quy ước ngày và bảng mới), `docs/walkthroughs/2026-12-08_F3.md`

## 1. Bối cảnh

Người dùng muốn ghi lại các bài đã tập trong ngày: Cardio (đi bộ, chạy, đạp xe...) và Strength (tên bài, các set gồm số lần và mức tạ). Trước F3, repo chỉ có gợi ý bài tập (S3, ADR 0002), không có chỗ lưu bài đã tập.

Bảng `activity_logs` có từ `InitialCreate` nhưng chưa được code nào dùng:

| Cột | Kiểu | Vấn đề với F3 |
|---|---|---|
| `activity_name` | `varchar(150)`, không Unicode | Tên bài tiếng Việt nhập tự do (như "Đẩy ngực") sẽ mất dấu |
| `duration_minutes` | `smallint NOT NULL` | Strength không bắt buộc thời lượng |
| `kcal_burned` | `decimal(6,2) NOT NULL` | F3 cần kcal = `null` khi không ước tính được; ghi 0 thì lẫn "0 kcal" với "không tính" |
| (không có) | | Không có chỗ lưu các set, mã Compendium, MET hay cân nặng đã dùng |

Ràng buộc của F3:
- **chỉ ghi lại và hiển thị**: không đổi `EnergyCalculator`, `WorkoutSuggestionEngine`, mục tiêu năng lượng, ngưỡng an toàn hay bất kỳ luật S3 nào; kcal ước tính chỉ để hiển thị;
- chỉ dùng hoạt động có trong `compendium_2024_adult_activities.json` (đã đối chiếu nguồn ở S3-02); không thêm hoạt động hay MET mới;
- migration chỉ **thêm**, không sửa hay xóa cột cũ; không đụng `users` và `activity_logs`;
- user lấy từ JWT, ngày nghiệp vụ lấy từ `IAppClock` (giờ Việt Nam).

## 2. Quyết định

### 2.1 Schema (migration `AddExerciseLogs`)

**`exercise_logs`**: mỗi bài đã ghi là một dòng.

| Cột | Kiểu | Ghi chú |
|---|---|---|
| `exercise_log_id` | `bigint identity`, PK | |
| `user_id` | `bigint NOT NULL`, `FK_exercise_logs_user` → `users.user_id`, `ON DELETE CASCADE` | |
| `log_date` | `date NOT NULL` | |
| `exercise_type` | `varchar(10) NOT NULL` | `cardio` hoặc `strength` |
| `compendium_code` | `varchar(5) NULL` | Cardio: luôn có. Strength: chỉ khi người dùng chọn để ước tính kcal |
| `exercise_name` | `nvarchar(150) NOT NULL` | Cardio: snapshot `nameVi` của hoạt động. Strength: tên người dùng nhập |
| `duration_minutes` | `int NULL` | |
| `met` | `decimal(4,1) NULL` | snapshot MET lúc ghi |
| `body_weight_kg` | `decimal(5,2) NULL` | snapshot cân nặng **cơ thể** đã dùng để tính kcal. Đặt tên khác `exercise_sets.weight_kg` (mức tạ) để không nhầm |
| `estimated_kcal` | `decimal(7,2) NULL` | snapshot, không tính lại. Trường hợp lớn nhất (11 − 1) × 300 kg × 10 giờ = 30 000 kcal vẫn vừa |
| `created_at` | `datetime2(3) NOT NULL`, default `sysdatetime()` | service gán giờ UTC |

Index: `IX_exercise_logs_user_date (user_id, log_date)`.

**`exercise_sets`**: các set của một bài Strength.

| Cột | Kiểu |
|---|---|
| `exercise_set_id` | `bigint identity`, PK |
| `exercise_log_id` | `bigint NOT NULL`, `FK_exercise_sets_log` → `exercise_logs.exercise_log_id`, `ON DELETE CASCADE` |
| `set_number` | `smallint NOT NULL`, bắt đầu từ 1 |
| `reps` | `smallint NOT NULL` |
| `weight_kg` | `decimal(5,2) NOT NULL` (mức tạ; 0 với bài bodyweight) |

Index: `UQ_exercise_sets_log_number (exercise_log_id, set_number)` unique.

Giữ các quy ước của ADR 0005:
- không thêm navigation vào `User` (`HasOne<User>().WithMany()`), nên bảng và model `users` không đổi;
- không dùng CHECK constraint, giới hạn nằm trong service;
- chỉ có một đường cascade `users` → `exercise_logs` → `exercise_sets`, nên SQL Server không báo lỗi nhiều đường cascade;
- `activity_logs` giữ nguyên, không đọc, không ghi, không xóa.

### 2.2 Ước tính kcal

- **Công thức** (`Engines/ExerciseKcalEstimator.cs`, hàm thuần), cùng công thức "MET thuần" của ADR 0002:
  kcal = (MET − 1) × cân nặng (kg) × số phút / 60, làm tròn 2 chữ số (`MidpointRounding.AwayFromZero`).
  Trừ 1 MET là **suy luận thiết kế** từ định nghĩa MET (đã ghi ở ADR 0002), không phải công thức trích từ nguồn.
- **MET**: lấy từ danh mục 2024 Adult Compendium nhúng trong assembly (Herrmann SD và cộng sự, J Sport Health Sci. 2024;13(1):6-12, doi:10.1016/j.jshs.2023.10.010). Không thêm, không sửa MET.
- **Cân nặng**: bản ghi `user_body_metrics` có `recorded_date` lớn nhất mà ≤ ngày ghi. Không có thì `estimated_kcal = null` và API trả `kcalNote` giải thích.
- **Cardio**: chỉ nhận mã thuộc nhóm `aerobic` (11 hoạt động).
- **Strength**: chỉ tính kcal khi người dùng chọn một hoạt động nhóm `strength` có sẵn (`02054` MET 3,5 hoặc `02022` MET 3,8) **và** nhập số phút. Hai trường phải đi cùng nhau. Thiếu cả hai thì `estimated_kcal = null`.
- **Snapshot**: MET, cân nặng và kcal được lưu lúc ghi và không tính lại khi cân nặng thay đổi. Không có endpoint sửa; muốn sửa thì xóa rồi ghi lại.
- **Không đưa vào đâu khác**: kcal của nhật ký bài tập không được cộng vào gợi ý tập luyện (S3), mục tiêu năng lượng, dashboard summary hay trang Tiến trình (F1).

### 2.3 API

| Phương thức | Route | Kết quả |
|---|---|---|
| `GET` | `/api/exercise-logs/activities` | 200, danh mục Compendium (mã, `nameVi`, `descriptionEn`, MET, nhóm) |
| `GET` | `/api/exercise-logs/estimate?compendiumCode=&durationMinutes=&date=` | 200, kcal ước tính trước khi lưu. **Không ghi DB** |
| `GET` | `/api/exercise-logs?date=` | 200 `{ date, totalEstimatedKcal, disclaimer, items[] }`. Tổng chỉ cộng các giá trị khác `null` |
| `POST` | `/api/exercise-logs/cardio` body `{ compendiumCode, durationMinutes, logDate? }` | 201 |
| `POST` | `/api/exercise-logs/strength` body `{ exerciseName, sets[], compendiumCode?, durationMinutes?, logDate? }` | 201 |
| `DELETE` | `/api/exercise-logs/{id}` | 204, xóa kèm các set. Không tồn tại **hoặc của người khác** thì 404 |

- Không có `userId` trong URL. Lỗi trả `ProblemDetails` qua `GlobalExceptionHandler` có sẵn (`ArgumentException` → 400, `NotFoundException` → 404), không thêm loại exception mới.
- Ngày dùng lại `DailyLogDateRules` của F2: từ 2020-01-01 đến hôm nay theo `IAppClock.Today`; ngày tương lai trả 400 ở mọi endpoint, kể cả `GET` và `estimate`.
- Mọi phản hồi danh sách và ước tính có `disclaimer`: "kcal ước tính, chỉ để tham khảo, không ảnh hưởng gợi ý tập luyện."

### 2.4 Giới hạn nhập liệu

Các giới hạn sau là **lựa chọn thiết kế** để chặn lỗi nhập liệu, **không phải** ngưỡng y khoa hay khuyến nghị:

| Giá trị | Khoảng hợp lệ |
|---|---|
| Thời lượng | 1–600 phút |
| Tên bài Strength | 1–150 ký tự sau khi bỏ khoảng trắng đầu/cuối |
| Số set mỗi bài | 1–20 |
| Số lần mỗi set | 1–100 |
| Mức tạ mỗi set | 0–500 kg, làm tròn 2 chữ số; 0 với bài bodyweight |

### 2.5 Giao diện

- Thẻ "Bài Tập Hôm Nay" (`components/exercise/`) nằm dưới thẻ nhật ký hằng ngày trên tab tổng quan. `DashboardPlaceholderPage.tsx` chỉ thêm 1 import và 1 dòng JSX.
- Hai tab con Cardio / Strength.
  - Cardio: chọn hoạt động và số phút.
  - Strength: tên bài (gợi ý cố định qua `datalist`, vẫn cho gõ tự do), danh sách set có nút thêm/xóa, phần "Ước tính kcal" tùy chọn.
- Kcal trước khi lưu lấy từ `GET /api/exercise-logs/estimate`. Frontend không tự tính, chỉ gọi sau 400 ms kể từ lần đổi cuối, và không gọi khi số phút rỗng hoặc ngoài 1–600.
- Danh sách gợi ý tên bài Strength chỉ để nhập nhanh, không gắn MET hay kcal.

## 3. Phương án đã cân nhắc

| Chủ đề | Phương án chọn | Phương án loại và lý do |
|---|---|---|
| Bảng lưu | Hai bảng mới | Dùng lại `activity_logs`: phải sửa cột cũ (không Unicode, NOT NULL), trái ràng buộc "chỉ thêm"; không có chỗ cho set |
| Cardio và Strength | Một bảng `exercise_logs` có `exercise_type` | Hai bảng riêng: trùng phần lớn cột, danh sách trong ngày phải gộp hai nguồn |
| Lưu set | Bảng con `exercise_sets` | Cột JSON: khó truy vấn và kiểm tra, repo chưa dùng JSON column |
| kcal | Snapshot lúc ghi, có `met` và `body_weight_kg` | Tính lại mỗi lần đọc: kcal của bài cũ đổi khi người dùng cập nhật cân nặng, khó giải thích |
| Ước tính trước khi lưu | Endpoint `estimate` ở backend | Tính ở frontend: công thức nằm ở hai nơi, dễ lệch nhau |
| Endpoint thêm | `POST .../cardio` và `POST .../strength` | Một `POST` có trường phân loại: quy tắc kiểm tra phụ thuộc loại, khó đọc hơn |
| Sửa bài | Không có | `PUT`: chưa có yêu cầu; xóa rồi ghi lại là đủ cho phạm vi F3 |

## 4. Hệ quả

- **Deploy Azure**: phải chạy script SQL idempotent của `AddExerciseLogs` **trước**, rồi mới deploy code (Azure tắt `Database:AutoMigrateOnStartup`). Script và các bước nằm trong walkthrough F3. Chạy script trước là an toàn, vì code cũ không đọc hai bảng mới.
- Bài ghi khi chưa có cân nặng giữ `estimated_kcal = null` kể cả khi người dùng nhập cân nặng sau đó.
- Nếu luận văn dùng nhật ký bài tập để phân tích năng lượng thì cần định nghĩa lại cách cộng với TDEE (BMR × PAL đã gồm mức vận động thường ngày, dễ đếm trùng như ADR 0002 đã nêu). F3 cố ý không làm việc này.
- Workout Routine (lịch tập lặp lại) và biểu đồ bài tập trên trang Tiến trình là nhiệm vụ sau.
- Muốn thêm hoạt động mới vào danh mục thì chủ dự án phải đối chiếu mã và MET với pacompendium.com trước, giống S3-02.
