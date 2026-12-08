---
last_run: 2026-12-08T14:20:00+07:00
last_commit: c10e09d (feature/f1b-progress-daily)
run_type: feature (F1b)
health: YELLOW
---
# Trạng thái dự án: SmartMacro Engine

## 1. Tóm tắt trong 5 dòng
> **Ghi chú (REL-01, 2026-12-08):** mục 1–6 là bản khảo sát ngày 2026-10-31 và đã cũ (ví dụ: 201 test, .NET 8, nhánh `feature/scheduled-competitor-research`). Trạng thái hiện tại nằm ở các mục "Cập nhật" cuối mục 7, mới nhất là F1b.

SmartMacro Engine là hệ thống tối ưu hóa dinh dưỡng tự động dựa trên ràng buộc (Linear Programming với Google OR-Tools GLOP Solver), gồm Backend API (.NET 10 LTS / EF Core 10 / SQL Server), module AI Competitor Research (Playwright + Claude API) và Frontend React 19 + TypeScript (`SmartMacro.Web`) [ĐÃ XÁC MINH: `README.md:1-36`, `SmartMacro.Api/SmartMacro.Api.csproj:4`, `SmartMacro.Web/package.json:1-39`].
Dự án đã hoàn tất Phase 4 (Integration & Hardening - release `v1.0.0` trên `main` ngày 2026-08-21, kèm giải quyết 4 backlog issues `#6`, `#7`, `#8`, `#9` trên `develop`), hoàn thành Sprint 1 Frontend (Auth Flow), và vừa phát triển xong tính năng AI Competitor Research tự động theo lịch trên nhánh `feature/scheduled-competitor-research` [ĐÃ XÁC MINH: `audit_report_v3.md:1-95`, commits `a2bfc8b`, `9e2b8b6`, `d23b1ec`].
Sức khỏe hiện tại đạt mức **YELLOW**: toàn bộ lệnh build, lint, typecheck và 201/201 unit/integration tests đều PASS tuyệt đối với 0 lỗi/0 cảnh báo [ĐÃ XÁC MINH: `dotnet build`, `dotnet test`, `npm run lint`].
Tuy nhiên, hệ thống đang tồn tại lỗ hổng bảo mật mức HIGH trong cả gói npm của `SmartMacro.Web` (5 gói: `axios`, `vite`, `zod`, `follow-redirects`, `source-map-js`) lẫn gói NuGet bắc cầu (transitive) của `.NET` (`System.Formats.Asn1` 5.0.0 ở `SmartMacro.Api`), cùng với 5 file tạo báo cáo PDF chưa được theo dõi (untracked) trong working tree [ĐÃ XÁC MINH: `npm audit`, `dotnet list package --vulnerable --include-transitive`, `git status`].
Việc quan trọng nhất cần làm ngay là vá các lỗ hổng dependency mức HIGH (`npm audit fix` và ghim phiên bản gói NuGet bắc cầu an toàn), dọn dẹp working tree, và mở PR hợp nhất nhánh `feature/scheduled-competitor-research` (đang vượt trước `develop` 8 commits) [ĐÃ XÁC MINH: `git log develop..HEAD --oneline`].

## 3. Sức khỏe kỹ thuật

| Hạng mục | Trạng thái | Kết quả chi tiết | Bằng chứng thực tế |
|---|---|---|---|
| **Build (Backend)** | ✅ PASS | Thành công, `0 Warning(s)`, `0 Error(s)` (10.39s) | [ĐÃ XÁC MINH] `dotnet build SmartMacroEngine.slnx --configuration Release` (exit code 0) |
| **Build / Typecheck (Frontend)** | ✅ PASS | Thành công, `0 Error(s)` | [ĐÃ XÁC MINH] `npx tsc -b --noEmit` tại `SmartMacro.Web` (exit code 0) |
| **Test (Backend)** | ✅ PASS | `201 Passed`, `0 Failed`, `0 Skipped` (2m 18s) | [ĐÃ XÁC MINH] `dotnet test SmartMacroEngine.slnx --configuration Release --no-build` |
| **Test (Frontend)** | ⚠️ N/A | Không xác định được lệnh test trong `SmartMacro.Web` | [ĐÃ XÁC MINH] `SmartMacro.Web/package.json:6-11` chỉ có `dev`, `build`, `lint`, `preview` |
| **Lint (Frontend)** | ✅ PASS | `0 warnings and 0 errors` trên 18 files (116 rules, 86ms) | [ĐÃ XÁC MINH] `npm run lint` (`oxlint`) tại `SmartMacro.Web` |
| **Dependency (Backend NuGet)** | ⚠️ WARN | **3 gói transitive có CVE ở `SmartMacro.Api`** (`System.Formats.Asn1` `5.0.0` **HIGH** `GHSA-447r-wph3-92pm`; `Azure.Identity` `1.10.3` Moderate; `Microsoft.Identity.Client` `4.56.0` Moderate/Low) và **6 gói transitive ở `SmartMacro.Tests`** (thêm `SQLitePCLRaw.lib.e_sqlite3` `2.1.6` HIGH, `System.Net.Http` `4.3.0` HIGH, `System.Text.RegularExpressions` `4.3.0` HIGH). Có 8 gói top-level có bản mới hơn (như `System.IdentityModel.Tokens.Jwt` `8.14.0` -> `8.23.0`). | [ĐÃ XÁC MINH] `dotnet list SmartMacro.Api/SmartMacro.Api.csproj package --vulnerable --include-transitive --no-restore` & `--outdated` |
| **Dependency (Frontend npm)** | ❌ HIGH VULN | **5 lỗ hổng mức HIGH** (`axios` `1.19.0`, `vite` `8.2.2`, `zod` `4.4.3`, `follow-redirects`, `source-map-js`). Có 20 gói npm có bản cập nhật mới hơn. | [ĐÃ XÁC MINH] `npm audit` (exit code 1) & `npm outdated` tại `SmartMacro.Web` |
| **TODO / FIXME / HACK / XXX** | ✅ CLEAN | **0 mục** trong mã nguồn chính (`SmartMacro.Api`, `SmartMacro.Tests`, `SmartMacro.Web/src`), **0 test bị skip** | [ĐÃ XÁC MINH] Quét regex `\b(TODO|FIXME|HACK|XXX|NotImplementedException)\b` trên toàn bộ `*.cs`, `*.ts`, `*.tsx` (loại trừ `bin/`, `obj/`, `node_modules/`) |

### Hạn chế của lần chạy này
- **Không chạy `gh` CLI (GitHub Issues/PRs)**: Bỏ qua vì ràng buộc an toàn cấm truy cập mạng ngoài việc kiểm tra dependency chuẩn.
- **Không chạy `dotnet ef database update` và `k6` load test (`load-tests/dashboard-load-test.js`)**: Bỏ qua vì rủi ro tác dụng phụ ghi vào SQL Server local hoặc khởi tạo tải mạng.
- **Không chạy `npm run build` ghi ra đĩa**: Chỉ chạy `npx tsc -b --noEmit` và `npm run lint` để đảm bảo chế độ CHỈ ĐỌC tuyệt đối với cây thư mục dự án.

## 4. Tiến độ

### Đã hoàn thành (Có bằng chứng)
- **Nền tảng Backend & Thuật toán cốt lõi (Phases 1–3)**:
  - Mô hình dữ liệu EF Core 8 Code-First với 11 thực thể và migrations đầy đủ (`InitialCreate`, `AddRefreshTokens`, `HashRefreshTokens`, `FixCycleTypeIdType`) [ĐÃ XÁC MINH: `SmartMacro.Api/Models/SmartMacroDbContext.cs`, `SmartMacro.Api/Migrations/`].
  - Bộ giải quy hoạch tuyến tính `MacroOptimizationEngine` dùng Google OR-Tools GLOP Solver, xử lý tách biệt lỗi native `SolverUnavailableException` (HTTP 503/500) thay vì trả về giả định `INFEASIBLE` [ĐÃ XÁC MINH: `SmartMacro.Api/Engines/MacroOptimizationEngine.cs`, commit `0636fb2`].
  - Xác thực JWT (15 phút) kèm Refresh Token rotation & revocation băm SHA256, BCrypt password hashing [ĐÃ XÁC MINH: `SmartMacro.Api/Services/AuthService.cs`, commit `4ab5352`].
  - Toàn bộ CRUD APIs cho `Users`, `Foods`, `FoodCategories`, `Inventory` (có `ExpiryDate`), `DailyTargets`, `Dashboard` (`Task.WhenAll`), và `Optimizations` (`generate-plan`) [ĐÃ XÁC MINH: `SmartMacro.Api/Controllers/`].
- **DevOps, Bảo mật & Hardening (Phase 4 — Release `v1.0.0`)**:
  - CI/CD GitHub Actions 4 stages (`pr-lint`, `build-and-test`, `security-scan` với CodeQL, `docker-build-push` kèm Trivy scan, `deploy-staging`) và workflow k6 load test [ĐÃ XÁC MINH: `.github/workflows/dotnet-ci.yml:1-329`, `.github/workflows/load-test.yml`].
  - Serilog structured JSON logging kèm `CorrelationId`, Rate Limiting (`AuthPolicy` và `research` — 5 req/phút), CORS tường minh, ForwardedHeaders cho Reverse Proxy, và Data Protection key persistence ra filesystem (`dp-keys`) [ĐÃ XÁC MINH: `SmartMacro.Api/Program.cs:23-240`, commits `11b3444`, `3a5ab2b`, `d64b2e7`].
  - Giải quyết xong cả 4 backlog issues từ Audit v3 (`#6`, `#7`, `#8`, `#9`) và merge vào `develop` / `main` [ĐÃ XÁC MINH: commits `d64b2e7`, `0636fb2`, `3a5ab2b`, `11b3444`, `a2bfc8b`].
