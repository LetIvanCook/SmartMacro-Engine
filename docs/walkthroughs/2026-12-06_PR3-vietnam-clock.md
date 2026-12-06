# Walkthrough: PR3 — Dùng giờ Việt Nam cho ngày nghiệp vụ

- Ngày/giờ: 2026-12-06
- Nhánh: `fix/utc-vietnam-clock`
- PR (nếu có): https://github.com/LetIvanCook/SmartMacro-Engine/pull/36
- Trạng thái: HOÀN THÀNH (chờ CI và chủ dự án duyệt)

## 1. Mục tiêu của phiên
API chạy trên Azure (UTC) nhưng người dùng ở UTC+7, nên từ 00:00 đến 06:59 giờ Việt Nam "hôm nay" của server là ngày hôm trước. Thay mọi `DateTime.Now/Today` dùng cho ngày nghiệp vụ bằng một đồng hồ có múi giờ Việt Nam (căn cứ `docs/walkthroughs/2026-12-05_D0-01-step0.md` mục 7).

## 2. Đã làm
- Thêm `IAppClock` (`UtcNow`, `Now`, `Today` kiểu `DateOnly`) và `AppClock` (dựa trên `TimeProvider` + `TimeZoneInfo`; mặc định `Asia/Ho_Chi_Minh`, fallback `SE Asia Standard Time`; ghi đè bằng `App:TimeZoneId`; id sai thì ném `InvalidOperationException` nêu tên khóa). Không thêm package.
- Đăng ký DI qua `AddAppClock(...)` (singleton) và resolve một lần ngay sau `builder.Build()` (sau `EnsureValid`, trước migrate) để thiếu múi giờ làm app dừng lúc khởi động.
- Thay 12 vị trí trong `DailyTargetService`, `DashboardService`, `InventoryService`, `MealLogService`, `OptimizationService`. `MealLogService.ValidateLogDate` giữ nguyên khoảng cho phép (từ `MinLogDate` đến hôm nay + 1 ngày), chỉ tính "hôm nay" theo ngày Việt Nam (đổi từ `static` sang instance).
- `CreatedAt` (DailyTarget, MealLog) và `UpdatedAt` (Inventory) lưu `IAppClock.UtcNow`.
- Test: `FakeTimeProvider` tự viết, `TestClock` (đồng hồ thật giờ Việt Nam cho test không cố định giờ), `AppClockTests`, `VietnamClockBoundaryTests`; chuyển các test hiện có sang lấy "hôm nay" từ `TestClock`.
- Sửa comment XML nhắc `DateTime.Now`.

## 3. Commit
| SHA | Thông điệp | File |
|---|---|---|
| be19bb3 | feat(time): add IAppClock using Vietnam time zone | `IAppClock.cs`, `AppClock.cs`, `Program.cs`, `appsettings.json`, `FakeTimeProvider.cs`, `AppClockTests.cs` |
| a5170d6 | fix(time): use Vietnam time zone for business dates | 5 service, `AppClockServiceCollectionExtensions.cs`, `Program.cs`, DTO/interface comment, `TestClock.cs`, test hiện có |
| 138de3b | test(time): add Vietnam-midnight boundary tests for services | `VietnamClockBoundaryTests.cs` |

## 4. Kiểm tra thực tế
| Lệnh | Kết quả (nguyên văn) |
|---|---|
| `dotnet build SmartMacroEngine.slnx --configuration Release` | `0 Warning(s)` / `0 Error(s)` |
| `dotnet test SmartMacroEngine.slnx --configuration Release` | `Passed!  - Failed:     0, Passed:   279, Skipped:     0, Total:   279` (260 cũ + 5 `AppClock` + 2 đăng ký + 12 biên) |
| `dotnet tool run dotnet-ef migrations has-pending-model-changes` | `No changes have been made to the model since the last migration.` |
| `git grep -n -E "DateTime\.(Now\|Today)" -- SmartMacro.Api` | không có kết quả |
| `git grep -n -E "DateTime\.(Now\|Today\|UtcNow)" -- SmartMacro.Api/Services` | chỉ còn `DateTime.UtcNow` ở `AuthService.cs` (50, 51, 66, 67, 108, 109, 139, 178, 188, 189, 217), `CompetitorResearchBackgroundService.cs:161`, `CompetitorResearchHistoryStore.cs:77`, `CompetitorResearchService.cs:115`, `FoodService.cs:90` (xem mục 5). `AppClock` dùng `TimeProvider.GetUtcNow()` nên không xuất hiện. |
| Chạy tay Development (`Database__AutoMigrateOnStartup=false`, chỉ gọi `/health`) | `health: 200 Healthy`. KHÔNG gọi API "theo hôm nay" bằng tay vì cần DB và đăng nhập thật; đã có test tích hợp (`MealLogsIntegrationTests`, ...) chạy qua HTTP với SQLite in-memory. |
| Chạy tay Production, múi giờ sai | xem bên dưới |

Chạy tay đường khởi động (`ASPNETCORE_ENVIRONMENT=Production`, `Jwt__Key` ngẫu nhiên 64 ký tự base64, `ConnectionStrings__DefaultConnection=Server=tcp:invalid.example,1433;Initial Catalog=x;User ID=x;Password=x;Encrypt=True;`, `App__TimeZoneId=Khong/Ton_Tai`, chạy `dotnet SmartMacro.Api.dll` bản Release). Kết quả (một dòng log JSON, cắt phần stack):

