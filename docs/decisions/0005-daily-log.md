# ADR 0005: Nhật ký hằng ngày nhập tay (nước, bước chân, giờ ngủ)

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (F2)
- Liên quan: `docs/walkthroughs/2026-12-08_F2.md` (thực hiện, kiểm tra, script SQL cho Azure)

## 1. Bối cảnh

Người dùng muốn ghi lại lượng nước uống, số bước chân và giờ ngủ mỗi ngày. Trước F2, repo chưa có chỗ lưu các số liệu này. Bảng `activity_logs` có từ `InitialCreate` nhưng chưa được dùng và có thể dành cho nhiệm vụ ghi bài tập sau này, nên F2 không dùng lại bảng đó.

Ràng buộc của F2:
- chỉ **thêm** bảng, không sửa bảng cũ; một migration duy nhất `AddDailyLogs`;
- dữ liệu do người dùng **nhập tay**, không đọc từ thiết bị đeo hay điện thoại;
- user lấy từ JWT, ngày nghiệp vụ lấy từ `IAppClock` (giờ Việt Nam);
- không đặt mục tiêu nước, vì chưa có nguồn khoa học đã xác minh.

## 2. Quyết định

### 2.1 Schema (migration `AddDailyLogs`)

**`water_logs`**: mỗi lần uống là một dòng, một ngày có nhiều dòng.

| Cột | Kiểu |
|---|---|
| `water_log_id` | `bigint identity`, PK |
| `user_id` | `bigint NOT NULL`, `FK_water_user` → `users.user_id`, `ON DELETE CASCADE` |
| `log_date` | `date NOT NULL` |
| `amount_ml` | `int NOT NULL` |
| `created_at` | `datetime2(3) NOT NULL`, default `sysdatetime()`; service gán giờ UTC |

Index: `IX_water_user_date (user_id, log_date)`.

**`daily_checkins`**: một dòng mỗi người mỗi ngày.

| Cột | Kiểu |
|---|---|
| `checkin_id` | `bigint identity`, PK |
| `user_id` | `bigint NOT NULL`, `FK_daily_checkins_user` → `users.user_id`, `ON DELETE CASCADE` |
| `checkin_date` | `date NOT NULL` |
| `steps` | `int NULL` |
| `sleep_minutes` | `int NULL` |
| `created_at`, `updated_at` | `datetime2(3) NOT NULL`, default `sysdatetime()`; service gán giờ UTC (không dùng trigger) |

Index: `UQ_daily_checkins_user_date (user_id, checkin_date)` unique.

Các quy ước được giữ nguyên:
- **Xóa user**: mọi bảng thuộc user hiện có (`meal_logs`, `daily_targets`, `user_body_metrics`, `user_food_inventory`, `activity_logs`, `user_training_schedule`, `macro_adjustment_rules`, `refresh_tokens`) đều dùng `ON DELETE CASCADE`, và `UserService.DeleteUserAsync` xóa cứng. Hai bảng mới làm giống vậy.
- **Không dùng CHECK constraint**: repo không có CHECK nào, giới hạn giá trị nằm trong service.
- **Không thêm navigation vào `User`**: cấu hình `HasOne<User>().WithMany()`, nên bảng và model `users` không đổi.

### 2.2 API

| Phương thức | Route | Kết quả |
|---|---|---|
| `GET` | `/api/water-logs?date=` | 200 `{ date, totalMl, items[] }`. Không truyền `date` thì lấy hôm nay. `items` sắp theo thời điểm ghi |
| `POST` | `/api/water-logs` body `{ amountMl, logDate? }` | 201. Không gửi `logDate` thì lấy hôm nay |
| `DELETE` | `/api/water-logs/{id}` | 204. Không tồn tại **hoặc của người khác** thì 404, theo quy ước của `MealLog` |
| `GET` | `/api/daily-checkins?date=` | 200 `{ date, steps, sleepMinutes }`. Chưa nhập thì hai trường là `null` (không trả 404) |
| `PUT` | `/api/daily-checkins/{date}` body `{ steps, sleepMinutes }` | 200. Ghi đè **cả hai** trường |

