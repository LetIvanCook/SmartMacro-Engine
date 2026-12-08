# ADR 0004: API và tab Tiến trình (calories, macros, cân nặng)

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (F1)
- Liên quan: `docs/walkthroughs/2026-12-08_F1.md` (thực hiện và kiểm tra)

## 1. Bối cảnh

Người dùng ghi nhật ký bữa ăn theo ngày (`meal_logs`), đặt mục tiêu macro theo ngày (`daily_targets`) và ghi số đo cơ thể theo ngày (`user_body_metrics`). Trước F1, ứng dụng chỉ xem được từng ngày (`GET /api/meal-logs/summary`). Phần "Nhật ký bữa ăn và so sánh với mục tiêu" của luận văn (AGENTS.md §11, mục 2) cần nhìn được xu hướng theo nhiều ngày.

Ràng buộc của F1:
- không đổi schema, không tạo migration;
- không sửa các luồng đang chạy (đăng ký, nhật ký bữa ăn, tối ưu khẩu phần, gợi ý tập luyện);
- dùng lại cách tính tổng ngày đã có, không viết công thức dinh dưỡng mới.

## 2. Quyết định

### 2.1. API

`GET /api/progress?metric=calories|macros|weight&days=7|30|90`, có `[Authorize]`. userId lấy từ `ClaimTypes.NameIdentifier` giống các controller khác, không có trong URL.

- `metric` không phân biệt hoa thường. `metric` thiếu hoặc sai, hay `days` khác 7/30/90, thì service ném `ArgumentException` và `GlobalExceptionHandler` trả 400 `ProblemDetails`. `days` không phải số thì model binding trả 400 `ValidationProblemDetails`.
- Khoảng ngày là `[Today − (days − 1), Today]`, với `Today = IAppClock.Today` (giờ Việt Nam, xem PR3). Mỗi ngày đúng một điểm, xếp tăng dần.

### 2.2. Cấu trúc trả về (mở rộng được)

```
ProgressResponseDto { Metric, Days, From, To, Series[] }
ProgressSeriesDto   { Key, Unit, Target, Points[], Summary }
ProgressPointDto    { Date, Value?, Target? }
ProgressSummaryDto  { Average?, DaysWithData, DaysWithTarget, DaysWithinTarget?, TolerancePercent, ExcludesToday }
```

- `calories` trả 1 series (`kcal`); `macros` trả 3 series (`protein_g`, `carbs_g`, `fat_g`); `weight` trả 1 series (`weight_kg`).
- Thêm chỉ số sau này (nước, bước chân, giấc ngủ) chỉ cần thêm giá trị `metric` và `Key` mới. Client cũ không bị phá vì cấu trúc không đổi.

### 2.3. Ngày không có dữ liệu là `null`, không phải 0

- Calories/macros: ngày không có dòng `meal_logs` nào thì `Value = null`. Ngày có nhật ký mà tổng bằng 0 (ví dụ chỉ uống nước) thì `Value = 0`.
- Cân nặng: ngày không có dòng `user_body_metrics` thì `Value = null`. Không nội suy hay mang giá trị ngày trước sang.
- Lý do: 0 kcal nghĩa là "đã ghi và không ăn gì", còn `null` nghĩa là "không ghi". Gộp hai trường hợp sẽ kéo trung bình xuống sai và vẽ cột 0 gây hiểu nhầm.

### 2.4. Tổng theo ngày dùng lại quy tắc có sẵn

Tổng của ngày D = `Round2(Σ snapshot)` trên các dòng `meal_logs` của (user, D), với `Round2` làm tròn 2 chữ số `MidpointRounding.AwayFromZero`. Đây đúng là quy tắc của `MealLogService.GetDailySummaryAsync`.

`ProgressService` dùng **một** truy vấn lấy các dòng snapshot trong khoảng ngày rồi cộng trong bộ nhớ, thay vì gọi `GetDailySummaryAsync` 7–90 lần. `MealLogService` không bị sửa. Test `CaloriesAndMacros_MatchMealLogServiceDailySummary` đối chiếu hai cách cho cùng dữ liệu.

### 2.5. Mục tiêu hiệu lực theo từng ngày

Với mỗi ngày D, mục tiêu hiệu lực là `DailyTarget` có `TargetDate` lớn nhất mà ≤ D.

