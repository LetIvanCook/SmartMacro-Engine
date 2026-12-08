### 2026-10-31T18:13:00+07:00 | d23b1ec | health: YELLOW
- Lần chạy khảo sát toàn diện đầu tiên: Backend (.NET 8) build xanh và vượt qua 201/201 unit/integration tests; Frontend (`SmartMacro.Web`) pass `oxlint` và `tsc` với 0 lỗi.
- Nhánh hiện tại `feature/scheduled-competitor-research` đã hoàn tất tính năng lập lịch AI Competitor Research (vượt trước `develop` 8 commits, dừng 4 ngày từ 2026-10-27) và có 5 file tạo báo cáo PDF đang untracked ở thư mục gốc.
- Phát hiện 5 lỗ hổng mức HIGH trong npm packages của `SmartMacro.Web` (`axios`, `zod`, `vite`, `follow-redirects`, `source-map-js`) và lỗ hổng HIGH ở gói NuGet transitive `System.Formats.Asn1` (`5.0.0`) trong `SmartMacro.Api`.
- Việc ưu tiên cao nhất hiện tại: Vá các lỗ hổng bảo mật mức HIGH trong dependencies của Frontend (`npm`) và Backend (`NuGet`).


### 2026-10-31T18:41:18+07:00 | d23b1ec | health: YELLOW
- Không có thay đổi kể từ lần chạy trước (`HEAD` giữ nguyên tại `d23b1ec`, toàn bộ rủi ro bảo mật dependency và 5 file untracked vẫn giữ nguyên trạng thái `[VẪN TỒN TẠI]`).
- Việc ưu tiên cao nhất hiện tại: Vá các lỗ hổng bảo mật mức HIGH trong dependencies của Frontend (`npm`) và Backend (`NuGet`).


### 2026-11-25T11:03:00+07:00 | fix/research-background-service-shutdown | FIX-01
- Khắc phục race condition khi dừng `CompetitorResearchBackgroundService` (thay `CancellationToken.None` bằng `stoppingToken` và kiểm tra `stoppingToken.IsCancellationRequested` ngay sau `Task.WhenAny`).
- Bổ sung test tái hiện `BackgroundService_StopAsync_WhenWaitingOnIntervalOrTrigger_StopsPromptly` (202/202 tests pass 10/10 lần chạy liên tiếp) và thêm `--blame-hang-timeout 60s` vào `.github/workflows/dotnet-ci.yml`.


### 2026-11-25T12:03:00+07:00 | fix/ef-unicode-migration | FIX-02
- Bổ sung EF Core Migration `SupportUnicodeVietnameseColumns` đồng bộ thay đổi `varchar` -> `nvarchar` cho 3 cột `users.full_name` (`nvarchar(150)`), `foods.food_name` (`nvarchar(200)`), `food_categories.category_name` (`nvarchar(100)`) từ commit `1a175f9`.
- Vượt qua kiểm tra `dotnet-ef migrations has-pending-model-changes` (exit code 0), `dotnet build` và `201/201` tests.


### 2026-11-25T14:30:00+07:00 | feature/p0-00-sync-state | P0-00
- Nâng `AutoMapper` từ `15.1.1` lên `15.1.4` trong `SmartMacro.Api.csproj` để xử lý dứt điểm cảnh báo bảo mật `NU1903` (`GHSA-6vhm-j9h7-f9gh`, `GHSA-gpwp-5797-mjff`), giúp `dotnet build` đạt `0 Warning(s)`.
- Đưa `AGENTS.md` (kèm quy tắc EF migration và Git/PR mới) và `audit_report.md` vào quản lý phiên bản; giải quyết xung đột và đồng bộ `docs/status/PROJECT_STATUS.md` cùng `docs/status/HISTORY.md` sau khi merge PR #25 (`FIX-02`) và PR #24 (`FIX-01`).


