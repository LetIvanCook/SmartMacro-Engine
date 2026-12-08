# ADR 0007: Đề xuất mục tiêu macro từ mục tiêu năng lượng

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (F5)
- Liên quan: ADR 0002 (`0002-workout-suggestions.md`, cách tính E), ADR 0005 (`0005-onboarding-and-profile-whitelist.md`, wizard đăng ký), `docs/walkthroughs/2026-12-08_F5.md`

## 1. Bối cảnh

Người dùng tự nhập mục tiêu ngày (`POST`/`PUT /api/daily-targets`: kcal, protein, tinh bột, chất béo). Ứng dụng đã tính được mục tiêu năng lượng hôm nay E (`GET /api/workout-suggestions/today`, ADR 0002) nhưng chưa gợi ý cách chia E thành ba chất đa lượng. Người dùng mới thường không biết nhập bao nhiêu gam.

Ràng buộc của F5 (buổi demo sáng hôm sau):
- không đổi schema, không migration, không thêm package;
- không sửa `EnergyCalculator`, `EnergyRuleConstants`, `WorkoutSuggestionEngine`, công thức BMR/TDEE/E, luồng đăng ký hay đăng nhập;
- đề xuất **chỉ là gợi ý**: không có gì tự ghi vào DB; người dùng vẫn tự đặt và tự lưu mục tiêu như trước.

## 2. Quyết định

### 2.1. Đầu vào: dùng lại, không tính lại

`NutritionTargetService` gọi `IWorkoutSuggestionService.GetTodayAsync(userId)` và lấy:
- `EnergyGoalKcal` (E) và `EnergyGoalSource` (`daily_target` | `tdee_rule`);
- `Profile.WeightKg` (cân nặng mới nhất ≤ hôm nay), `Profile.ActivityLevel`, `Profile.GoalType`.

Hệ quả (chủ dự án đã duyệt):
- **Hôm nay đã có DailyTarget thì E = `TargetKcal` của chính mục tiêu đó.** Khi đó đề xuất chỉ chia lại số kcal người dùng đã đặt. Giao diện ghi rõ nguồn: "Chia theo mục tiêu năng lượng bạn đã đặt hôm nay (X kcal)" hoặc "Dựa trên mục tiêu năng lượng tính từ TDEE (X kcal)".
- Khi endpoint gợi ý bài tập trả `not_applicable` (thiếu chiều cao, tuổi ngoài 19–59, hồ sơ không hợp lệ), E = null và F5 trả "chưa đủ dữ liệu" kèm lý do của endpoint đó.
- Chưa có số đo nào thì `GetTodayAsync` ném 404. Service kiểm tra trước và trả "chưa đủ dữ liệu", để không bắt nhầm 404 "không tìm thấy người dùng".

### 2.2. Quy tắc (con số do chủ dự án đã xác minh nguồn)

| Bước | Quy tắc | Nguồn |
|---|---|---|
| Protein | sedentary, light: **0,8 g/kg** | Mức RDA protein cho người trưởng thành của IOM |
| | moderate, heavy, athlete: **1,6 g/kg**; riêng goal `cutting`: **2,0 g/kg** | Trong khoảng 1,4–2,0 g/kg của ISSN Position Stand (Jäger và cộng sự, 2017) |
| Chất béo | **25% E**, đổi sang gam: chia 9 | Mức tối đa theo khuyến nghị của Bộ Y tế cho người Việt Nam; nằm trong AMDR 20–35% của IOM |
| Tinh bột | Phần năng lượng còn lại, chia 4 | |
| Trần protein | Protein > 35% E thì hạ xuống **đúng 35% E** | AMDR protein 10–35% của IOM |
| Kiểm tra tinh bột | Ngoài 45–65% E thì thêm cảnh báo tiếng Việt, **không chặn** | AMDR carbohydrate 45–65% của IOM |
| Thiếu dữ liệu | Không có cân nặng hoặc E: `insufficient_data` kèm hướng dẫn, không trả con số | |

**Lựa chọn thiết kế** (không phải con số của nguồn):
- Chọn 1,6 và 2,0 trong khoảng 1,4–2,0 g/kg của ISSN; cách ánh xạ 5 mức vận động vào hai nhóm (0,8 và 1,6/2,0).
- `sedentary`/`light` kèm `cutting` vẫn dùng 0,8 g/kg (quy tắc chỉ nâng lên 2,0 cho nhóm moderate trở lên). Thẻ đề xuất hiện thêm dòng: "Mức 0,8 g/kg là mức khuyến nghị tối thiểu cho người trưởng thành; nếu bạn tập luyện thường xuyên, hãy cập nhật mức vận động."
- Protein đúng bằng 35% E thì **không** bị hạ (chỉ hạ khi lớn hơn).
- Không áp cận dưới 10% cho protein và không kiểm tra cận dưới 20% cho chất béo (chất béo luôn là 25%). Protein dưới 10% E (ví dụ 0,8 g/kg với E cao) không bị cảnh báo.