- **Frontend Sprint 1 — Scaffolding & Auth Flow (`SmartMacro.Web`)**:
  - Khởi tạo ứng dụng React 19 + TypeScript + Vite + Tailwind CSS v4 + Zustand + Axios interceptor hỗ trợ Silent Token Refresh, trang `LoginPage`, `RegisterPage`, `ProtectedRoute` [ĐÃ XÁC MINH: commit `9e2b8b6`, `SmartMacro.Web/src/routes/AppRoutes.tsx:1-43`, `SmartMacro.Web/src/api/client.ts`].
- **AI Competitor Research & Scheduled Background Service (trên nhánh feature)**:
  - Xây dựng `IClaudeService` với Polly resilience retry, `TargetUrlValidator` chống SSRF (chặn IP nội bộ + allowlist domain), `PlaywrightPageContentFetcher` cào nội dung bằng headless Chromium, và `CompetitorResearchService` chống prompt injection [ĐÃ XÁC MINH: `SmartMacro.Api/Services/CompetitorResearchService.cs:40-132`, `SmartMacro.Api/Services/PlaywrightPageContentFetcher.cs:58-128`, commits `9759bbd`..`d78ff52`].
  - Xây dựng `CompetitorResearchBackgroundService` chạy định kỳ hoặc kích hoạt thủ công qua `Channel<bool>`, lưu lịch sử vào `CompetitorResearchHistoryStore`, và mở các endpoints `POST /api/research/analyze`, `GET /api/research/reports`, `GET /api/research/status`, `POST /api/research/trigger` kèm bộ 201 unit/integration tests pass 100% [ĐÃ XÁC MINH: `SmartMacro.Api/Controllers/ResearchController.cs:37-126`, `SmartMacro.Api/Services/CompetitorResearchBackgroundService.cs:11-165`, commit `d23b1ec`].

### Đang dở dang
- **Nhánh đang làm việc (`feature/scheduled-competitor-research`)**:
  - Commit cuối: `d23b1ec36ef2812c3309ae93ee2ba572ea339702` (`2026-10-27 00:20:04 +0700` — cách đây **4 ngày** không có commit mới) [ĐÃ XÁC MINH: `git log -1`].
  - Nhánh `feature/scheduled-competitor-research` (cùng nhánh tiền nhiệm `feature/ai-competitor-research` ở `7d28b33`) đang vượt trước `develop` (`97cf1b8`, commit cuối ngày `2026-08-21`) **8 commits** nhưng chưa được merge vào `develop` [ĐÃ XÁC MINH: `git log develop..HEAD --oneline`, `git branch -a -v`].
  - Nhánh `main` ở local (`a2bfc8b`) đang chậm hơn `origin/main` (`63123c9` - "Add MIT License to the project") 1 commit [ĐÃ XÁC MINH: `git branch -a -v`].
- **Thay đổi chưa commit trong Working Tree**:
  - Không có file tracked nào bị sửa (`git diff --stat` trống, `git stash list` trống), nhưng có **5 file untracked** ở thư mục gốc phục vụ việc xuất báo cáo kiến trúc PDF: `build_architectural_report.py`, `report_content.html`, `SmartMacro_Architectural_Report.pdf`, `test_chrome.pdf`, `test_render.pdf` [ĐÃ XÁC MINH: `git status`, `build_architectural_report.py:1-5`].
- **Frontend Sprints 2, 3, 4 (`SmartMacro.Web`)**:
  - Sau khi đăng nhập, route `/dashboard` hiện vẫn đang trỏ tới trang stub `DashboardPlaceholderPage.tsx` hiển thị lộ trình dự kiến cho Sprint 2 (Food Catalog & Inventory), Sprint 3 (Daily Targets & Chu kỳ tập luyện), và Sprint 4 (Flagship Optimization Dashboard) [ĐÃ XÁC MINH: `SmartMacro.Web/src/routes/AppRoutes.tsx:28-30`, `SmartMacro.Web/src/pages/DashboardPlaceholderPage.tsx:70-103`].
- **Tích hợp CI/CD & Docker cho các thành phần mới**:
  - Job `deploy-staging` trong `.github/workflows/dotnet-ci.yml` vẫn là bước placeholder (`echo "--- Replace this step with actual deploy command ---"`).
  - `SmartMacro.Web` đã có job `Frontend` độc lập trong `.github/workflows/dotnet-ci.yml` (`npm ci`, `npm run lint`, `npx tsc -b --noEmit`, `npm run build`), nhưng chưa có service trong `docker-compose.yml` [ĐÃ XÁC MINH: `.github/workflows/dotnet-ci.yml`, `docker-compose.yml:1-46`].
  - **Tồn kỹ thuật trong test**: Còn **7 test** trong `SmartMacro.Tests/IntegrationTests/ResearchIntegrationTests.cs` (dòng `71`, `103`, `151`, `193`, `218`, `265`, `288`) đang dùng `services.AddSingleton<IOptions<ResearchOptions>>(...)` cần đồng bộ sang `services.Configure<ResearchOptions>(...)` theo quy tắc `AGENTS.md` mục 7 [ĐÃ XÁC MINH: `SmartMacro.Tests/IntegrationTests/ResearchIntegrationTests.cs`].

### Bị hỏng hoặc rủi ro
- **[RỦI RO BẢO MẬT - CAO] Lỗ hổng Dependency trên cả Frontend và Backend**:
  - `SmartMacro.Web`: 5 gói báo lỗ hổng mức **HIGH** qua `npm audit`, đáng chú ý nhất là `axios` (`1.19.0` - SSRF/Prototype Pollution/Header Injection), `zod` (`4.4.3` - DoS memory exhaustion), `vite` (`8.2.2`), `follow-redirects`, `source-map-js` [ĐÃ XÁC MINH: `npm audit`].
  - `SmartMacro.Api`: Gói transitive `System.Formats.Asn1` `5.0.0` có lỗ hổng mức **HIGH** (`GHSA-447r-wph3-92pm`), kéo theo từ `Microsoft.EntityFrameworkCore.SqlServer` `8.0.10` / `Microsoft.Data.SqlClient` [ĐÃ XÁC MINH: `dotnet list SmartMacro.Api/SmartMacro.Api.csproj package --vulnerable --include-transitive --no-restore`].
- **[RỦI RO VẬN HÀNH - TRUNG BÌNH] Cấu hình Model ID của Anthropic và Playwright trong Docker**:
  - Tên model gợi ý đang đặt là `"claude-sonnet-5-5"` trong `.env.example:9` và `SmartMacro.Api/appsettings.json:37`, còn `docker-compose.yml:39` dùng `${ANTHROPIC_MODEL:-}` (không fallback cố định) [ĐÃ XÁC MINH]. Tên model gợi ý này cần được xác nhận trên tài liệu chính thức của Anthropic trước khi gọi API thật (đã ghi chú trong `README.md`); nếu model không tồn tại hoặc bị gỡ, `GlobalExceptionHandler` trả về `502 Bad Gateway` (`AI Model Unavailable`).
  - `Dockerfile` hiện dùng ảnh nền `mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim` và chỉ cài `wget` [ĐÃ XÁC MINH: `Dockerfile:15-21`], chưa cài đặt trình duyệt Chromium và thư viện hệ thống cho Playwright. Mặc dù `Research:Enabled` đang tắt (`false`) ở Production [ĐÃ XÁC MINH: `SmartMacro.Api/appsettings.json:42`], nếu bật `Research:Enabled=true` trong container Docker thì `PlaywrightPageContentFetcher` sẽ lỗi khi khởi chạy Chromium [SUY ĐOÁN].
  - `CompetitorResearchHistoryStore` lưu kết quả hoàn toàn trên bộ nhớ RAM (`List<CompetitorAnalysisResult>`, tối đa 100 bản ghi) [ĐÃ XÁC MINH: `SmartMacro.Api/Services/CompetitorResearchHistoryStore.cs:8-10`], nên lịch sử phân tích sẽ mất khi restart container/ứng dụng.
- **[LƯU Ý BẢO MẬT CẤU HÌNH] File cấu hình môi trường phát triển trong Git**:
  - File `.env` ở thư mục gốc đang có trên ổ đĩa nhưng đã được ignore an toàn trong `.gitignore` (không bị commit) [ĐÃ XÁC MINH: `git status`, `git ls-files`].
  - Tuy nhiên, repo có commit khóa JWT mẫu dùng cho môi trường dev/local tại `SmartMacro.Api/appsettings.Development.json:22`, giá trị fallback của `JWT_SECRET` và `SA_PASSWORD` trong `docker-compose.yml:9,34`, và token mẫu trong `postman/environments/Local - Dev.environment.yaml` [ĐÃ XÁC MINH: `git ls-files`]. Cần đảm bảo tuyệt đối không dùng các giá trị fallback này ở môi trường staging/production.

## 5. Các bước tiếp theo (xếp theo ưu tiên)