### 2026-11-25T18:20:00+07:00 | feature/p0-01-cleanup-config | P0-01
- Thay thế mật khẩu SQL và khóa JWT cố định trong `.env.example` và `docker-compose.yml` bằng placeholder rõ ràng (`CHANGE_ME_...`) và cú pháp bắt buộc `${VAR:?message}` không dùng fallback cố định.
- Gỡ `SmartMacro.Api/appsettings.Development.json` khỏi Git tracking (`git rm --cached`, giữ nguyên file trên đĩa), xác nhận `.gitignore` có hiệu lực và tạo file mẫu `SmartMacro.Api/appsettings.Development.example.json`.
- Quét toàn bộ file tracked tìm tiền tố `sk-ant-` (chỉ có ví dụ minh họa tại `AGENTS.md:61`).
- Bỏ giá trị model hardcode trong `AnthropicOptions.cs` (đọc từ `appsettings.json` hoặc biến môi trường `Anthropic__Model`), bổ sung xử lý lỗi `502 Bad Gateway` (`AI Model Unavailable`) trong `GlobalExceptionHandler` khi model không tồn tại/bị gỡ, thêm 3 unit/integration tests (`205/205` tests pass) và bổ sung hướng dẫn `.env` + `dotnet user-secrets` vào `README.md`.
- Sửa test `Trigger_WhenAuthorizedAndEnabled_ReturnsAccepted202` trong `ResearchIntegrationTests.cs` từ `AddSingleton<IOptions<ResearchOptions>>` sang `services.Configure<ResearchOptions>(o => o.Enabled = true)` để đồng bộ cả `IOptions` và `IOptionsMonitor` khi chạy trên CI (nơi không có `appsettings.Development.json`).


### 2026-11-26T20:20:00+07:00 | feature/s0-02-frontend-ci | S0-02
- Commit quy tắc báo cáo kết thúc phiên (`AGENTS.md` mục 12), mẫu `docs/walkthroughs/_TEMPLATE.md`, và bổ sung quy tắc Backend test không phụ thuộc file bị gitignore (ưu tiên `services.Configure<T>(...)`) vào `AGENTS.md` mục 7.
- Thêm job `Frontend` chạy độc lập vào `.github/workflows/dotnet-ci.yml` (Node.js 22 LTS, bật npm cache, chạy `npm ci`, `npm run lint`, `npx tsc -b --noEmit`, `npm run build` tại `SmartMacro.Web`).
- Đồng bộ tên model gợi ý `claude-sonnet-5-5` trong `.env.example` và `SmartMacro.Api/appsettings.json`, bỏ fallback cố định trong `docker-compose.yml` (`${ANTHROPIC_MODEL:-}`), và bổ sung lưu ý cần xác nhận tên model trên tài liệu chính thức của Anthropic trong `README.md` (`205/205` tests pass, không có test nào nhắc tên model cũ).
- Ghi nhận mục tồn kỹ thuật: còn 7 chỗ dùng `services.AddSingleton<IOptions<ResearchOptions>>(...)` trong `SmartMacro.Tests/IntegrationTests/ResearchIntegrationTests.cs` (dòng `71`, `103`, `151`, `193`, `218`, `265`, `288`) cần đồng bộ sang `services.Configure<ResearchOptions>(...)`.


### 2026-11-29T19:19:00+07:00 | feature/upg-01-dotnet10 | UPG-01
- Nâng cấp `SmartMacro.Api` và `SmartMacro.Tests` từ `net8.0` lên `net10.0` (.NET 10 LTS), nâng đồng bộ gói `Microsoft.*` / `EF Core` và `dotnet-ef` (`dotnet-tools.json`) lên `10.0.15`, đồng bộ gói phụ thuộc `System.IdentityModel.Tokens.Jwt` (`8.23.0`), `Azure.Identity` (`1.21.0`), `Microsoft.Identity.Client` (`4.92.0`), và gỡ 3 gói inbox gây cảnh báo `NU1510` trên .NET 10 (`System.Formats.Asn1`, `System.Net.Http`, `System.Text.RegularExpressions`).
- Nâng `Swashbuckle.AspNetCore` từ `6.6.2` lên `10.3.1` (chuyển sang `Microsoft.OpenApi` v2 với `OpenApiSecuritySchemeReference` tại `Program.cs`), đổi `KnownNetworks` -> `KnownIPNetworks` để đạt `0 Warning(s)`, và cập nhật `CustomWebApplicationFactory.cs` gỡ thêm `IDbContextOptionsConfiguration<SmartMacroDbContext>` theo thay đổi của EF Core 9/10.
- Cập nhật `Dockerfile` sang `mcr.microsoft.com/dotnet/sdk:10.0` và `mcr.microsoft.com/dotnet/aspnet:10.0` (Ubuntu 24.04 Noble, `glibc`), cập nhật `.github/workflows/dotnet-ci.yml` sang `DOTNET_VERSION: '10.0.x'` (giữ nguyên tên job `Build & Test (.NET 8)` vì là required check; thêm bước `setup-dotnet` vào job `security-scan` trước CodeQL `Autobuild`), và cập nhật `README.md`, `AGENTS.md`, `PROJECT_STATUS.md`, `HISTORY.md`.
- Xác minh: `dotnet build --configuration Release` (`0 Warning(s), 0 Error(s)`), `dotnet list package --vulnerable --include-transitive` (`0` lỗ hổng), `dotnet-ef migrations has-pending-model-changes` sạch, `205/205` tests pass trên `net10.0`, kiểm tra runtime Swagger UI (`/swagger/v1/swagger.json` HTTP 200 OpenAPI 3.0.4 kèm `Bearer` scheme và `/swagger/index.html` HTTP 200), và Frontend (`npm run lint`, `npx tsc -b --noEmit`, `npm run build`) pass.