- Cài đặt: một truy vấn lấy các `DailyTarget` của user có `TargetDate ≤ To`, sắp tăng dần, rồi quét một lượt trong bộ nhớ (`ProgressService.ResolveEffectiveTargets`).
- Ngày trước mục tiêu đầu tiên: `Target = null`. Mục tiêu có ngày sau `To` bị bỏ qua.
- `ProgressSeriesDto.Target` là mục tiêu hiệu lực của ngày cuối khoảng (`To`), dùng để hiển thị "mục tiêu hiện tại".
- Biểu đồ vẽ mục tiêu thành đường bậc thang (`type="stepAfter"`); ngày có `Target = null` để trống.
- Cân nặng chưa có mục tiêu: `Target` luôn `null`.

**Phương án đã loại:**
- *Một mục tiêu hiện tại cho mọi ngày*: đơn giản hơn, nhưng sai khi người dùng đổi mục tiêu giữa khoảng. Những ngày cũ sẽ bị so với mục tiêu mà lúc đó chưa tồn tại.
- *Chỉ dùng mục tiêu đặt đúng ngày D (`TargetDate == D`)*: là cách Dashboard dùng cho "hôm nay". Nhưng người dùng thường không đặt mục tiêu mỗi ngày, nên phần lớn các ngày sẽ không có mục tiêu.

### 2.6. Đạt mục tiêu trong sai số 10%

Một ngày "đạt" khi |giá trị − mục tiêu của ngày đó| ≤ 10% × mục tiêu của ngày đó (`ProgressService.IsWithinTolerance`, có tính biên).

- `DaysWithTarget` (mẫu số) đếm các ngày được tính, có dữ liệu và có mục tiêu. Ngày không có mục tiêu không vào mẫu số.
- `DaysWithinTarget` là số ngày đạt trong `DaysWithTarget`; bằng `null` khi `DaysWithTarget = 0`.
- Mỗi series đếm riêng; với `macros` có ba bộ đếm cho protein, carbs, fat.
- **Ngưỡng 10% là lựa chọn thiết kế của chủ dự án (F1), không phải ngưỡng dinh dưỡng có nguồn khoa học.** Hằng số nằm ở `ProgressService.TolerancePercent` và được trả về trong `Summary.TolerancePercent`, để giao diện không tự giả định.

### 2.7. Ngày hôm nay

- **Calories, macros:** điểm của hôm nay vẫn có trong `Points` (để người dùng thấy đã ăn bao nhiêu), nhưng **không** được tính vào `Average`, `DaysWithData`, `DaysWithTarget`, `DaysWithinTarget`, vì ngày chưa kết thúc và tổng còn tăng. `Summary.ExcludesToday = true`, giao diện hiện chú thích "Thống kê không tính hôm nay (ngày chưa kết thúc)".
- **Cân nặng:** hôm nay được tính như mọi ngày khác (`ExcludesToday = false`), vì một lần cân là một giá trị đã hoàn tất.

### 2.8. Frontend

- Tab "5. Tiến trình" trong `DashboardPlaceholderPage.tsx`. Trang này chỉ thêm nút tab và chỗ gắn panel; toàn bộ logic nằm trong `components/progress/`.
- Thư viện biểu đồ: `recharts` 3.11.3 (MIT), cùng `react-is` là peer dependency của nó. Chủ dự án đã duyệt.
- Tab được tải lười bằng `React.lazy` + `Suspense`: recharts nằm trong chunk riêng `ProgressPanel-*.js` và chỉ tải khi mở tab. Số đo bundle trước và sau ghi trong walkthrough F1.
- Calories dùng biểu đồ cột; macros và cân nặng dùng đường nối thẳng (`linear`). Đường không nối qua ngày `null` (`connectNulls={false}`).

## 3. Hệ quả

- Không đổi schema, không có migration. `Program.cs` chỉ thêm một dòng `AddScoped<IProgressService, ProgressService>()`.
- Mỗi request đọc tối đa ba truy vấn nhỏ theo user: `meal_logs` trong khoảng, `daily_targets ≤ To`, hoặc `user_body_metrics` trong khoảng. Truy vấn `daily_targets` không giới hạn ngày đầu, nhưng mỗi user mỗi ngày có tối đa một dòng (`UQ_target_user_date`).
- Ngày hôm nay của calories/macros vẫn được vẽ dù là giá trị dở dang; người xem cần đọc chú thích.
- Chưa có cân nặng mục tiêu, nên series `weight_kg` không có đường mục tiêu và không có "đạt X/Y ngày".
- Frontend chưa có test tự động (repo chưa cài Vitest); phần giao diện được kiểm bằng Edge headless trong walkthrough F1.

## 4. Cập nhật F1b (2026-12-08): thêm nước, bước chân, giấc ngủ

