# Workflow deploy API lên Azure App Service (OIDC)

Workflow: `.github/workflows/deploy-azure.yml` ("Deploy API to Azure App Service").
Đích: Web App `smartmacro-api-ivan` (App Service Linux, kiểu Code, .NET 10).
Căn cứ: `docs/walkthroughs/2026-12-05_D0-01-step0.md` (mục 5), `docs/walkthroughs/2026-12-05_D0-01-PR1.md`, `docs/deploy/AZURE_APP_SETTINGS.md`.

> Mọi giá trị dạng `<PLACEHOLDER>` là chỗ cần thay. **Không** ghi giá trị thật (ID, mật khẩu, connection string) vào file nào trong repo.

## 0. Workflow làm gì

| Job | Việc |
|---|---|
| `build` | Checkout → .NET 10 → `dotnet restore` → `dotnet publish SmartMacro.Api` (Release, framework-dependent, không chỉ định RID, `UseAppHost=false`, giống `Dockerfile`) → kiểm tra có `SmartMacro.Api.dll` và native OR-Tools `runtimes/linux-x64/native/google-ortools-native.so`, không có `appsettings.Development.json` → upload artifact |
| `deploy` | Tải artifact → dừng nếu thư mục rỗng hoặc thiếu `SmartMacro.Api.dll` → `azure/login` (OIDC) → `azure/webapps-deploy` → smoke check `GET <url>/health` (12 lần, cách 15 giây) |

- Chỉ chạy tay (`workflow_dispatch`). Không tự deploy khi push.
- Hai lần chạy không chồng nhau: lần sau xếp hàng, lần đang chạy không bị hủy.
- Mỗi job tối đa 15 phút.
- Workflow **không chạy test**. Chỉ deploy commit đã có CI (`SmartMacro CI/CD Pipeline`) xanh.
- Smoke check chỉ gọi `/health` (không chạm DB). Workflow **không** gọi `/health/ready` vì nó đánh thức Azure SQL serverless.
- URL dùng cho smoke check: ưu tiên biến Environment `AZURE_WEBAPP_URL` (mục 1c) nếu có đặt, vì cấu hình tường minh của chủ dự án thắng giá trị suy ra; nếu biến rỗng mới dùng output `webapp-url` của `azure/webapps-deploy`; cả hai rỗng thì job đỏ. Không hardcode domain vì Azure có thể cấp default domain dạng có hậu tố ngẫu nhiên và hậu tố vùng.

## 1. Việc làm tay trước lần chạy đầu

Cần quyền tạo App registration trên Microsoft Entra ID và quyền gán role trên Web App (Owner hoặc User Access Administrator).

### a. App registration và federated credential

1. Azure Portal → **Microsoft Entra ID** → **App registrations** → **New registration**. Đặt tên, ví dụ `github-smartmacro-deploy`, giữ mặc định, **Register**.
2. Ghi lại **Application (client) ID** và **Directory (tenant) ID** ở trang Overview (dùng ở mục c).
3. **Certificates & secrets** → tab **Federated credentials** → **Add credential**:
   - Federated credential scenario: **GitHub Actions deploying Azure resources**
   - Organization: `LetIvanCook`
   - Repository: `SmartMacro-Engine`
   - Entity type: **Environment**
   - GitHub environment name: `production`
   - Name: ví dụ `github-production`
4. Kiểm tra trường **Subject identifier** phải đúng **từng ký tự, kể cả chữ hoa/thường**:

   ```text
   repo:LetIvanCook/SmartMacro-Engine:environment:production
   ```

5. **Không** tạo client secret. OIDC không cần mật khẩu.

### b. Gán role Website Contributor trên Web App

1. Azure Portal → Web App `smartmacro-api-ivan` → **Access control (IAM)** → **Add** → **Add role assignment**.
2. Role: **Website Contributor** → Next.
3. Assign access to: **User, group, or service principal** → **Select members** → tìm tên App registration ở mục a → Select → **Review + assign**.

Gán ở phạm vi Web App (không phải cả subscription hay resource group) để quyền là tối thiểu.

### c. GitHub Environment `production`

1. GitHub repo → **Settings** → **Environments** → **New environment** → tên `production` (chữ thường, khớp subject ở mục a).
2. (Khuyến nghị) **Deployment branches and tags**: giới hạn `develop` và `main`.
3. **Environment secrets** → thêm 3 secret:

   | Secret | Lấy ở đâu |
   |---|---|
   | `AZURE_CLIENT_ID` | App registration → Overview → Application (client) ID |
   | `AZURE_TENANT_ID` | App registration → Overview → Directory (tenant) ID |
   | `AZURE_SUBSCRIPTION_ID` | Subscriptions → subscription chứa Web App → Subscription ID |

4. **Environment variables** (khuyến nghị đặt) → thêm `AZURE_WEBAPP_URL` = `https://<DEFAULT_DOMAIN>`, trong đó `<DEFAULT_DOMAIN>` lấy ở Web App → **Overview** → **Default domain** (chép nguyên giá trị đầy đủ). Khi đặt, smoke check luôn dùng biến này; chỉ khi để trống workflow mới dùng output `webapp-url` của action (chưa kiểm chứng output này trả đúng default domain). Cùng giá trị này về sau dùng cho `VITE_API_BASE_URL` của Frontend.