### 2026-11-30T15:50:00+07:00 | feature/s1-meal-log | S1-01
- Triển khai lát cắt dọc **Nhật ký bữa ăn (Meal Log)** trên nhánh `feature/s1-meal-log`: tái sử dụng bảng `meal_logs` hiện có và tạo EF Core migration additive `AddMealLogNoteAndSlotIndex` (thêm cột `note` `nvarchar(200)` nullable với `[MaxLength(200)]` và index `IX_meallog_user_date_slot`; không có `Drop`, không đụng trigger `TRG_inventory_after_delete_nullify_meallogs`).
- Xây dựng Backend (`MealLogDTOs.cs`, `IMealLogService.cs`, `MealLogService.cs`, `MealLogsController.cs`, đăng ký DI tại `Program.cs`): CRUD bữa/món ăn (`/api/meal-logs`, `/api/meal-logs/summary`, `/api/meal-logs/{logId}`, `/api/meal-logs/slot`), lưu snapshot macro tại thời điểm ghi và tính lại khi cập nhật `ConsumedGrams`, validate `ConsumedGrams` `(0, 5000]`, `LogDate` `[2020-01-01, today+1]`, 4 bữa chuẩn (`Breakfast`, `Lunch`, `Dinner`, `Snack`), phân quyền cross-user trả `404 NotFound`.
- Bổ sung 22 unit + integration tests (`MealLogServiceTests.cs`, `MealLogsIntegrationTests.cs`), nâng tổng số test pass lên `227/227` (`0 Warning(s), 0 Error(s)`).
- Xây dựng Frontend độc lập (`mealLog.types.ts`, `mealLog.api.ts`, `components/meals/MealLogPanel.tsx`, `MacroProgressBars.tsx`, `AddMealItemForm.tsx`, `MealSlotList.tsx`) dùng `apiClient` sẵn có, không thêm npm package mới; chỉ nhúng tab `<MealLogPanel />` vào `DashboardPlaceholderPage.tsx` (0 logic mới). Pass `npm run lint` (`0 warnings, 0 errors`), `npx tsc -b --noEmit` và `npm run build`.


### 2026-12-05T20:30:00+07:00 | feature/d0-01-azure-readiness | D0-01 PR 1
- Thêm `SmartMacro.Api/Configuration/StartupSettings.cs` (cờ `Database:AutoMigrateOnStartup`, `FileLogging:Enabled`, cấu hình retry SQL Server) và `StartupConfigurationValidator.cs` (fail-fast `Jwt:Key`, `ConnectionStrings:DefaultConnection` ngoài Development, chỉ nêu tên khóa).
- `Program.cs`: auto-migrate có điều kiện, ném lại lỗi migrate ngoài Development, `EnableRetryOnFailure(5, 15s)` + `CommandTimeout(60)`, Serilog file log theo cấu hình, khối khởi động bắt lỗi trừ `HostAbortedException` và đặt `Environment.ExitCode = 1`.
- Dọn `appsettings.json` / `appsettings.Production.json` (bỏ domain `example.com`, để trống secret ở Production), thêm cờ vào `docker-compose.yml`, thêm `docs/deploy/AZURE_APP_SETTINGS.md` (bảng App Settings và migration thủ công dùng `Read-Host -AsSecureString`).
- Xác minh: `dotnet build` `0 Warning(s), 0 Error(s)`, `260/260` tests pass (thêm 33), `has-pending-model-changes` sạch; chạy tay Production không secret dừng ngay với thông báo chỉ nêu tên khóa; Development `/health` trả 200; `dotnet-ef migrations script --idempotent` chạy được cả ở Development lẫn Production không secret.