| Ưu tiên | Việc cần làm | Lý do | Độ khó | File / Module liên quan | Tiêu chí hoàn thành |
|---|---|---|---|---|---|
| **P1** | Vá các lỗ hổng bảo mật mức HIGH trong dependencies của Frontend (`npm`) và Backend (`NuGet`) | `npm audit` phát hiện 5 lỗ hổng HIGH (`axios`, `zod`, `vite`...) và `dotnet list package --vulnerable` phát hiện `System.Formats.Asn1` `5.0.0` (HIGH) trong `SmartMacro.Api`. | **S** | `SmartMacro.Web/package.json`, `SmartMacro.Web/package-lock.json`, `SmartMacro.Api/SmartMacro.Api.csproj`, `SmartMacro.Tests/SmartMacro.Tests.csproj` | `npm audit` trả về 0 vulnerabilities (exit code 0); `dotnet list package --vulnerable --include-transitive` trả về 0 lỗ hổng cho cả `SmartMacro.Api` và `SmartMacro.Tests`; toàn bộ test vẫn pass. |
| **P1** | Hợp nhất (PR & Merge) nhánh `feature/scheduled-competitor-research` vào `develop` và xử lý 5 file untracked | Nhánh feature hiện đã hoàn thiện code + 201 tests pass nhưng đang nằm riêng 4 ngày qua (vượt `develop` 8 commits); working tree đang vướng 5 file tạo báo cáo PDF chưa rõ cần lưu vào `docs/` hay đưa vào `.gitignore`. | **S** | `.gitignore`, `build_architectural_report.py`, `SmartMacro_Architectural_Report.pdf`, nhánh `feature/scheduled-competitor-research` -> `develop` | `git status` sạch hoàn toàn; PR từ `feature/scheduled-competitor-research` vượt qua CI (`Build & Test`, `Lint PR Title`) và được merge vào `develop`. |
| **P1** | Kiểm tra và xác nhận cấu hình `Anthropic:Model` (`claude-sonnet-5-5`) cùng tài liệu API cho `ResearchController` | Đảm bảo model ID mặc định hoạt động đúng với Anthropic API thật và cập nhật `README.md` (mục API Surface) bổ sung 4 endpoints `/api/research/*`. | **S** | `SmartMacro.Api/Options/AnthropicOptions.cs`, `SmartMacro.Api/appsettings.json`, `README.md` | Gọi thử nghiệm thành công với API key thật (hoặc xác nhận model ID hợp lệ) và `README.md` liệt kê đầy đủ các endpoints `/api/research/analyze`, `/reports`, `/status`, `/trigger`. |
| **P2** | Đồng bộ 7 test còn dùng `AddSingleton<IOptions<ResearchOptions>>` sang `services.Configure<ResearchOptions>` | Tuân thủ quy tắc `AGENTS.md` mục 7: tránh lệch giữa `IOptions` và `IOptionsMonitor` hoặc phụ thuộc ngầm vào file bị gitignore. | **S** | `SmartMacro.Tests/IntegrationTests/ResearchIntegrationTests.cs` | Cả 7 vị trí (dòng `71`, `103`, `151`, `193`, `218`, `265`, `288`) chuyển sang `services.Configure<ResearchOptions>(...)` và toàn bộ 205 tests pass. |
| **P2** | Triển khai các tính năng Frontend Sprints 2–4 trên `SmartMacro.Web` thay thế cho `DashboardPlaceholderPage` | Giao diện sau đăng nhập hiện chỉ là trang placeholder (`DashboardPlaceholderPage.tsx`), chưa kết nối với các API Inventory, DailyTargets, và Optimization/Dashboard đã có sẵn ở Backend. | **L** | `SmartMacro.Web/src/pages/`, `SmartMacro.Web/src/api/`, `SmartMacro.Web/src/routes/AppRoutes.tsx` | Người dùng đăng nhập trên Web có thể xem Dashboard thật (`/api/dashboard/{userId}/dashboard`), quản lý Inventory, thiết lập Daily Targets và kích hoạt tính toán thực đơn tối ưu (`generate-plan`). |
| **P3** | Hỗ trợ cài đặt Playwright Chromium tùy chọn trong `Dockerfile` hoặc tách worker cho AI Research khi chạy container | Nếu bật `Research:Enabled=true` trong môi trường Docker (`bookworm-slim`), Playwright sẽ cần trình duyệt Chromium và các gói thư viện hệ thống đi kèm. | **M** | `Dockerfile`, `docker-compose.yml` | Container chạy được kịch bản `POST /api/research/analyze` khi bật `Research:Enabled=true` mà không bị lỗi thiếu binary trình duyệt của Playwright. |

## 6. Câu hỏi cần chủ dự án trả lời
1. **Về 5 file untracked ở thư mục gốc** (`build_architectural_report.py`, `report_content.html`, `SmartMacro_Architectural_Report.pdf`, `test_chrome.pdf`, `test_render.pdf`): Bạn muốn lưu trữ báo cáo chính thức vào thư mục `docs/` rồi xóa các file nháp (`test_*.pdf`, `report_content.html`), hay thêm toàn bộ chúng vào `.gitignore`?
2. **Về mã model Anthropic mặc định (`"claude-sonnet-5-5"`)** tại `SmartMacro.Api/Options/AnthropicOptions.cs:16` và `appsettings.json:37`: Đây là model ID chủ đích của bạn hay cần điều chỉnh lại theo định danh chuẩn của Anthropic API?
3. **Về tính năng AI Competitor Research (`ResearchController`)**: Bạn có dự định lưu trữ lịch sử báo cáo phân tích đối thủ xuống cơ sở dữ liệu SQL Server (EF Core table) thay vì chỉ lưu trong RAM (`CompetitorResearchHistoryStore` tối đa 100 bản ghi, mất khi khởi động lại) trước khi merge vào `develop` không?
4. **Về trọng tâm phát triển tiếp theo sau khi merge nhánh Research**: Bạn muốn ưu tiên phát triển tiếp **Frontend Sprint 2–4** (`SmartMacro.Web` — Inventory, Daily Targets, Optimization Dashboard) hay xây dựng giao diện UI cho tính năng **Competitor Research**?

## 7. Bối cảnh để quay lại làm việc

### Cách chạy dự án & Lệnh thường dùng
- **Backend API (.NET 10)**:
  - Restore & Build: `dotnet build SmartMacroEngine.slnx --configuration Release`
  - Chạy toàn bộ 205 Unit & Integration Tests: `dotnet test SmartMacroEngine.slnx`
  - Cập nhật Database (SQL Server): `dotnet tool run dotnet-ef database update --project SmartMacro.Api --startup-project SmartMacro.Api`
  - Cấu hình API Key cho AI Research (Local User Secrets):
    `dotnet user-secrets set "Anthropic:ApiKey" "<your-api-key>" --project SmartMacro.Api`
  - Cài đặt trình duyệt Chromium cho Playwright (Local):
    `pwsh SmartMacro.Api/bin/Debug/net10.0/playwright.ps1 install chromium`
  - Chạy API: `dotnet run --project SmartMacro.Api` (Swagger UI tại `/swagger` khi chạy môi trường `Development`).
- **Frontend (`SmartMacro.Web`)**:
  - Chuyển vào thư mục: `cd SmartMacro.Web`
  - Chạy dev server (mặc định cổng `5173`, đã được cho phép trong CORS Development): `npm run dev`
  - Kiểm tra lint & kiểu dữ liệu: `npm run lint` và `npx tsc -b --noEmit`

### Quyết định kiến trúc quan trọng
- **Layered Architecture + Clean DI**: Tách biệt rõ `Controllers` -> `Services` (`Interfaces`) -> `Engines` (`IMacroOptimizationEngine` dùng Google OR-Tools GLOP) & `Models` (`SmartMacroDbContext`).
- **Bảo mật nhiều lớp**:
  - Xác thực JWT Access Token ngắn hạn (15 phút) + Refresh Token băm SHA256 lưu DB, có cơ chế tự động làm mới ngầm (Silent Refresh) ở Axios client phía Frontend (`SmartMacro.Web/src/api/client.ts`).
  - Tính năng AI Competitor Research mặc định tắt ở Production (`Research:Enabled = false`), bảo vệ chống SSRF hai lớp (trước khi mở trang qua `TargetUrlValidator` kiểm tra DNS/IP nội bộ + chặn chuyển hướng ngoài `AllowedHosts` ngay trong route interceptor của Playwright tại `PlaywrightPageContentFetcher.cs:72-105`), và bọc nội dung trang web trong thẻ `<competitor_page>` kèm chỉ thị chống Prompt Injection (`CompetitorResearchService.cs:63-90`).
  - Lập lịch tự động bằng `CompetitorResearchBackgroundService` (`BackgroundService` kết hợp `Channel<bool>` cho phép vừa chạy định kỳ theo `IntervalMinutes` vừa kích hoạt tức thời qua `POST /api/research/trigger`, dùng `SemaphoreSlim(1, 1)` chống chạy chồng chéo).
- **Quy trình GitFlow & CI**: Mọi tính năng mới đi từ nhánh `feature/*` -> mở PR vào `develop` (yêu cầu pass `Build & Test (.NET 8)`, `Lint PR Title` theo chuẩn Conventional Commits và `Frontend`) -> từ `develop` mở PR vào `main` để phát hành (`main` yêu cầu thêm `CodeQL Security Scan`, nhánh nguồn phải cập nhật với `main` và 1 approval).

