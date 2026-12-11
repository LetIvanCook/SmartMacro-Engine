---
updated: 2026-12-11
latest_task: F5 (feature/f5-macro-recommendation)
health: YELLOW
---
# Trạng thái dự án: SmartMacro Engine

> File này chỉ giữ **trạng thái hiện tại**, cần ngắn (khoảng 1–2 trang). Chi tiết từng task nằm ở `docs/walkthroughs/`, nhật ký ở `HISTORY.md`, lý do thiết kế ở `docs/decisions/`.
> Bản đầy đủ trước khi rút gọn (khảo sát 2026-10-31 và các mục "Cập nhật" FIX-01 → F5): `docs/status/archive/PROJECT_STATUS_2026-10-31_to_2026-12-08.md`.
> Cách cập nhật cuối task: **sửa** các mục bên dưới cho đúng hiện trạng (thêm dòng vào bảng tính năng, đóng/thêm backlog). Không nối thêm đoạn "Cập nhật" dài.

## 1. Sức khỏe kỹ thuật (lần kiểm tra gần nhất: F5)

| Hạng mục | Kết quả | Nguồn |
|---|---|---|
| Build backend | `0 Warning(s)` | walkthrough F5 |
| Test backend | `720/720` pass | walkthrough F5 |
| EF `has-pending-model-changes` | sạch | walkthrough F5 |
| Frontend `lint` / `tsc` / `build` | exit 0; bundle chính 579,78 kB (> 500 kB) | walkthrough F5 |
| Test frontend | chưa có (không có script `test`) | `SmartMacro.Web/package.json` |
| `npm audit` | 2 lỗ hổng `react-router`/`react-router-dom` (1 high, 1 moderate), ghi nhận ở F1, chưa thấy ghi đã sửa | walkthrough F1 |
| NuGet vulnerable | 0 (tại UPG-01) | walkthrough UPG-01 |

## 2. Tính năng đã có

| Mảng | Task | ADR |
|---|---|---|
| Tối ưu khẩu phần LP (OR-Tools GLOP), Auth JWT + refresh token, CRUD cơ bản | Phase 1–4 (v1.0.0) | — |
| Nhật ký bữa ăn (snapshot macro) | S1-01 | — |
| Ngày theo giờ Việt Nam (`IAppClock`) | PR3 | — |
| Thực phẩm VTN-FCT 2007 (114 món) | S2-01 | 0001 |
| Thực phẩm USDA (377 mục, seeder) | S2-02 | 0003 |
| Gợi ý bài tập (BMR/TDEE, MET, luật R0–R7) + panel dashboard | S3-02, S3-03 | 0002 |
| Sẵn sàng Azure + workflow deploy thủ công | D0-01 | — |
| Kiểm tra quyền sở hữu, thứ tự middleware log | SEC-01 | — |
| Tab Tiến trình (calories, macros, cân nặng, nước, bước, ngủ) | F1, F1b | 0004 |
| Wizard đăng ký 4 bước + whitelist hồ sơ | F4 | 0005-onboarding |
| Nhật ký hằng ngày (nước, bước chân, giấc ngủ) | F2 | 0005-daily-log |
| Nhật ký bài tập Cardio/Strength | F3 | 0006 |
| Đề xuất macro từ năng lượng E | F5 | 0007 |
| AI Competitor Research (module phụ, mặc định tắt) | trước P0 | — |

Đối chiếu với trọng tâm luận văn (`AGENTS.md` §11): mục 1–3 đã có code. Mục 4 (đánh giá thực nghiệm: so sánh baseline, khảo sát người dùng) chưa có mục nào trong file trạng thái.

## 3. Môi trường triển khai