- Không có `userId` trong URL. Lỗi trả `ProblemDetails` qua `GlobalExceptionHandler` có sẵn (`ArgumentException` → 400, `NotFoundException` → 404), không thêm loại exception mới.
- `createdAt` trả về dạng UTC có hậu tố `Z`; giao diện hiển thị theo giờ của trình duyệt.

### 2.3 Quy tắc

Các giới hạn sau là **lựa chọn thiết kế** để chặn lỗi nhập liệu, **không phải** ngưỡng y khoa hay khuyến nghị:

| Giá trị | Khoảng hợp lệ |
|---|---|
| Mỗi lần uống | 1–5000 ml |
| Bước chân | 0–100000 |
| Giờ ngủ | 0–1440 phút |
| Ngày | Từ 2020-01-01 (cùng mốc với `MealLogService.MinLogDate`) đến hôm nay theo `IAppClock.Today` |

- Ngày tương lai trả 400 ở **mọi** endpoint, kể cả `GET`.
- **Giờ ngủ tính cho ngày thức dậy**: giấc ngủ đêm 7 rạng sáng 8 ghi vào ngày 8. Giao diện ghi là "Giờ ngủ đêm qua".
- **`PUT` ghi đè cả hai trường**: trường `null` nghĩa là xóa giá trị đó. Gửi cả hai `null` là xóa dữ liệu của ngày, vẫn trả 200. Nếu ngày đó chưa có dòng nào thì không tạo dòng rỗng.
- **Giao diện luôn gửi đủ hai trường**, lấy từ form đã điền sẵn bằng `GET`, nên lưu một trường không làm mất trường kia. Khi chưa tải xong hoặc tải lỗi, nút lưu bị khóa.
- **Không có mục tiêu nước**: chỉ hiện tổng ml trong ngày.

## 3. Phương án đã cân nhắc

| Chủ đề | Phương án chọn | Phương án loại và lý do |
|---|---|---|
| Lưu nước | Mỗi lần uống một dòng | Một tổng mỗi ngày: không xóa được một lần ghi nhầm, không có danh sách |
| Tên bảng bước/ngủ | `daily_checkins` | `daily_activity`: dễ nhầm với `activity_logs` có sẵn |
| `GET` ngày chưa nhập | 200 với `null` | 404: giao diện phải phân biệt "chưa nhập" với lỗi, phức tạp hơn mà không có lợi |
| `PUT` cả hai `null` | 200, xóa dữ liệu ngày | 400: người dùng không có cách xóa dữ liệu đã nhập |
| Ràng buộc giá trị | Trong service | CHECK trong DB: repo chưa dùng ở đâu; thêm vào sẽ là quy ước mới |
| Dùng `activity_logs` | Không | Bảng có ý nghĩa "bài tập" (tên, phút, kcal), không hợp cho bước/ngủ |

## 4. Hệ quả

- **Deploy Azure**: phải chạy script SQL idempotent của `AddDailyLogs` **trước**, rồi mới deploy code (Azure tắt `Database:AutoMigrateOnStartup`). Script và các bước nằm trong walkthrough F2. Chạy script trước là an toàn vì code cũ không đọc hai bảng mới.
- **Trang Tiến trình** (F1) chưa có biểu đồ nước, bước chân, giờ ngủ; đây là nhiệm vụ sau.
- **Hai `PUT /api/daily-checkins/{date}` đồng thời** cho cùng một ngày có thể vi phạm unique index và trả 500. Rủi ro này giống backlog của `PUT /api/body-metrics/{date}`; ghi backlog, chưa xử lý.
- Giới hạn ở mục 2.3 không có nguồn khoa học; nếu luận văn dùng các số liệu này để phân tích thì cần nêu rõ chúng chỉ là giới hạn nhập liệu.