### Nơi lần làm việc cuối dừng lại
- **Nhánh hiện tại**: `feature/scheduled-competitor-research`
- **Commit cuối cùng**: `d23b1ec` (`2026-10-27 00:20:04 +0700`) — *"feat(research): implement scheduled automated competitor research background service"*.
- **Trạng thái công việc gần nhất**: Đã hoàn thành toàn bộ phần lập lịch tự động cho Competitor Research (`CompetitorResearchBackgroundService`, `CompetitorResearchHistoryStore`, các endpoints `GET /api/research/reports`, `GET /api/research/status`, `POST /api/research/trigger`) và viết đầy đủ unit/integration tests (`CompetitorResearchScheduledTests.cs`, `ResearchIntegrationTests.cs` — tất cả 201 tests đều pass). Ngoài ra có tạo script `build_architectural_report.py` để kết xuất file `SmartMacro_Architectural_Report.pdf` (đang nằm ở dạng untracked tại thư mục gốc).
- **Cập nhật FIX-01 (`fix/research-background-service-shutdown` — PR #24 đã merge vào `develop`)**: Đã sửa race condition khi shutdown `CompetitorResearchBackgroundService` (loại bỏ `CancellationToken.None` khi chờ `_triggerChannel`, kiểm tra `stoppingToken.IsCancellationRequested` sau `Task.WhenAny`), thêm test `BackgroundService_StopAsync_WhenWaitingOnIntervalOrTrigger_StopsPromptly` (202/202 tests pass 10/10 lần liên tiếp) và thêm `--blame-hang-timeout 60s` vào `.github/workflows/dotnet-ci.yml`.
- **Cập nhật FIX-02 (`fix/ef-unicode-migration` — PR #25 đã merge vào `develop`)**: Đã bổ sung EF Core Migration `SupportUnicodeVietnameseColumns` cho 3 cột `NVARCHAR` (`users.full_name`, `foods.food_name`, `food_categories.category_name`) từ commit `1a175f9`, giúp `dotnet-ef migrations has-pending-model-changes` sạch hoàn toàn (exit code 0).
- **Cập nhật P0-00 (`feature/p0-00-sync-state`)**: Nâng `AutoMapper` từ `15.1.1` lên `15.1.4` trong `SmartMacro.Api.csproj` (xử lý dứt điểm cảnh báo `NU1903`, đạt `0 Warning(s)` khi build), bổ sung `AGENTS.md` và `audit_report.md` vào repo, đồng thời đồng bộ lại `PROJECT_STATUS.md` và `HISTORY.md`.
- **Cập nhật P0-01 (`feature/p0-01-cleanup-config`)**: Dọn cấu hình nhạy cảm theo quy tắc tối thiểu của dự án: thay mật khẩu/JWT cố định trong `.env.example` và `docker-compose.yml` bằng placeholder và cú pháp bắt buộc `${VAR:?message}`; gỡ theo dõi `SmartMacro.Api/appsettings.Development.json` khỏi Git (`git rm --cached`) và tạo `appsettings.Development.example.json`; bỏ hardcode tên model mặc định trong `AnthropicOptions.cs` để lấy hoàn toàn từ `appsettings.json` / biến môi trường `Anthropic__Model`, bổ sung xử lý lỗi rõ ràng (`502 Bad Gateway` - `"AI Model Unavailable"`) khi model không tồn tại hoặc bị gỡ kèm unit/integration tests (`205/205` tests pass), và cập nhật hướng dẫn `.env` / `dotnet user-secrets` trong `README.md`.
- **Cập nhật S0-02 (`feature/s0-02-frontend-ci`)**: Đưa quy tắc báo cáo kết thúc phiên (`AGENTS.md` mục 12 + `docs/walkthroughs/_TEMPLATE.md`) và quy tắc cấu hình test không phụ thuộc file bị gitignore (`AGENTS.md` mục 7) vào Git; thêm job `Frontend` chạy độc lập (`npm ci`, `npm run lint`, `npx tsc -b --noEmit`, `npm run build` trên Node 22 LTS) vào `.github/workflows/dotnet-ci.yml`; đồng bộ tên model gợi ý `claude-sonnet-5-5` trong `.env.example`, `SmartMacro.Api/appsettings.json` và `README.md` (kèm ghi chú xác nhận trên tài liệu Anthropic), chuyển `docker-compose.yml` sang `${ANTHROPIC_MODEL:-}` không fallback cố định; đồng thời ghi nhận mục tồn đồng bộ 7 test `AddSingleton<IOptions<ResearchOptions>>` trong `ResearchIntegrationTests.cs`.
- **Cập nhật UPG-01 (`feature/upg-01-dotnet10`)**: Nâng cấp toàn bộ Backend & Test lên **.NET 10 LTS** (`net10.0`, EF Core & ASP.NET Core `10.0.15`, `dotnet-ef 10.0.15`, `Swashbuckle.AspNetCore 10.3.1` với `Microsoft.OpenApi` v2, `System.IdentityModel.Tokens.Jwt 8.23.0`, `Azure.Identity 1.21.0`, `Microsoft.Identity.Client 4.92.0`), gỡ 3 gói inbox bị cảnh báo `NU1510` trên .NET 10, đổi `KnownNetworks` -> `KnownIPNetworks` tại `Program.cs`, cập nhật `CustomWebApplicationFactory` gỡ `IDbContextOptionsConfiguration<SmartMacroDbContext>` cho EF Core 10, nâng `Dockerfile` sang `sdk:10.0` / `aspnet:10.0` và CI `.github/workflows/dotnet-ci.yml` sang `DOTNET_VERSION: '10.0.x'` (giữ nguyên tên job `Build & Test (.NET 8)` do là required check). Kết quả kiểm tra: `dotnet build` đạt `0 Warning(s), 0 Error(s)`, `0` NuGet vulnerable packages, `dotnet-ef migrations has-pending-model-changes` sạch, `205/205` tests pass, Swagger UI (`/swagger/v1/swagger.json` & `/swagger/index.html`) trả HTTP 200 kèm `Bearer` scheme, và Frontend pass `lint`/`tsc`/`build`.
- **Cập nhật S1-01 (`feature/s1-meal-log`)**: Triển khai lát cắt dọc **Nhật ký bữa ăn (Meal Log)** cho Backend + Frontend: tái sử dụng bảng `meal_logs` hiện có, bổ sung EF Core migration additive `AddMealLogNoteAndSlotIndex` (thêm cột `note` `nvarchar(200)` nullable và index `IX_meallog_user_date_slot`, không có `Drop`, không đụng trigger `TRG_inventory_after_delete_nullify_meallogs`); xây dựng `MealLogDTOs`, `IMealLogService`, `MealLogService` (lưu snapshot macro tại thời điểm ghi, tính lại khi sửa `ConsumedGrams`, validate `ConsumedGrams` trong `(0, 5000]`, `LogDate` trong `[2020-01-01, today+1]`, `MealSlot` 4 bữa chuẩn, phân quyền cross-user trả HTTP `404 NotFound`), và `MealLogsController` (`/api/meal-logs`, `/summary`, `/{logId}`, `/slot`); bổ sung 22 unit + integration tests (`227/227` tests pass, `0 Warning(s)`); xây dựng Frontend module `SmartMacro.Web/src/components/meals/` (`MealLogPanel`, `MacroProgressBars`, `AddMealItemForm`, `MealSlotList`), `mealLog.api.ts`, `mealLog.types.ts` và chỉ nhúng tab `<MealLogPanel />` vào `DashboardPlaceholderPage.tsx` (0 logic mới, pass `oxlint`/`tsc`/`vite build`).
- **Cập nhật D0-01 PR 1 (`feature/d0-01-azure-readiness`)**: Chuẩn bị Backend cho Azure App Service + Azure SQL serverless: (a) auto-migration chỉ chạy khi `Database:AutoMigrateOnStartup` bật, không đặt thì mặc định `true` ở Development và `false` ở môi trường khác; migrate lỗi ngoài Development thì ghi log và ném lại; (b) `UseSqlServer` bật `EnableRetryOnFailure(5, 15s)` và `CommandTimeout(60)` (repo không có transaction thủ công: `git grep BeginTransaction` rỗng); (c) fail-fast ngoài Development khi `Jwt:Key` rỗng/< 32 byte/còn placeholder hoặc `DefaultConnection` rỗng/còn placeholder (`YOUR_*`, `CHANGE_ME`), thông báo chỉ nêu tên khóa, tiến trình thoát mã `1`; (d) `appsettings.Production.json` để trống `Jwt:Key`/`DefaultConnection`, xóa domain `example.com` khỏi `Cors:AllowedOrigins`; (e) Serilog ghi file chỉ khi `FileLogging:Enabled=true` (`false` ở Production); `docker-compose.yml` đặt `Database__AutoMigrateOnStartup=true`, `FileLogging__Enabled=true` để giữ hành vi cũ; (f) thêm `docs/deploy/AZURE_APP_SETTINGS.md`. Thêm 33 test (`260/260` pass, `0 Warning(s)`). Chưa có workflow deploy (PR 2) và chưa sửa `DateTime.Now` (task riêng).
- **Cập nhật D0-01 PR 2 (`ci/d0-01-azure-deploy-workflow`)**: Thêm `.github/workflows/deploy-azure.yml` deploy `SmartMacro.Api` lên Web App `smartmacro-api-ivan` (App Service Linux, kiểu Code): chỉ chạy tay (`workflow_dispatch`), `concurrency` không chồng và không hủy deploy đang chạy, `timeout-minutes: 15` mỗi job, quyền mặc định `contents: read` và chỉ job deploy có `id-token: write`; job `build` publish framework-dependent không chỉ định RID, `UseAppHost=false` (giống `Dockerfile`, mang theo `runtimes/linux-x64/native` của OR-Tools), kiểm tra gói rồi upload artifact; job `deploy` (GitHub Environment `production`) chặn gói rỗng, đăng nhập OIDC bằng `azure/login@v3` (không publish profile, không mật khẩu tĩnh), deploy bằng `azure/webapps-deploy@v3`, smoke check chỉ `GET /health` (12 lần x 15 giây) với URL ưu tiên biến Environment `AZURE_WEBAPP_URL`, nếu rỗng mới dùng output `webapp-url`, cả hai rỗng thì đỏ; không gọi `/health/ready`. Thêm `docs/deploy/DEPLOY_WORKFLOW.md` (federated credential, role Website Contributor, Environment và secret, lỗi thường gặp, quay lại bản trước, kiểm tra tay sau lần deploy đầu). Không đổi code ứng dụng, không sửa `dotnet-ci.yml`. Chưa chạy workflow thật trên Azure (chủ dự án chạy sau khi làm các bước tay).

- **Cập nhật PR3 (`fix/utc-vietnam-clock`)**: Thêm `IAppClock`/`AppClock` (`TimeProvider` + `TimeZoneInfo`, mặc định `Asia/Ho_Chi_Minh`, fallback `SE Asia Standard Time`, ghi đè `App:TimeZoneId`); `DailyTarget`, `Dashboard`, `Inventory`, `MealLog` (kể cả `ValidateLogDate`) và `Optimization` lấy "hôm nay" theo ngày Việt Nam, `CreatedAt`/`UpdatedAt` của các service này lưu UTC. `IAppClock` được resolve ngay sau `Build()` nên thiếu múi giờ làm app dừng lúc khởi động (đã chạy tay: exit code 1, thông báo nêu `App:TimeZoneId`). `279/279` test pass, không đổi schema. Chưa kiểm chứng tzdata trên App Service Linux (kiểm bằng `/health` sau deploy). Lỗi còn lại: `DashboardPlaceholderPage.tsx:82-84` tính ngày UTC ở client (làm ở S3); `DateTime.UtcNow` ở `AuthService`, `FoodService`, `Competitor*` giữ nguyên có chủ đích.

- **Cập nhật S2-01 bước 0 (`docs/s2-01-survey`, chỉ khảo sát)**: Khảo sát dữ liệu thực phẩm Việt Nam từ *Bảng thành phần thực phẩm Việt Nam* (Viện Dinh dưỡng, NXB Y học 2007; file PDF nằm ngoài repo). Đã trích đủ 526/526 thực phẩm. Tên món dùng font TCVN3 nên phải chuyển sang Unicode. So chéo hai chế độ `pdftotext` khớp 4734/4734 trường; chỉ 2/526 món lệch công thức năng lượng 4P+4G+9L (Riềng; rượu trắng do có cồn). Đề xuất 114 món có số trang nguồn tại `docs/data/S2-01_candidate_foods.csv`, trong đó 9 món bị đánh dấu nghi ngờ (lipid "-" hoặc thiếu tỷ lệ thải bỏ). Bản export bảng `foods` của chủ dự án có 377 món USDA (`source='usda'`), không có "34 món demo". Chi tiết, đề xuất schema (`SourceFoodCode`, `SourceRef`, `WastePct`, `IsEstimated`, `NameEn`), phương án seed và phương án món chế biến sẵn ở `docs/walkthroughs/2026-12-06_S2-01-step0.md`. Phát hiện `MealLogService.UpdateMealLogAsync` luôn tính lại snapshot từ giá trị `Food` hiện tại (`MealLogService.cs:211-215`). Chưa đổi Models, migration, seed hay code; đang chờ chủ dự án quyết định trước bước 1.

- **Cập nhật S2-01 bước 1 (`feature/s2-01-vtn-foods`)**: Nạp 114 thực phẩm VTN-FCT 2007 (Viện Dinh dưỡng, NXB Y học 2007) thành bản ghi mới `source='vtn_fct_2007'`; 377 món USDA và món người dùng giữ nguyên. Migration chỉ thêm `AddFoodSourceReference`: cột `source_food_code int NULL`, `source_ref nvarchar(100) NULL` và unique index có lọc `UQ_foods_source_code` trên `(source, source_food_code)`. Dữ liệu là JSON nhúng trong assembly (`SmartMacro.Api/Data/Seed/vtn_fct_2007_foods.json`). `ReferenceDataSeeder` chạy sau migrate khi cờ `Database:SeedReferenceData` bật (không đặt thì chỉ bật ở Development; `docker-compose.yml` đặt `true`), idempotent theo `(Source, SourceFoodCode)`, cập nhật tên/danh mục/macro/`SourceRef` cho dòng `CreatedBy IS NULL`, bỏ qua dòng có `CreatedBy`, không bao giờ xóa; cờ tắt thì không mở kết nối DB. 8 món lipid "-" của danh sách bước 0 được thay bằng 8 món cùng danh mục (bảng ở walkthrough bước 1, cần chủ dự án kiểm tay). Thêm `tools/vtn_fct/extract_vtn_fct.py` (yêu cầu Poppler, tái tạo được file seed), ADR `docs/decisions/0001-vtn-fct-2007-reference-foods.md`, mục 4 "nạp dữ liệu lên Azure một lần" trong `docs/deploy/AZURE_APP_SETTINGS.md`. `311/311` test pass. Chạy tay trên DB tạm LocalDB: lần 1 thêm 114 món và 4 danh mục, lần 2 không đổi 114. Chưa seed lên Azure. Rủi ro còn lại: `UpdateMealLogAsync` vẫn luôn tính lại snapshot (không sửa theo phạm vi task).

- **Cập nhật S3-01 bước 0 (`docs/s3-01-survey`, chỉ khảo sát)**: Khảo sát gợi ý bài tập theo luật (BMR Mifflin-St Jeor, TDEE, MET). Kết quả chính:
  - Hồ sơ có sẵn: `DateOfBirth`, `BiologicalSex`, `ActivityLevel`, `GoalType` trong `users`. Cân nặng/chiều cao có bảng `user_body_metrics` nhưng **không có API, service hay màn hình nào** đọc/ghi. `activity_logs`, `training_cycle_types`, `macro_adjustment_rules`, `user_training_schedule` cũng chưa được dùng.
  - Tập giá trị `activity_level`/`goal_type` lệch giữa Chương 3, frontend và backend; backend không validate.
  - `DailyTarget` do người dùng nhập tay; repo chưa có BMR/TDEE ở đâu.
  - Lỗi ngày UTC ở `DashboardPlaceholderPage.tsx:81-85` chỉ ảnh hưởng hạn dùng mặc định của kho.
  - Đề xuất: MET từ *2024 Adult Compendium* (bài báo CC BY-NC-ND 4.0; website cho phép dùng; áp dụng cho 19–59 tuổi); PAL theo FAO/WHO/UNU 2004 Bảng 5.3; dữ liệu MET dạng JSON nhúng; chỉ gợi ý, không lưu nhật ký tập; dùng `user_body_metrics` có sẵn, tức **0 migration**; tính kcal bù bằng MET thuần (MET − 1).
  - Bộ luật R0–R7 có ví dụ số cho 4 hồ sơ, phác API (`/api/body-metrics`, `/api/workout-suggestions/today`) và 18 câu hỏi kèm đề xuất mặc định, tất cả ở `docs/walkthroughs/2026-12-07_S3-01-step0.md`.
  - Chưa đổi code, Models, migration hay frontend; chưa điền số MET (chờ chủ dự án xác nhận từ nguồn). `311/311` test pass trên nhánh này.

- **Cập nhật S3-02 (`feature/s3-02-workout-suggestions-api`, backend, 0 migration)**: Thêm API gợi ý bài tập theo luật.
  - Endpoint mới:
    - `GET /api/body-metrics/latest`;
    - `PUT /api/body-metrics/{date}`: upsert vào bảng `user_body_metrics` có sẵn, không lưu BMR;
    - `GET /api/workout-suggestions/today`: ngày lấy từ `IAppClock.Today`.
    - userId lấy từ JWT, không có trong URL.
  - Tính toán là hàm thuần trong `Engines/`:
    - `EnergyCalculator`: BMR Mifflin-St Jeor, tuổi tròn năm, PAL 1,40/1,55/1,85/2,20/2,40 trong các khoảng FAO 2004 Bảng 5.3;
    - `WorkoutSuggestionEngine`: luật R0–R7, MET thuần (MET − 1), làm tròn lên 5 phút, trần 60 phút, `sedentary`/`light` chỉ MET < 6, tối đa 3 phương án theo Q1a, bulking chỉ gợi ý tập sức mạnh, F = max(BMR, 1200/1500), luôn có disclaimer.
    - Hằng số có ghi nguồn nằm ở `EnergyRuleConstants`.
  - Dữ liệu: 13 hoạt động 2024 Adult Compendium do chủ dự án đối chiếu, dạng JSON nhúng trong assembly.
  - Tài liệu: ADR `docs/decisions/0002-workout-suggestions.md`.
  - Kiểm tra: `424/424` test pass (thêm 113 ca); build `0 Warning(s)`; `has-pending-model-changes` sạch; gói `dotnet publish` có tài nguyên MET (đọc được 13 mục từ DLL).
  - Chạy tay trên DB tạm LocalDB với hồ sơ A cho đúng BMR 1673,75 / TDEE 3096,44 / E 2596,44; DB tạm đã xóa.
  - Frontend chưa đổi (task S3-03).
  - Còn lại: Chương 3 cần chỉnh theo thiết kế mới; năm in của trích dẫn AHA/ACC/TOS cần đối chiếu; hai `PUT` đồng thời cùng ngày có thể trả 500.

- **Cập nhật S3-03 (`feature/s3-03-dashboard-workout-panel`, chỉ frontend)**: Hiển thị gợi ý bài tập trên tab tổng quan.
  - Mới: `components/dashboard/WorkoutSuggestionPanel.tsx`, `WorkoutSuggestionResult.tsx`, `BodyMetricForm.tsx`, `api/workout.api.ts`, `types/workout.types.ts`, `lib/date.ts`. Placeholder chỉ thêm 1 import và 1 dòng JSX cho panel.
  - Đã sửa lỗi ngày UTC của hạn dùng mặc định trong kho (ghi ở PR3): bỏ `getFutureDateString`, dùng `getLocalDateString`.
  - Kiểm tra: `lint`/`tsc`/`build` exit 0; backend build `0 Warning(s)`, `424/424` test pass; chạy thử API thật trên DB tạm LocalDB và kiểm giao diện bằng Edge headless (56 PASS, 0 FAIL); DB tạm đã xóa. Frontend chưa có test tự động trong repo.
  - Chưa chạy trên Azure/Vercel. Cần deploy backend lên Azure trước khi đưa frontend lên production.
  - Phát hiện lỗi log có sẵn: `UseExceptionHandler` đứng trước `UseSerilogRequestLogging` (`Program.cs:224-225`) nên 404/400 dự kiến bị ghi là `Error` "500". Chưa sửa.

- **Cập nhật S2-02 (`feature/s2-02-usda-foods`, 0 migration)**: Nạp bộ thực phẩm USDA bằng seeder, cùng cơ chế với VTN (dữ liệu nhúng + cờ `Database:SeedReferenceData`).
  - **Ba database**:
    - Bản xuất 377 món USDA lấy từ **DB cũ `SmartMacroEngine`**. DB này chỉ có migration `InitialCreate` và **không phải** DB mà app dùng ở Development.
    - DB của app có 35 món (34 `system_verified`, 1 `user_submitted`), 0 USDA, còn thiếu migration `AddFoodSourceReference`.
    - Azure (tại thời điểm S2-02) có 114 VTN, 0 USDA, và không có 34 món `system_verified`.
  - **Dữ liệu**:
    - `Data/Seed/usda_foods.json` có 377 mục. Mã là **mã nội bộ SmartMacro** (= food_id ở DB cũ); nguồn và phiên bản USDA **chưa xác định**.
    - Giữ tên 19 danh mục USDA gốc (phương án A).
    - 47 nhóm trùng tên: 328 mục chuẩn, 49 mục có `duplicateOf` trỏ về mã nhỏ nhất.
    - NBSP ở 2 tên được đổi thành khoảng trắng; 21 mục được miễn kiểm tra năng lượng (ngưỡng 10%).
    - Sinh lại được bằng `tools/usda_foods/build_usda_seed.py` (hai lần chạy cùng SHA-256).
  - **Seeder**:
    - Thêm `ReferenceSeedPolicy`. VTN (`UpdateInPlace`) giữ nguyên hành vi; các test VTN không sửa dòng nào và vẫn pass.
    - USDA (`InsertAndReclaim`): không ghi đè dinh dưỡng, nhận lại dòng cũ chưa có mã (khớp tên chuẩn hóa + 5 giá trị, ghép theo thứ tự), không chèn mục trùng, mục mơ hồ thì không chèn.
    - Khởi động seed VTN rồi USDA, mỗi bộ một transaction.
  - **Kiểm tra**:
    - build `0 Warning(s)`; `446/446` test pass (thêm 22); `has-pending-model-changes` sạch; đọc được 377 mục từ DLL đã publish.
    - Chạy tay trên DB tạm LocalDB:
      - (i) DB trống: VTN thêm 114, USDA thêm 328, trùng không chèn 49;
      - (ii) chạy lại: không đổi;
      - (iii) DB có sẵn 377 dòng cũ: nhận lại 377, thêm 0, checksum giá trị không đổi, mã = food_id;
      - (iv) DB có 35 món giả lập: tổng 477, 35 món không đổi.
    - DB tạm đã xóa. Frontend không đổi.
  - **Tài liệu**: ADR `docs/decisions/0003-usda-reference-foods.md` (có bảng ánh xạ 19 → 4 danh mục ở mục "Việc để sau"); mục 4 của `docs/deploy/AZURE_APP_SETTINGS.md` thành thủ tục chung cho VTN và USDA.
  - **Chưa làm**:
    - Chưa nạp lên Azure trong phiên S2-02. Chủ dự án đã nạp ngày 2026-12-08 (xem REL-01).
    - Chủ dự án cần **sao lưu DB của app** trước lần chạy Development đầu tiên sau khi merge.
    - Nguồn và giấy phép bộ USDA, cũng như nguồn của 34 món `system_verified`, chưa xác định.

- **Cập nhật REL-01 (`docs/rel-01-release-prep`, chuẩn bị phát hành `develop` → `main`)**:
  - **Phạm vi**: `main` vẫn ở bản v1.0.0 (2026-08-21). `git log main..develop` có 134 commit (89 thường, 45 merge), `220 files changed`, 3 migration mới (`SupportUnicodeVietnameseColumns`, `AddMealLogNoteAndSlotIndex`, `AddFoodSourceReference`). Bản phát hành gồm FIX-01, FIX-02, P0-00, P0-01, S0-02, UPG-01, S1-01, D0-01, PR3, S2-01, S3-01, S3-02, S3-03, S2-02.
  - **Azure (theo xác nhận của chủ dự án)**: ngày 2026-12-08 đã nạp VTN-FCT 2007 và USDA, đã tắt `Database__SeedReferenceData`. Số dòng log seed và SHA đã deploy: chưa xác định. 34 món `system_verified` chưa có trên Azure.
  - **Kiểm tra trên `develop` (`9822aa3`)**: build `0 Warning(s)`, `446/446` test pass, `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0 (cảnh báo chunk 535 kB > 500 kB).
  - **CI**: check bắt buộc trên `main` là `CodeQL Security Scan`, `Build & Test (.NET 8)`, `Lint PR Title`, `Frontend` (`strict`, 1 approval); trên `develop` là `Build & Test (.NET 8)`, `Lint PR Title`, `Frontend`. Tên job `Build & Test (.NET 8)` khớp check bắt buộc dù chạy .NET 10. `deploy-azure.yml` chỉ chạy tay; Environment `production` không có quy tắc duyệt.
  - **Git**: nhánh docs merge `origin/main` (commit LICENSE `63123c9`, nội dung giống hệt) để `develop` cập nhật với `main`.
  - **Backlog còn lại**:
    - `UseExceptionHandler` đứng trước `UseSerilogRequestLogging` (`Program.cs:224-225`): 404/400 bị ghi log là `Error` "500".
    - `MealLogService.UpdateMealLogAsync` luôn tính lại snapshot từ giá trị `Food` hiện tại.
    - Hai `PUT /api/body-metrics/{date}` đồng thời cùng ngày có thể trả 500.
    - `UsersController` `{id}` và `GET /api/dashboard/{userId}/dashboard` không kiểm tra quyền sở hữu.
    - 34 món `system_verified` chưa có trên Azure; nguồn của chúng và nguồn/giấy phép bộ USDA chưa xác định; ánh xạ 19 → 4 danh mục USDA (ADR 0003) để sau.
    - Chương 3 cần chỉnh theo thiết kế mới; năm in trích dẫn AHA/ACC/TOS cần đối chiếu.
    - Frontend chưa có test tự động; `DashboardPlaceholderPage.tsx` còn lớn; bundle > 500 kB.
    - 7 test còn dùng `AddSingleton<IOptions<ResearchOptions>>` trong `ResearchIntegrationTests.cs`.
    - README thiếu nhiều endpoint; `CONTRIBUTING.md` lỗi thời (cho force-push `develop`, dùng `git add .`, thiếu check `Frontend`).
    - tzdata trên App Service Linux và trạng thái frontend trên Vercel: chưa xác định.

- **Cập nhật SEC-01 (`fix/sec-01-ownership-checks`, 0 migration, không đổi frontend)**: Chặn truy cập dữ liệu của người dùng khác và sửa thứ tự middleware log.
  - **Quyền sở hữu**: `GET`/`PUT`/`DELETE /api/users/{id}` và `GET /api/dashboard/{userId}/dashboard` so id trong URL với `ClaimTypes.NameIdentifier` của JWT. Id của người khác trả 404, giống hệt id không tồn tại (theo quy ước 404 sẵn có của `MealLog`/`Inventory`/`DailyTarget`). Kiểm tra nằm ở controller, trước khi gọi service. URL không đổi.
  - **Danh mục dùng chung**: `PUT`/`DELETE /api/foods/{id}` và `/api/food-categories/{id}` luôn trả 403 ProblemDetails, không gọi service, không chạm DB. `GET`/`POST` giữ nguyên. Frontend không gọi các route bị chặn.
  - **Lỗi 401**: `UnauthorizedAccessException` (do các `GetUserId()` ném khi thiếu claim) trả 401 ProblemDetails với thông điệp cố định, thay vì 500.
  - **Log**: thứ tự mới là `UseForwardedHeaders` → `UseSerilogRequestLogging` → `UseExceptionHandler`. Request bị ngoại lệ đã xử lý được ghi đúng status (404/400) ở mức Information.
  - **Kiểm tra**: build `0 Warning(s)`, `467/467` test pass (thêm 21), `has-pending-model-changes` sạch, frontend `lint`/`tsc`/`build` exit 0. Chạy tay trên DB tạm LocalDB `SmartMacroSecCheck_SEC01` với 2 người dùng: 22 PASS, 0 FAIL; log không có dòng `Error`; DB tạm đã xóa.
  - **Đã đóng từ backlog REL-01**: kiểm tra quyền sở hữu ở `UsersController {id}` và `dashboard/{userId}`; thứ tự middleware log.
  - **Backlog mới**:
    - phân quyền admin cho danh mục thực phẩm dùng chung (hiện `PUT`/`DELETE` bị chặn hoàn toàn);
    - ghi `CreatedBy` khi tạo món (`FoodService.CreateFoodAsync` chưa ghi), để sau này cho phép người tạo sửa món của mình;
    - với body không hợp lệ, `PUT /api/foods/{id}` và `PUT /api/food-categories/{id}` trả 400 thay vì 403, vì kiểm tra model của `[ApiController]` chạy trước action (đã kiểm bằng test tạm, không commit). Không có thay đổi dữ liệu nào xảy ra.

- **Cập nhật F1 (`feature/f1-progress`, 0 migration)**: Tab "Tiến trình" cho calories, macros và cân nặng.
  - **API**: `GET /api/progress?metric=calories|macros|weight&days=7|30|90`, chỉ dữ liệu của người dùng đang đăng nhập. Tham số sai trả 400.
    - Mỗi ngày giờ Việt Nam một điểm; ngày không có dữ liệu là `null`, không phải 0.
    - Mục tiêu hiệu lực của ngày D là `DailyTarget` có `TargetDate` lớn nhất mà ≤ D (vẽ thành đường bậc thang).
    - "Đạt" khi lệch ≤ 10% so với mục tiêu của ngày đó (lựa chọn thiết kế); ngày không có mục tiêu không vào mẫu số.
    - Calories/macros không tính hôm nay vào thống kê; cân nặng có tính.
    - Tổng ngày dùng đúng quy tắc của `MealLogService.GetDailySummaryAsync`; `MealLogService` không bị sửa.
  - **Code**: `ProgressService`, `ProgressController`, `ProgressDTOs`; `Program.cs` thêm đúng một dòng `AddScoped`.
  - **Frontend**: `components/progress/` (panel, chart, thẻ tóm tắt). Tab tải lười (`React.lazy`); thêm `recharts` 3.11.3 và `react-is`. Bundle chính 535.28 kB → 537.64 kB; recharts nằm ở chunk riêng 462.13 kB, chỉ tải khi mở tab.
  - **Tài liệu**: ADR `docs/decisions/0004-progress-api.md`.
  - **Kiểm tra**: build `0 Warning(s)`; `493/493` test pass (thêm 47); `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0. Chạy tay trên DB tạm LocalDB và kiểm giao diện bằng Edge headless: 23 PASS, 0 FAIL. DB tạm đã xóa.
  - **Còn lại**:
    - `npm audit` báo 2 lỗ hổng của `react-router`/`react-router-dom` (1 high, 1 moderate) có từ trước F1;
    - `GlobalExceptionHandler` trả `ProblemDetails` với Content-Type `application/json` thay vì `application/problem+json`;
    - README chưa liệt kê `/api/progress`, cũng như nhiều endpoint khác.


- **Cập nhật F4 (`feature/f4-onboarding`, 0 migration)**: Wizard đăng ký 4 bước và whitelist hồ sơ khi đăng ký.
  - **Backend**: `POST /api/auth/register` kiểm tra `biologicalSex` (`male`/`female`), `activityLevel` (5 khóa của `PalByActivityLevel`) và `goalType` (`GoalTypes`), lấy từ `EnergyRuleConstants`.
    - Giá trị được chuẩn hóa (trim, chữ thường) rồi mới lưu.
    - Ngày sinh phải trong `[1900-01-01, IAppClock.Today]`; mốc 1900 là lựa chọn thiết kế.
    - Sai thì trả 400 ProblemDetails. Email trùng vẫn trả 409 và vẫn được kiểm tra trước.
    - URL, DTO, đăng nhập và schema không đổi. `AuthService` nhận thêm `IAppClock`.
  - **Test**: thêm 24 test (19 unit, 5 integration). 12 file integration test đổi payload `"active"` → `"moderate"`, `"maintain"` → `"maintenance"`, không đổi logic hay assertion.
  - **Frontend**: `/register` thành wizard `components/onboarding/` gồm 4 bước: Mục tiêu, Mức vận động, Thông tin cơ thể, Tài khoản.
    - Có thanh tiến độ và nút Quay lại; dữ liệu được giữ khi quay lại; hiển thị tốt ở 390px.
    - Sau khi tạo tài khoản: lưu số đo đầu tiên qua `PUT /api/body-metrics/{date}`. Nếu bị 400 "ngày ở tương lai", thử lại một lần với ngày hôm trước. Lỗi khác chỉ hiện cảnh báo, tài khoản vẫn được tạo.
    - Màn hình tóm tắt lấy số từ `GET /api/workout-suggestions/today`; frontend không tính BMR/TDEE.
    - Token được gắn theo từng request; `setAuth` chỉ chạy khi bấm "Vào trang chính".
    - Không đổi route, store, `client.ts`, `useAuth`, `LoginPage` hay `DashboardPlaceholderPage`. Không thêm package.
  - **Tài liệu**: ADR `docs/decisions/0005-onboarding-and-profile-whitelist.md`.
  - **Kiểm tra**: build `0 Warning(s)`; `538/538` test pass (514 trên `develop` + 24); `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0, bundle chính 537,64 kB → 549,81 kB. Chạy tay trên DB tạm LocalDB `SmartMacroF4Check_20261208114506` và kiểm giao diện bằng Edge headless ở 390px: 66 PASS, 0 FAIL. DB tạm đã xóa.
  - **Backlog mới**:
    - `PUT /api/users/{id}` vẫn nhận giá trị hồ sơ tùy ý (chưa áp whitelist);
    - dữ liệu cũ có giá trị sai (như `'string'`) chưa được rà hay sửa;
    - nút "Đăng xuất" ở màn hình hẹp chỉ có biểu tượng, không có `title` hay `aria-label` (`DashboardPlaceholderPage.tsx`);
    - việc thử lại với ngày hôm trước dựa vào chữ "tương lai" trong thông điệp của `BodyMetricService`;
    - Chương 3 vẫn dùng tập giá trị khác code (`very_active`, `cut`/`maintain`/`bulk`/`recomp`).

- **Cập nhật F2 (`feature/f2-daily-log`, 1 migration `AddDailyLogs`)**: Nhật ký hằng ngày nhập tay gồm nước uống, bước chân và giờ ngủ.
  - **Schema** (chỉ thêm 2 bảng, FK tới `users` dùng `ON DELETE CASCADE` như các bảng thuộc user khác, không có CHECK):
    - `water_logs`: mỗi lần uống một dòng; index `IX_water_user_date`;
    - `daily_checkins`: một dòng mỗi người mỗi ngày (`steps`, `sleep_minutes` cho phép null); unique `UQ_daily_checkins_user_date`.
  - **API** (user lấy từ JWT, ngày theo `IAppClock`, ngày tương lai trả 400 ở mọi endpoint):
    - `GET`/`POST /api/water-logs`, `DELETE /api/water-logs/{id}` (của người khác trả 404);
    - `GET /api/daily-checkins`, `PUT /api/daily-checkins/{date}` (ghi đè cả hai trường; cả hai `null` là xóa dữ liệu ngày, trả 200).
    - Giới hạn (lựa chọn thiết kế): mỗi lần uống 1–5000 ml, bước 0–100000, ngủ 0–1440 phút. Giờ ngủ tính cho ngày thức dậy.
  - **Frontend**: thẻ "Nhật Ký Hằng Ngày (nhập tay)" dưới gợi ý bài tập ở tab tổng quan (`components/dashboard/DailyLogPanel.tsx`, `WaterLogSection.tsx`, `DailyCheckinForm.tsx`). Placeholder chỉ thêm 1 import và 1 dòng JSX. Không có mục tiêu nước.
  - **Tài liệu**: ADR `docs/decisions/0005-daily-log.md`; script SQL idempotent và các bước deploy Azure ở `docs/walkthroughs/2026-12-08_F2.md`.
  - **Kiểm tra**: build `0 Warning(s)`; `565/565` test pass (thêm 51); `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0. Chạy tay trên LocalDB tạm (migrate từ đầu, và nâng cấp DB đang ở `AddFoodSourceReference` có dữ liệu bằng script idempotent): 38 PASS, 0 FAIL, dữ liệu cũ không đổi. Kiểm giao diện bằng Edge headless: 21 PASS, 0 FAIL. DB tạm đã xóa.
  - **Azure**: chưa áp migration. Chủ dự án cần chạy script SQL **trước** khi deploy code.
  - **Backlog mới**:
    - hai `PUT /api/daily-checkins/{date}` đồng thời cho cùng một ngày có thể trả 500 (giống `body-metrics`);
    - biểu đồ nước/bước/ngủ trên trang Tiến trình (nhiệm vụ sau);
    - script **không idempotent** do EF sinh cho `AddFoodSourceReference` lỗi khi chạy nguyên batch bằng `sqlcmd` (`Invalid column name 'source_food_code'`), vì `ALTER TABLE ADD` và `CREATE INDEX` trên cột đó nằm chung một batch. Không ảnh hưởng tới `Migrate()` hay script idempotent của F2.

- **Cập nhật F1b (`feature/f1b-progress-daily`, 0 migration)**: Tab "Tiến trình" thêm nước, bước chân và giấc ngủ.
  - **Azure**: theo xác nhận của chủ dự án ngày 2026-12-08, migration `AddDailyLogs` đã có trên Azure (F2 đã deploy). Điều này thay cho dòng "chưa áp migration" của mục F2.
  - **API**: `GET /api/progress` nhận thêm `metric=water|steps|sleep` (series `water_ml`, `steps`, `sleep_hours`). Không có mục tiêu. Ngày chưa nhập là `null`.
    - Nước và bước chân không tính hôm nay vào thống kê; giấc ngủ có tính.
    - Mỗi chỉ số một truy vấn theo user từ JWT; nước cộng trên SQL vì `amount_ml` là số nguyên.
    - DTO và hành vi của calories/macros/weight không đổi; thông báo 400 liệt kê đủ 6 giá trị.
  - **Frontend**: thêm 3 lựa chọn, vẽ cột, ghi chú dữ liệu nhập tay; trung bình giấc ngủ hiện dạng "7 giờ 20 phút".
  - **Tài liệu**: ADR `docs/decisions/0004-progress-api.md` thêm mục 4.
  - **Kiểm tra**: build `0 Warning(s)`; `609/609` test pass (thêm 20); `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0. Chạy tay trên DB tạm LocalDB `SmartMacroF1bCheck_20261208140915` và Edge headless: 36 PASS, 0 FAIL. DB tạm đã xóa.
  - **Đã đóng từ backlog F2**: biểu đồ nước/bước/ngủ trên trang Tiến trình.
  - **Ghi nhận thêm**: hai ADR cùng mang số 0005 (`0005-daily-log.md`, `0005-onboarding-and-profile-whitelist.md`); ở 390px nút "Nạp dữ liệu mẫu (Demo Seed)" trên header bị ngắt thành nhiều dòng (có từ trước, chưa sửa).

- **Cập nhật F3 (`feature/f3-exercise-log`, 1 migration `AddExerciseLogs`)**: Nhật ký bài tập Cardio và Strength, chỉ để ghi lại và hiển thị.
  - **Schema** (chỉ thêm 2 bảng; không đổi `users`, `activity_logs` hay bảng cũ nào):
    - `exercise_logs`: mỗi bài một dòng; `exercise_type` (`cardio`/`strength`), `compendium_code`, `exercise_name nvarchar(150)`, `duration_minutes`, cùng các snapshot `met`, `body_weight_kg` (cân nặng cơ thể) và `estimated_kcal`; FK `ON DELETE CASCADE` tới `users`; index `IX_exercise_logs_user_date`;
    - `exercise_sets`: các set của bài Strength (`reps`, `weight_kg` là mức tạ); FK `ON DELETE CASCADE` tới `exercise_logs`; unique `UQ_exercise_sets_log_number`.
    - Không dùng lại `activity_logs`, vì `activity_name` không Unicode, `kcal_burned` và `duration_minutes` NOT NULL.
  - **API** `/api/exercise-logs`:
    - `GET activities`, `GET estimate` (không ghi DB), `GET ?date=`, `POST cardio`, `POST strength`, `DELETE {id}`;
    - user lấy từ JWT, ngày theo `IAppClock` (ngày tương lai trả 400); của người khác trả 404.
    - Giới hạn (lựa chọn thiết kế): 1–600 phút, tên bài ≤ 150 ký tự, 1–20 set, 1–100 lần, tạ 0–500 kg.
  - **kcal** = (MET − 1) × kg × phút / 60 (ADR 0002):
    - cân nặng là bản ghi gần nhất ≤ ngày ghi; không có thì `null` kèm `kcalNote`;
    - Cardio chỉ nhận 11 hoạt động aerobic; Strength chỉ tính khi chọn `02054`/`02022` kèm số phút;
    - lưu snapshot, không tính lại;
    - **không** đưa vào `EnergyCalculator`, `WorkoutSuggestionEngine`, mục tiêu năng lượng hay Progress (không file nào trong số đó bị sửa).
  - **Frontend**: thẻ "Bài Tập Hôm Nay" (`components/exercise/`) dưới thẻ nhật ký hằng ngày.
    - Có tab Cardio/Strength và danh sách bài trong ngày có nút xóa.
    - kcal trước khi lưu lấy từ endpoint `estimate`, gọi sau 400 ms kể từ lần đổi cuối.
    - Placeholder chỉ thêm 1 import và 1 dòng JSX. Không thêm package.
  - **Tài liệu**: ADR `docs/decisions/0006-exercise-log.md`; script SQL idempotent (không có `GO`) và các bước deploy Azure ở `docs/walkthroughs/2026-12-08_F3.md`.
  - **Kiểm tra**:
    - build `0 Warning(s)`; `672/672` test pass (589 trên `develop` + 83); `has-pending-model-changes` sạch;
    - frontend `lint`/`tsc`/`build` exit 0, bundle chính 560,29 kB → 575,05 kB;
    - chạy tay trên LocalDB tạm (migrate từ đầu, và nâng cấp DB đang ở `AddDailyLogs` có dữ liệu bằng script không `GO` chạy nguyên batch): 49 PASS, 0 FAIL;
    - giao diện Edge headless (1400px và 390px): 29 PASS, 0 FAIL. DB tạm đã xóa.
  - **Azure**: chưa áp migration. Chủ dự án cần chạy script SQL **trước** khi deploy code.
  - **Backlog mới**:
    - Workout Routine (để PR sau);
    - biểu đồ bài tập trên trang Tiến trình;
    - bài ghi khi chưa có cân nặng giữ kcal `null` vĩnh viễn (snapshot, không có endpoint sửa);
    - muốn thêm hoạt động Compendium thì chủ dự án phải đối chiếu mã và MET trước.

- **Cập nhật F5 (`feature/f5-macro-recommendation`, 0 migration)**: Đề xuất mục tiêu macro (protein, chất béo, tinh bột) từ mục tiêu năng lượng E. Chỉ là gợi ý, không ghi gì vào DB.
  - **API**: `GET /api/nutrition-targets/recommendation` (user từ JWT, luôn 200, `status` = `ok` | `insufficient_data`).
    - E, cân nặng mới nhất, `activity_level`, `goal_type` lấy từ `IWorkoutSuggestionService.GetTodayAsync`, không tính lại. Hôm nay đã có DailyTarget thì E = `TargetKcal` của nó.
    - Protein 0,8 g/kg (sedentary, light) hoặc 1,6 g/kg (moderate, heavy, athlete; 2,0 g/kg khi cutting), hạ xuống đúng 35% E nếu vượt; chất béo 25% E / 9; tinh bột phần còn lại / 4; cảnh báo (không chặn) khi tinh bột ngoài 45–65% E. Gam làm tròn số nguyên.
    - Thiếu cân nặng hoặc E thì trả hướng dẫn, không trả con số.
  - **Code**: `MacroRecommendationEngine` (hàm thuần, hằng số và nguồn trong `MacroRecommendationConstants`), `NutritionTargetService`, `NutritionTargetsController`, `MacroRecommendationDTOs`; `Program.cs` thêm 2 dòng DI. Không sửa `EnergyCalculator`, `EnergyRuleConstants`, `WorkoutSuggestionEngine`, luồng đăng ký hay đăng nhập.
  - **Frontend**: thẻ `components/nutrition/MacroRecommendationCard.tsx` (dòng nguồn E, gam và %, ghi chú 0,8 g/kg, cảnh báo, miễn trừ).
    - Wizard đăng ký: màn hình tóm tắt hiện thẻ nếu gọi được, lỗi thì bỏ qua.
    - Dashboard: nút "Dùng đề xuất" (`components/targets/UseRecommendationButton.tsx`) điền sẵn form mục tiêu ngày; người dùng vẫn phải bấm lưu. `DashboardPlaceholderPage.tsx` chỉ thêm 1 import và 1 dòng JSX. Không thêm package.
  - **Tài liệu**: ADR `docs/decisions/0007-macro-recommendation.md`.
  - **Kiểm tra**: build `0 Warning(s)`; `720/720` test pass (692 trên `develop` + 28); `has-pending-model-changes` sạch; frontend `lint`/`tsc`/`build` exit 0, bundle chính 579,78 kB. Chạy tay trên DB tạm LocalDB `SmartMacroF5Check_20261208223502` (API) và Edge headless (wizard 1400px và 390px, nút "Dùng đề xuất", API lỗi thì bỏ qua thẻ): 28 PASS, 0 FAIL. DB tạm đã xóa.
  - **Azure**: không có migration; chỉ cần deploy code.
  - **Backlog mới**:
    - trích dẫn đầy đủ (tên văn bản, năm) cho khuyến nghị chất béo 25% của Bộ Y tế và năm in tài liệu DRI của IOM;
    - protein dưới 10% E (0,8 g/kg với E cao) chưa có cảnh báo;
    - tuổi ngoài 19–59 cho E = null nên không có đề xuất macro.