```
{"Timestamp":"2026-12-06T16:22:50.3388698+07:00","Level":"Fatal","MessageTemplate":"Host terminated unexpectedly","Exception":"System.InvalidOperationException: Cấu hình App:TimeZoneId không hợp lệ: 'Khong/Ton_Tai'.\r\n ---> System.TimeZoneNotFoundException: The time zone ID 'Khong/Ton_Tai' was not found on the local computer.\r\n   at System.TimeZoneInfo.FindSystemTimeZoneById(String id)\r\n   at SmartMacro.Api.Services.AppClock.ResolveTimeZone(String id) ... AppClock.cs:line 35 ... Program.cs:line 260", "Properties":{"MachineName":"DESKTOP-7JD2SCS","EnvironmentName":"Production","Application":"SmartMacroEngine"}}
EXIT=1
```

Đúng kỳ vọng: thoát mã `1`, thông báo nêu `App:TimeZoneId`, chỉ có một dòng log, không có dòng "Starting SmartMacro API host" và không có log kết nối DB. Biến môi trường tạm đã được xóa khỏi phiên (xác nhận `Jwt__Key` rỗng sau đó).

## 5. Quyết định kỹ thuật và lý do
- **`Today` kiểu `DateOnly`**: mọi service đã dùng `DateOnly.FromDateTime(...)`, nên mỗi chỗ đổi chỉ là thay một biểu thức.
- **Phạm vi `DateTime.UtcNow`**: chỉ chuyển sang `IAppClock.UtcNow` các giá trị thuộc 5 service nghiệp vụ trên. `AuthService` (hạn token, `RevokedAt`), `FoodService.CreatedAt`, `Competitor*` (`AnalyzedAtUtc`, lịch chạy nền) đã là UTC đúng nghĩa và không liên quan "ngày nghiệp vụ", nên giữ nguyên để PR gọn; đồng ý với chủ dự án. Nếu muốn mọi thời điểm đi qua `IAppClock` (để test được) thì làm PR riêng.
- **CreatedAt/UpdatedAt**: phân tích nơi dùng: frontend (`SmartMacro.Web/src`) chỉ khai báo `createdAt` trong `macro.types.ts`, `mealLog.types.ts`, không hiển thị hay sắp xếp ở đâu. Phía API chỉ `MealLogService` sắp xếp theo `CreatedAt` trong cùng một ngày (`OrderBy(m => m.CreatedAt)`). Vì vậy đổi sang UTC không ảnh hưởng giao diện hiện tại. Lưu ý: DTO trả `DateTime` không có hậu tố `Z`; nếu sau này frontend hiển thị giờ thì phải xử lý đây là UTC.
- **Dữ liệu cũ**: dòng cũ lưu giờ cục bộ (do `DateTime.Now`), dòng mới lưu UTC, nên có thể lệch tối đa 7 giờ khi trộn (ảnh hưởng duy nhất: thứ tự sắp xếp trong cùng một ngày ở MealLog). Theo chủ dự án, Azure SQL đang rỗng và dữ liệu cũ chỉ là dòng demo ở DB dev local, nên không đề xuất và không viết migration dữ liệu.
- **Lỗi ở client, chưa sửa**: `SmartMacro.Web/src/pages/DashboardPlaceholderPage.tsx:82-84` tính ngày bằng `new Date().toISOString().split("T")[0]` (ngày UTC), nên từ 00:00 đến 06:59 giờ Việt Nam client vẫn gửi ngày hôm trước. `MealLogPanel.tsx:19` dùng ngày cục bộ trình duyệt nên đúng. AGENTS.md cấm thêm logic vào `DashboardPlaceholderPage.tsx`; chủ dự án quyết định xử lý ở S3.
- **Test đường khởi động**: `WebApplicationFactory` không bao phủ được vì `Program.cs` bắt exception trong khối `try`; test đăng ký kiểm tra DI ném lỗi khi resolve, còn đường `Program.cs` được kiểm bằng chạy tay (mục 4).

## 6. Điều chưa chắc chắn / giả định
- Chưa kiểm chứng trên App Service Linux: `TimeZoneInfo` đọc `/usr/share/zoneinfo`. `Dockerfile` dùng `mcr.microsoft.com/dotnet/aspnet:10.0` (Ubuntu, không phải chiseled); chưa build/chạy Docker nên chưa xác nhận image có `tzdata`. Cách kiểm chứng thật là deploy rồi xem `/health` và Log stream. Nếu thiếu tzdata thì app dừng ngay lúc khởi động (có chủ đích) và smoke check `/health` sẽ đỏ.
- Frontend không bị đụng nên chưa chạy `npm run lint`, `npx tsc -b --noEmit`, `npm run build` (CHƯA CHẠY, lý do: không có file frontend nào thay đổi).
- Chưa chạy được API "theo hôm nay" với DB dev thật (xem mục 4).
- CI trên GitHub chưa có kết quả tại thời điểm viết.

## 7. Việc agent KHÔNG làm (do quy tắc hoặc thiếu quyền)
- Không đổi `Models/`, `SmartMacroDbContext`, không tạo migration, không chạy `dotnet ef database update`.
- Không đọc `.env`, `appsettings.Development.json`, user-secrets; không chạy lệnh lên Azure; không động tới workflow; không `git add -A`; không tự merge.
- Không sửa `DashboardPlaceholderPage.tsx`.

## 8. Cần chủ dự án quyết định hoặc tự kiểm tra
- Sau khi deploy: xem `/health` và Log stream để xác nhận Linux có dữ liệu múi giờ.
- Tự kiểm tra thủ công một API theo "hôm nay" trên DB dev của bạn.
- Duyệt PR và merge.

## 9. Đề xuất bước tiếp theo
- S3: sửa tính ngày ở `DashboardPlaceholderPage.tsx` (chuyển sang `components/dashboard`) để không dùng ngày UTC.
- Cân nhắc đưa các `DateTime.UtcNow` còn lại qua `IAppClock` nếu cần test thời gian ở Auth/Competitor.