### 2026-12-06T14:00:00+07:00 | ci/d0-01-azure-deploy-workflow | D0-01 PR 2
- Thêm `.github/workflows/deploy-azure.yml`: `workflow_dispatch`, `concurrency` (`cancel-in-progress: false`), `timeout-minutes: 15` cho `build` và `deploy`, quyền tối thiểu (`id-token: write` chỉ ở job deploy), publish giống `Dockerfile` (framework-dependent, không RID, `UseAppHost=false`), chặn gói rỗng/thiếu `SmartMacro.Api.dll`/thiếu native OR-Tools linux-x64/lẫn `appsettings.Development.json`, `azure/login@v3` (OIDC) + `azure/webapps-deploy@v3`, smoke check `/health` 12 x 15 giây với URL ưu tiên biến Environment `AZURE_WEBAPP_URL`, nếu rỗng mới dùng output `webapp-url` (theo yêu cầu chủ dự án: cấu hình tường minh thắng giá trị suy ra).
- Thêm `docs/deploy/DEPLOY_WORKFLOW.md` (các bước làm tay trước lần chạy đầu, cách chạy, lỗi thường gặp, quay lại bản trước, kiểm tra tay sau deploy).
- Xác minh: `actionlint` 1.7.12 `0 errors` (shellcheck không có trên máy nên chưa kiểm script `run:`), `dotnet publish` local ra 623 file / 517 MB, có `runtimes/linux-x64/native/google-ortools-native.so` và `libortools.so.9`; `dotnet build` `0 Warning(s), 0 Error(s)`, `260/260` tests pass; Frontend pass `lint`/`tsc`/`build`. Chưa chạy workflow trên Azure.



### 2026-12-06T17:00:00+07:00 | fix/utc-vietnam-clock | PR3
- Thêm `IAppClock`/`AppClock` (giờ Việt Nam, `App:TimeZoneId`), thay `DateTime.Now/Today` trong 5 service nghiệp vụ, `ValidateLogDate` tính theo ngày Việt Nam, `CreatedAt`/`UpdatedAt` lưu UTC; resolve đồng hồ ngay sau `Build()` để lỗi múi giờ dừng app lúc khởi động.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `279/279` tests pass, `has-pending-model-changes` sạch; chạy tay Production với `App__TimeZoneId` sai thoát mã `1`, nêu `App:TimeZoneId`. Chưa kiểm chứng tzdata trên App Service Linux. Ghi nhận lỗi client dùng ngày UTC ở `DashboardPlaceholderPage.tsx:82-84` cho S3.

### 2026-12-06T16:30:00+07:00 | docs/s2-01-survey | S2-01 bước 0
- Khảo sát chỉ đọc nguồn VTN-FCT 2007 (PDF ngoài repo): trích 526/526 thực phẩm bằng `pdftotext` có sẵn (không cài thêm gì), chuyển tên TCVN3 sang Unicode, so chéo `-layout`/`-raw` khớp 4734/4734 trường, kiểm tra năng lượng, kJ và tổng thành phần.
- Thêm `docs/data/S2-01_candidate_foods.csv` (114 món, UTF-8 BOM, có trang in và trang PDF, 9 món đánh dấu nghi ngờ) và `docs/walkthroughs/2026-12-06_S2-01-step0.md` (schema, chất lượng trích, đối chiếu demo, phương án món chế biến sẵn kèm 3 mẫu tính có giả định ghi rõ, kế hoạch bước 1, danh sách 15 món để chủ dự án kiểm tra tay).
- Bản export `foods` của chủ dự án có 377 món USDA, không có "34 món demo"; cần chủ dự án xác nhận. Không đổi code, Models hay migration.


### 2026-12-06T20:00:00+07:00 | feature/s2-01-vtn-foods | S2-01 bước 1
- Schema: migration `AddFoodSourceReference` (thêm `source_food_code`, `source_ref`, unique index có lọc `UQ_foods_source_code`; `Down()` chỉ gỡ đúng 3 thứ này).
- Dữ liệu và seeder: 114 món VTN-FCT 2007 dạng JSON nhúng (`EmbeddedResource`), `ReferenceDataSeeder` + `ReferenceDataStartup` (cờ `Database:SeedReferenceData`, chạy sau migrate, một `SaveChanges` trong execution strategy, ngoài Development lỗi thì ném lại), `docker-compose.yml` bật cờ, `CustomWebApplicationFactory` tắt cờ.
- Test: 32 test mới (seeder trên SQLite `EnsureCreated`, cờ khởi động, dữ liệu nhúng); `311/311` pass.
- Tài liệu và công cụ: `tools/vtn_fct/` (script trích hai lần + kiểm tra, từ chối `pdftotext` không phải Poppler), ADR `docs/decisions/0001-vtn-fct-2007-reference-foods.md`, mục 4 trong `docs/deploy/AZURE_APP_SETTINGS.md`, walkthrough `docs/walkthroughs/2026-12-06_S2-01-step1.md`.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `has-pending-model-changes` sạch, `dotnet publish` có tài nguyên trong DLL, chạy tay Development trên DB tạm LocalDB (thêm 114 rồi không đổi 114, DB tạm đã xóa). Chưa seed lên Azure.