Liên quan: `0005-daily-log.md` (nguồn dữ liệu), `docs/walkthroughs/2026-12-08_F1b.md`. Các mục 1–3 giữ nguyên làm hồ sơ F1; mục này bổ sung cho ba chỉ số mới, và giải quyết việc để sau đã ghi ở mục 4 của ADR nhật ký hằng ngày.

### 4.1. API và dữ liệu

`metric` nhận thêm `water`, `steps`, `sleep` (tổng cộng 6 giá trị; thông báo 400 liệt kê đủ cả 6). `days`, phân quyền, cấu trúc DTO và hành vi của `calories`, `macros`, `weight` không đổi. Không đổi schema.

| `metric` | `Key` | `Unit` | Giá trị của ngày D | `Value = null` khi | Thống kê tính hôm nay |
|---|---|---|---|---|---|
| `water` | `water_ml` | `ml` | Tổng `water_logs.amount_ml` của D | D không có lần uống nào | Không |
| `steps` | `steps` | `bước` | `daily_checkins.steps` của D | Không có dòng, hoặc `steps` null | Không |
| `sleep` | `sleep_hours` | `giờ` | `sleep_minutes / 60`, làm tròn 2 chữ số AwayFromZero | Không có dòng, hoặc `sleep_minutes` null | **Có** |

- Giá trị 0 do người dùng nhập là `0`, khác với `null` (cùng quy ước mục 2.3).
- Giấc ngủ được ghi cho **ngày thức dậy** (quy ước F2), nên không dời ngày khi đọc.
- **Hôm nay:** nước và bước chân còn cộng dồn trong ngày nên bị loại khỏi thống kê (`ExcludesToday = true`), giống calories. Giờ ngủ đêm qua đã xong nên được tính (`ExcludesToday = false`), giống cân nặng.
- **Không có mục tiêu:** `Target = null` ở series và mọi điểm, `DaysWithTarget = 0`, `DaysWithinTarget = null`. Chưa có nguồn khoa học đã xác minh để đặt mục tiêu (ADR nhật ký hằng ngày, mục 1). `TolerancePercent` vẫn trả 10 vì là trường có sẵn của DTO, giao diện không dùng.
- Mỗi chỉ số đúng **một truy vấn**, lọc theo user id lấy từ JWT và khoảng `[From, To]`.

### 4.2. Cộng nước trên SQL, khác cách cộng calories

Nước được cộng bằng `GROUP BY log_date` + `SUM(amount_ml)` ngay trên SQL, trong khi calories/macros cộng trong bộ nhớ (mục 2.4).

- Calories/macros cộng các cột `decimal` rồi làm tròn, và phải khớp tuyệt đối với `MealLogService.GetDailySummaryAsync`, nơi cộng trong bộ nhớ. Cộng cùng một cách là để hai nơi không bao giờ lệch nhau.
- `amount_ml` là **số nguyên**: tổng trên SQL là chính xác, không có bước làm tròn nào. Cộng trên SQL chỉ trả tối đa một dòng mỗi ngày, trong khi số lần uống mỗi ngày không bị giới hạn.

### 4.3. Giao diện

- Bộ chọn chỉ số có thêm "Nước", "Bước chân", "Giấc ngủ" và được cho xuống dòng để vừa màn hình 390px. Cả ba vẽ cột.
- Thẻ tóm tắt chỉ có trung bình và số ngày có dữ liệu, không có "Mục tiêu hiện tại" hay "đạt X/Y ngày".
- Ghi chú dưới biểu đồ nói rõ đây là dữ liệu nhập tay; với giấc ngủ thêm câu "Giờ ngủ tính cho ngày thức dậy".
- **Giấc ngủ:** thẻ tóm tắt đổi trung bình từ giờ thập phân sang giờ + phút, làm tròn đến phút (7,33 → "7 giờ 20 phút"). Trục và tooltip giữ 1 chữ số thập phân ("7,3 giờ"). API không đổi.

### 4.4. Hệ quả

- `Average` của giấc ngủ là trung bình của các **giá trị ngày đã làm tròn 2 chữ số**, giống mọi series khác. Vì vậy số phút hiển thị có thể lệch 1 phút so với trung bình tính thẳng từ phút. Ví dụ hai đêm 440 và 441 phút: giao diện hiện 7 giờ 20 phút, trung bình theo phút là 440,5.
- Ba chỉ số mới đọc `water_logs` và `daily_checkins`, nên cần migration `AddDailyLogs`. Theo xác nhận của chủ dự án ngày 2026-12-08, Azure đã có migration này (F2 đã deploy).