### 2.3. Làm tròn
- Gam làm tròn đến số nguyên, nửa lên (`MidpointRounding.AwayFromZero`).
- Phần trăm tính trên giá trị **chưa** làm tròn gam (nên tổng đúng 100%), rồi làm tròn 1 chữ số thập phân. Cảnh báo tinh bột so sánh trên giá trị chưa làm tròn.
- Vì gam đã làm tròn, kcal tính ngược từ gam (4/9/4) có thể lệch E vài kcal.
- Nút "Dùng đề xuất" điền kcal = E làm tròn đến số nguyên.

### 2.4. Code
- `Engines/MacroRecommendationEngine.cs`: hàm thuần (không DB, không đồng hồ), hằng số và nguồn ở `MacroRecommendationConstants`. Không đặt vào `EnergyRuleConstants`.
- `GET /api/nutrition-targets/recommendation`, `[Authorize]`, user từ `ClaimTypes.NameIdentifier`. Luôn 200; `status` là `ok` hoặc `insufficient_data`. Response gồm E và nguồn, hệ số g/kg, cờ `proteinCapped`, gam và % của từng chất, `notes`, `warnings`, `disclaimer`, `sources`.
- Frontend:
  - `components/nutrition/MacroRecommendationCard.tsx`: chỉ hiển thị số máy chủ trả, không tính lại.
  - Wizard đăng ký: màn hình tóm tắt hiện thẻ đề xuất nếu gọi được; lỗi thì bỏ qua.
  - Dashboard: nút "Dùng đề xuất" (`components/targets/UseRecommendationButton.tsx`) điền sẵn form mục tiêu ngày; người dùng vẫn phải bấm lưu. `DashboardPlaceholderPage.tsx` chỉ thêm 1 import và 1 dòng JSX.

## 3. Phương án đã loại
- **Tính E lại trong F5**: trùng logic với ADR 0002 và có thể lệch số giữa hai màn hình.
- **Tự tạo DailyTarget từ đề xuất**: trái ràng buộc "chỉ là gợi ý, không tự ghi DB".
- **Bắt `NotFoundException` từ `GetTodayAsync`**: lẫn trường hợp chưa có số đo với không tìm thấy người dùng.

## 4. Nguồn

- Institute of Medicine. *Dietary Reference Intakes for Energy, Carbohydrate, Fiber, Fat, Fatty Acids, Cholesterol, Protein, and Amino Acids (Macronutrients)*. Washington, DC: The National Academies Press. RDA protein 0,8 g/kg/ngày cho người trưởng thành; AMDR protein 10–35%, chất béo 20–35%, carbohydrate 45–65% năng lượng. Năm in của bản chủ dự án dùng: **chưa xác định trong repo** (cần chủ dự án ghi).
- Jäger R và cộng sự. International Society of Sports Nutrition Position Stand: protein and exercise. *J Int Soc Sports Nutr*. 2017;14:20. doi:10.1186/s12970-017-0177-8. Khoảng 1,4–2,0 g/kg/ngày cho người tập luyện.
- Bộ Y tế, khuyến nghị cho người Việt Nam: chất béo tối đa 25% năng lượng. Tên văn bản, số hiệu và năm: **chưa xác định trong repo** (chủ dự án đã xác minh nguồn, cần ghi đủ trích dẫn).
- E: ADR 0002 (Mifflin-St Jeor, PAL theo FAO/WHO/UNU 2004, thâm hụt 500 kcal theo AHA/ACC/TOS 2013).

## 5. Hệ quả
- Không đổi schema, không migration, không thêm package.
- Mọi con số nằm ở một chỗ (`MacroRecommendationConstants`) và có test tính tay (`MacroRecommendationEngineTests`).
- Đổi quy tắc E ở ADR 0002 sẽ tự động đổi đề xuất macro.
- Giới hạn: không xét bệnh lý, mang thai, tuổi vị thành niên hay người cao tuổi (tuổi ngoài 19–59 đã cho E = null nên ra `insufficient_data`); thẻ luôn có lời miễn trừ.