### 2026-12-07T13:00:00+07:00 | docs/s3-01-survey | S3-01 bước 0
- Khảo sát chỉ đọc cho gợi ý bài tập theo luật. Đã đọc Models, DbContext và `InitialCreate` cho hồ sơ cơ thể; `DailyTargetService`, `DashboardService`/`DashboardController`, `MealLogService` (summary); `RegisterPage.tsx`, `DashboardPlaceholderPage.tsx`, `MealLogPanel.tsx`; Chương 3 và `docs/deploy/AZURE_APP_SETTINGS.md`.
- Tra nguồn trên web: 2024 Adult Compendium (PMC10818145, pacompendium.com), FAO/WHO/UNU 2004 chương 5 (Bảng 5.3 PAL), tóm tắt Mifflin 1990, WHO 2020; ngưỡng kcal giảm cân của hội đồng NHLBI 2013 mới có trích dẫn thứ cấp.
- Thêm `docs/walkthroughs/2026-12-07_S3-01-step0.md`: hiện trạng dữ liệu, so sánh phương án (a)/(b)/(c), nguồn MET và rủi ro bản quyền, luật R0–R7 kèm ví dụ số, phác API, rủi ro, ước lượng 2 PR / khoảng 7 commit, 18 câu hỏi Q1–Q18.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `311/311` tests pass, `has-pending-model-changes` sạch; Frontend pass `lint`/`tsc`/`build`. Không đổi code, Models, migration hay frontend.


### 2026-12-07T14:05:00+07:00 | feature/s3-02-workout-suggestions-api | S3-02
- Backend gợi ý bài tập theo luật, 0 migration, không đổi endpoint/DTO cũ:
  - `EnergyCalculator`: BMR Mifflin-St Jeor, tuổi, PAL, TDEE;
  - `BodyMetricService` + `BodyMetricsController`: `/api/body-metrics/latest` và `/api/body-metrics/{date}`;
  - `WorkoutSuggestionEngine` (luật R0–R7) + `WorkoutSuggestionService` + `WorkoutSuggestionsController`: `/api/workout-suggestions/today`.
- Dữ liệu MET: 13 hoạt động 2024 Adult Compendium (chủ dự án đối chiếu với pacompendium.com) dạng JSON nhúng. Hằng số có nguồn ở `EnergyRuleConstants`. Thêm ADR `docs/decisions/0002-workout-suggestions.md`.
- Sửa lỗi đánh máy "Ba hồ sơ" thành "Bốn hồ sơ" ở walkthrough S3-01 bước 0.
- Xác minh:
  - build `0 Warning(s), 0 Error(s)`, `424/424` tests pass, `has-pending-model-changes` sạch;
  - `dotnet publish` có tài nguyên MET (13 mục đọc từ DLL);
  - chạy tay trên DB tạm LocalDB với hồ sơ A cho đúng BMR 1673,75 / TDEE 3096,44 / E 2596,44; DB tạm đã xóa.
- Frontend không đổi.