- `main`: vẫn là bản v1.0.0 (2026-08-21). **Chưa phát hành `develop` → `main`** sau REL-01 (chủ dự án xác nhận 2026-12-11).
- Azure (theo xác nhận của chủ dự án ngày 2026-12-08): đã nạp VTN và USDA, đã tắt `Database__SeedReferenceData`.
- Azure SQL có đủ 8/8 migration của repo, mới nhất `20261208065045_AddExerciseLogs`, tất cả `ProductVersion` 10.0.15 (truy vấn `__EFMigrationsHistory` ngày 2026-12-11).
- Azure, **chưa xác nhận**: 34 món `system_verified` chưa có trên Azure; tzdata trên App Service Linux; trạng thái frontend trên Vercel.

## 4. Backlog còn mở

**Đúng đắn / dữ liệu**
- `MealLogService.UpdateMealLogAsync` tính lại snapshot từ giá trị `Food` hiện tại (ghi từ S2-01, REL-01).
- Hai request `PUT` đồng thời cùng ngày có thể trả 500: `/api/body-metrics/{date}` và `/api/daily-checkins/{date}`.
- `PUT /api/users/{id}` chưa áp whitelist hồ sơ; dữ liệu cũ có giá trị sai (như `'string'`) chưa được rà.
- Wizard thử lại với ngày hôm trước dựa vào chữ "tương lai" trong thông điệp của `BodyMetricService`.
- Bài tập ghi khi chưa có cân nặng giữ kcal `null` vĩnh viễn (không có endpoint sửa).
- Protein dưới 10% E chưa có cảnh báo; tuổi ngoài 19–59 cho E = null nên không có đề xuất macro.

**API / bảo mật**
- Chưa có phân quyền admin cho danh mục thực phẩm dùng chung (`PUT`/`DELETE` đang bị chặn hoàn toàn); `FoodService.CreateFoodAsync` chưa ghi `CreatedBy`.
- `PUT /api/foods/{id}` và `/api/food-categories/{id}` với body sai trả 400 thay vì 403.
- `GlobalExceptionHandler` trả Content-Type `application/json` thay vì `application/problem+json`.
- 2 lỗ hổng npm `react-router`/`react-router-dom`.

**Nguồn dữ liệu và trích dẫn (quan trọng cho luận văn)**
- Nguồn và giấy phép bộ USDA, nguồn của 34 món `system_verified`: chưa xác định. Ánh xạ 19 → 4 danh mục USDA để sau (ADR 0003).
- Năm in trích dẫn AHA/ACC/TOS; trích dẫn đầy đủ khuyến nghị chất béo 25% của Bộ Y tế và năm in tài liệu DRI của IOM.
- Thêm hoạt động Compendium cần chủ dự án đối chiếu mã và MET trước.
- Chương 3 cần chỉnh theo thiết kế mới, kể cả tập giá trị (`very_active`, `cut`/`maintain`/`bulk`/`recomp` khác code).

**Frontend**
- Chưa có test tự động; `DashboardPlaceholderPage.tsx` còn lớn; bundle > 500 kB.
- Nút "Đăng xuất" ở màn hình hẹp thiếu `title`/`aria-label`; nút "Nạp dữ liệu mẫu (Demo Seed)" bị ngắt dòng ở 390px.

**Tính năng để sau**
- Workout Routine; biểu đồ bài tập trên trang Tiến trình.

**Repo / tài liệu**
- 7 test trong `ResearchIntegrationTests.cs` còn dùng `AddSingleton<IOptions<ResearchOptions>>`.
- Hai ADR cùng số 0005.
- README thiếu nhiều endpoint; `CONTRIBUTING.md` lỗi thời.
- Script EF sinh cho `AddFoodSourceReference` không chạy được nguyên batch bằng `sqlcmd` (không ảnh hưởng `Migrate()`).

## 5. Cần chủ dự án quyết định / kiểm tra

1. Khi nào phát hành `develop` → `main` (REL-01 đã chuẩn bị, chưa thực hiện).
2. Nguồn và giấy phép bộ USDA và 34 món `system_verified`.
3. Kế hoạch cho mục 4 của luận văn (đánh giá thực nghiệm).