### d. App Settings và migration TRƯỚC lần deploy đầu

1. Đặt App Settings theo `docs/deploy/AZURE_APP_SETTINGS.md` mục 1 (tối thiểu `ASPNETCORE_ENVIRONMENT`, `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Cors__AllowedOrigins__0`).
2. Chạy migration thủ công từ máy cá nhân theo `AZURE_APP_SETTINGS.md` mục 2 và 3. App Service **không** tự migrate ở Production.
3. Nếu thiếu App Settings bắt buộc, API dừng ngay khi khởi động nhờ fail-fast (D0-01 PR 1) và smoke check sẽ đỏ. **Đó là hành vi đúng**, không phải lỗi của workflow.

## 2. Cách chạy workflow

1. Xác nhận commit muốn deploy đã có CI xanh (tab **Actions** → `SmartMacro CI/CD Pipeline`).
2. GitHub → **Actions** → **Deploy API to Azure App Service** → **Run workflow**.
3. Chọn nhánh (thường là `develop` hoặc `main`) → **Run workflow**.
4. Theo dõi job `build` rồi `deploy`. Job `deploy` xanh nghĩa là `/health` đã trả `200`.
5. Sau lần đầu: làm danh sách kiểm tra tay ở mục 5.

## 3. Lỗi thường gặp

| Triệu chứng | Nguyên nhân thường gặp | Cách xử lý |
|---|---|---|
| Bước `Azure login (OIDC)` lỗi `AADSTS70021: No matching federated identity record found` | Subject của federated credential lệch với token GitHub gửi lên, thường do **chữ hoa/thường** (`letivancook` thay vì `LetIvanCook`, `Production` thay vì `production`) hoặc chọn Entity type khác `Environment` | Sửa federated credential cho đúng `repo:LetIvanCook/SmartMacro-Engine:environment:production`; kiểm tra tên GitHub Environment là `production` |
| `azure/login` báo thiếu `client-id`/`tenant-id` | Secret đặt ở Repository secrets thay vì Environment `production`, hoặc sai tên | Đặt đúng 3 secret trong Environment `production` |
| Bước deploy lỗi `AuthorizationFailed` / `403` | Chưa gán role hoặc gán sai phạm vi | Làm lại mục 1b; role có thể mất vài phút mới có hiệu lực |
| Bước `Verify downloaded package` đỏ | Artifact rỗng hoặc thiếu `SmartMacro.Api.dll` | Xem log job `build`; chạy lại workflow |
| Smoke check đỏ (`HTTP 000`, `503`, `500`) | Thiếu hoặc sai App Settings (fail-fast dừng app), app khởi động nguội quá 3 phút, hoặc app không khởi động được trên App Service | Mở **Log stream** (dưới đây); tìm dòng `Cấu hình bắt buộc bị thiếu hoặc không hợp lệ` (chỉ nêu tên khóa); bổ sung App Settings rồi **Restart** Web App, sau đó chạy lại workflow |
| Smoke check báo `Không xác định được URL Web App` | Chưa đặt `AZURE_WEBAPP_URL` và output `webapp-url` rỗng | Đặt biến ở mục 1c |
| Smoke check gọi sai domain (dòng `Smoke check: <url>` trong log) | `AZURE_WEBAPP_URL` đặt sai/cũ (biến này thắng output của action) | Sửa biến theo Overview → Default domain, hoặc xóa biến để dùng output `webapp-url` |

**Đọc log bằng Log stream:**

1. Web App → **Monitoring** → **App Service logs** → **Application logging (Filesystem)** = **On** → Save (bật một lần).
2. Web App → **Monitoring** → **Log stream**. Log Serilog dạng JSON ra Console hiện ở đây.

## 4. Quay lại bản trước

Không có slot staging (gói Basic B1 dùng một slot). Cách quay lại:

1. Tìm commit cũ đã chạy ổn (tab **Actions** → lần chạy deploy xanh trước đó, hoặc lịch sử `develop`).
2. Tạo nhánh tạm từ commit đó ở máy cá nhân và push: `git switch -c hotfix/rollback-<mô-tả> <SHA>` rồi `git push -u origin hotfix/rollback-<mô-tả>`.
3. **Run workflow** và chọn nhánh vừa push.
4. Nếu bản cũ cần schema DB cũ hơn: workflow không đổi DB; quay lại schema là thao tác thủ công, cần cân nhắc riêng (không làm tự động).

## 5. Kiểm tra tay sau lần deploy đầu

1. `GET https://<DEFAULT_DOMAIN>/health` → `200 Healthy`.
2. Đăng nhập: `POST /api/auth/login` (hoặc `POST /api/auth/register` nếu chưa có tài khoản) bằng curl/Postman hoặc Frontend → nhận access token. Swagger chỉ bật ở Development nên không có trên Azure.
3. Gọi `POST /api/optimizations/generate-plan` (kèm `Authorization: Bearer <token>`) với tài khoản đã có mục tiêu ngày và tồn kho → kết quả không phải `503 Service Unavailable` (lỗi `SolverUnavailableException` khi native OR-Tools không nạp được).
4. Sau khi thử xong, đóng mọi kết nối DB; khoảng 15 phút sau kiểm tra Azure SQL chuyển trạng thái **Paused** (Azure Portal → SQL database → Overview).