### 2026-12-07T15:15:00+07:00 | feature/s3-03-dashboard-workout-panel | S3-03
- Frontend cho gợi ý bài tập (API của S3-02, đã merge ở PR #40):
  - `WorkoutSuggestionPanel` + `WorkoutSuggestionResult` + `BodyMetricForm`, `workout.api.ts`, `workout.types.ts`;
  - placeholder chỉ thêm 1 import và 1 dòng JSX cho panel.
- Sửa lỗi hạn dùng mặc định của kho tính theo ngày UTC: chuyển `getLocalDateString` sang `src/lib/date.ts`, xóa `getFutureDateString`.
- Xác minh:
  - `npm run lint`, `npx tsc -b --noEmit`, `npm run build` exit 0; `npm test` CHƯA CHẠY (chưa có script);
  - `dotnet build` `0 Warning(s), 0 Error(s)`, `424/424` tests pass; backend không đổi;
  - chạy thử API thật trên DB tạm LocalDB và kiểm giao diện bằng Edge headless: 56 PASS, 0 FAIL; DB tạm đã xóa.
- Phát hiện (chưa sửa): 404/400 dự kiến bị ghi log là `Error` "500" do thứ tự middleware ở `Program.cs:224-225`.


### 2026-12-08T01:45:00+07:00 | feature/s2-02-usda-foods | S2-02
- Nạp thực phẩm USDA bằng seeder, 0 migration:
  - `usda_foods.json` 377 mục nhúng trong assembly (mã nội bộ SmartMacro = food_id ở DB cũ `SmartMacroEngine`, nguồn USDA chưa xác định), 19 danh mục USDA gốc, 328 mục chuẩn + 49 `duplicateOf`, 21 mục miễn kiểm tra năng lượng 10%;
  - `ReferenceSeedPolicy`: VTN giữ nguyên hành vi; USDA không ghi đè dinh dưỡng, nhận lại dòng cũ chưa có mã, không chèn mục trùng hay mục mơ hồ;
  - `tools/usda_foods/build_usda_seed.py` sinh lại file seed, ADR `docs/decisions/0003-usda-reference-foods.md`, mục 4 `AZURE_APP_SETTINGS.md` chung cho VTN và USDA.
- Xác minh:
  - build `0 Warning(s), 0 Error(s)`, `446/446` tests pass, `has-pending-model-changes` sạch, publish đọc được 377 mục từ DLL;
  - chạy tay trên DB tạm LocalDB: DB trống thêm 114 + 328; chạy lại không đổi; DB có 377 dòng cũ nhận lại 377, thêm 0; DB có 35 món giả lập tổng 477, 35 món không đổi; DB tạm đã xóa.
- Frontend không đổi. Chưa nạp lên Azure; chủ dự án sao lưu DB của app trước lần chạy Development đầu tiên sau khi merge.


### 2026-12-08T12:00:00+07:00 | docs/rel-01-release-prep | REL-01
- Chuẩn bị phát hành `develop` → `main`: `main..develop` có 134 commit (89 thường, 45 merge), `220 files changed`, 3 migration mới; `main` vẫn ở v1.0.0 (2026-08-21).
- Theo xác nhận của chủ dự án: ngày 2026-12-08 Azure đã nạp VTN-FCT 2007 và USDA, đã tắt `Database__SeedReferenceData`; số dòng log seed và SHA đã deploy chưa xác định; 34 món `system_verified` chưa có trên Azure.
- Merge `origin/main` (commit LICENSE `63123c9`, nội dung giống hệt) vào nhánh docs để `develop` cập nhật với `main` (`strict`).
- Sửa tài liệu lỗi thời: front matter và ghi chú mục 1–6 của `PROJECT_STATUS.md`, check bắt buộc của GitFlow, trạng thái nạp Azure của S2-02, `AZURE_APP_SETTINGS.md` mục 4, cổng chạy API và phạm vi CI trong `README.md`.
- Xác minh trên `develop` `9822aa3`: build `0 Warning(s), 0 Error(s)`, `446/446` tests pass, `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0.


### 2026-12-08T09:30:00+07:00 | fix/sec-01-ownership-checks | SEC-01
- Chặn truy cập dữ liệu của người dùng khác (không đổi URL, schema, package hay frontend):
  - `GET`/`PUT`/`DELETE /api/users/{id}` và `GET /api/dashboard/{userId}/dashboard` so id trong URL với user id trong JWT; id của người khác trả 404, giống hệt id không tồn tại;
  - `PUT`/`DELETE /api/foods/{id}` và `/api/food-categories/{id}` luôn trả 403 ProblemDetails (dữ liệu dùng chung, chưa có vai trò admin), không gọi service; `GET`/`POST` giữ nguyên;
  - `UnauthorizedAccessException` → 401 ProblemDetails (thông điệp cố định) trong `GlobalExceptionHandler`;
  - `Program.cs`: `UseSerilogRequestLogging` đứng trước `UseExceptionHandler`, nên 404/400 không còn bị log là `Error` "500".
- Test: 8 test cũ của `UsersControllerTests` thêm dòng đặt người gọi (assertion giữ nguyên); 9 test cũ của `FoodIntegrationTests`/`FoodCategoryIntegrationTests` đổi kỳ vọng sang 403; thêm 21 test (`OwnershipIntegrationTests`, `SharedCatalogWriteProtectionTests`, `RequestLoggingOrderTests`, 1 test trong `ExceptionHandlerIntegrationTests`).
- Xác minh: build `0 Warning(s), 0 Error(s)`, `467/467` tests pass, `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0; chạy tay API thật trên DB tạm LocalDB `SmartMacroSecCheck_SEC01` với 2 người dùng: 22 PASS, 0 FAIL, log không có dòng `Error`; DB tạm đã xóa.


### 2026-12-08T10:30:00+07:00 | feature/f1-progress | F1
- Thêm tab "Tiến trình" và `GET /api/progress?metric=calories|macros|weight&days=7|30|90` (0 migration):
  - mỗi ngày giờ Việt Nam một điểm, ngày trống là `null`; mục tiêu hiệu lực theo từng ngày (`TargetDate` lớn nhất ≤ D), vẽ bậc thang;
  - thống kê: trung bình, số ngày có dữ liệu, "đạt X/Y ngày" trong sai số 10%; calories/macros không tính hôm nay, cân nặng có tính;
  - tổng ngày theo đúng quy tắc của `MealLogService.GetDailySummaryAsync` (có test đối chiếu); `MealLogService` không bị sửa; `Program.cs` thêm 1 dòng `AddScoped`;
  - frontend `components/progress/` tải lười; thêm `recharts` 3.11.3 và `react-is`; ADR `docs/decisions/0004-progress-api.md`.
- Xác minh:
  - build `0 Warning(s), 0 Error(s)`, `493/493` tests pass (thêm 47), `has-pending-model-changes` sạch;
  - frontend `lint`/`tsc`/`build` exit 0; bundle chính 535.28 kB → 537.64 kB, chunk `ProgressPanel` 462.13 kB tải khi mở tab; `npm test` CHƯA CHẠY (chưa có script);
  - chạy tay trên DB tạm LocalDB `SmartMacroF1Check_20261208094108` và kiểm giao diện bằng Edge headless: 23 PASS, 0 FAIL; DB tạm đã xóa.



### 2026-12-08T11:55:00+07:00 | feature/f4-onboarding | F4
- Whitelist hồ sơ ở `POST /api/auth/register` (0 migration, không đổi hợp đồng API):
  - giới tính, mức vận động và mục tiêu phải thuộc tập trong `EnergyRuleConstants`, được chuẩn hóa rồi mới lưu;
  - ngày sinh phải trong `[1900-01-01, hôm nay theo giờ Việt Nam]`;
  - sai thì trả 400 ProblemDetails; email trùng vẫn 409;
  - 12 file integration test đổi payload `"active"`/`"maintain"` sang giá trị hợp lệ.
- `/register` thành wizard 4 bước (`components/onboarding/`). Sau khi tạo tài khoản: lưu số đo đầu tiên (thử lại một lần với ngày hôm trước nếu bị 400 "ngày ở tương lai"), hiện tóm tắt từ `GET /api/workout-suggestions/today`, chỉ `setAuth` khi bấm "Vào trang chính". ADR `docs/decisions/0005-onboarding-and-profile-whitelist.md`.
- Xác minh:
  - build `0 Warning(s), 0 Error(s)`, `538/538` tests pass (thêm 24), `has-pending-model-changes` sạch;
  - frontend `lint`/`tsc`/`build` exit 0; `npm test` CHƯA CHẠY (chưa có script);
  - chạy tay trên DB tạm LocalDB `SmartMacroF4Check_20261208114506` và Edge headless ở 390px: 66 PASS, 0 FAIL; DB tạm đã xóa.

### 2026-12-08T12:30:00+07:00 | feature/f2-daily-log | F2
- Thêm nhật ký hằng ngày nhập tay (nước, bước chân, giờ ngủ), migration `AddDailyLogs` chỉ thêm 2 bảng `water_logs` và `daily_checkins` (FK `ON DELETE CASCADE` tới `users`, không CHECK, không đổi bảng cũ).
- API: `GET`/`POST /api/water-logs`, `DELETE /api/water-logs/{id}`, `GET /api/daily-checkins`, `PUT /api/daily-checkins/{date}`; user từ JWT, ngày theo `IAppClock`, ngày tương lai trả 400; giới hạn 1–5000 ml, 0–100000 bước, 0–1440 phút (lựa chọn thiết kế); `PUT` cả hai `null` xóa dữ liệu ngày.
- Frontend: thẻ "Nhật Ký Hằng Ngày (nhập tay)" trên tab tổng quan; `DashboardPlaceholderPage.tsx` chỉ thêm 1 import và 1 dòng JSX. ADR `docs/decisions/0005-daily-log.md`.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `565/565` tests pass (thêm 51), `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0; chạy tay trên LocalDB tạm (từ đầu + nâng cấp từ `AddFoodSourceReference` có dữ liệu bằng script idempotent): 38 PASS, 0 FAIL; giao diện Edge headless: 21 PASS, 0 FAIL; DB tạm đã xóa. Chưa áp lên Azure.

### 2026-12-08T14:20:00+07:00 | feature/f1b-progress-daily | F1b
- `GET /api/progress` nhận thêm `metric=water|steps|sleep` từ `water_logs` và `daily_checkins`; không mục tiêu, ngày chưa nhập là `null`; nước/bước không tính hôm nay, giấc ngủ có tính. Không đổi schema, không thêm package, không đổi DTO hay 3 chỉ số cũ.
- Tab "Tiến trình": thêm 3 lựa chọn vẽ cột, ghi chú dữ liệu nhập tay, trung bình giấc ngủ dạng giờ + phút. ADR `docs/decisions/0004-progress-api.md` thêm mục 4.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `609/609` tests pass (thêm 20), `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0; `npm test` CHƯA CHẠY (chưa có script); chạy tay trên DB tạm LocalDB `SmartMacroF1bCheck_20261208140915` và Edge headless: 36 PASS, 0 FAIL; DB tạm đã xóa.

### 2026-12-08T14:25:00+07:00 | feature/f3-exercise-log | F3
- Thêm nhật ký bài tập Cardio và Strength, migration `AddExerciseLogs` chỉ thêm 2 bảng `exercise_logs` và `exercise_sets` (FK `ON DELETE CASCADE`, không CHECK, không đổi `users` hay `activity_logs`).
- API `/api/exercise-logs`: `GET activities`, `GET estimate`, `GET ?date=`, `POST cardio`, `POST strength`, `DELETE {id}`; user từ JWT, ngày theo `IAppClock`, ngày tương lai trả 400, của người khác 404. kcal = (MET − 1) × kg × phút / 60 (ADR 0002), cân nặng gần nhất ≤ ngày ghi, lưu snapshot, chỉ hiển thị; không sửa `EnergyCalculator`, `WorkoutSuggestionEngine` hay Progress.
- Frontend: thẻ "Bài Tập Hôm Nay" (`components/exercise/`) với tab Cardio/Strength, ước tính kcal qua API có debounce 400 ms; `DashboardPlaceholderPage.tsx` chỉ thêm 1 import và 1 dòng JSX. ADR `docs/decisions/0006-exercise-log.md`.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `672/672` tests pass (thêm 83), `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0; `npm test` CHƯA CHẠY (chưa có script); chạy tay trên LocalDB tạm (từ đầu + nâng cấp từ `AddDailyLogs` có dữ liệu bằng script idempotent không `GO`): 49 PASS, 0 FAIL; giao diện Edge headless: 29 PASS, 0 FAIL; DB tạm đã xóa. Chưa áp lên Azure.

### 2026-12-08T22:45:00+07:00 | feature/f5-macro-recommendation | F5
- Thêm `GET /api/nutrition-targets/recommendation`: đề xuất protein/chất béo/tinh bột từ E của `GET /api/workout-suggestions/today` (dùng lại, không tính lại); `MacroRecommendationEngine` thuần; chỉ đọc, không ghi DB; thiếu cân nặng hoặc E trả `insufficient_data`. Không đổi schema, không migration, không thêm package.
- Frontend: thẻ đề xuất trên màn hình tóm tắt của wizard (lỗi thì bỏ qua) và nút "Dùng đề xuất" điền sẵn form mục tiêu ngày (người dùng tự lưu). ADR `docs/decisions/0007-macro-recommendation.md`.
- Xác minh: build `0 Warning(s), 0 Error(s)`, `720/720` tests pass (thêm 28), `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0; `npm test` CHƯA CHẠY (chưa có script); chạy tay trên DB tạm LocalDB `SmartMacroF5Check_20261208223502` và Edge headless: 28 PASS, 0 FAIL; DB tạm đã xóa.
