# Cấu hình Azure App Service cho SmartMacro.Api

Áp dụng cho Web App `smartmacro-api-ivan` (Linux, kiểu Code, .NET 10) kết nối Azure SQL `ilvan/smartmacro` (serverless, auto-pause).
Căn cứ: `docs/walkthroughs/2026-12-05_D0-01-step0.md` (mục 3, 4) và thay đổi của D0-01 PR 1.

> Mọi giá trị dạng `<PLACEHOLDER>` dưới đây là chỗ cần thay. **Không** ghi giá trị thật vào file nào trong repo.

## 1. Biến môi trường (Azure Portal → Web App → Settings → Environment variables)

App Service Linux dùng `__` (hai dấu gạch dưới) thay cho `:` trong tên khóa.

| Khóa | Bắt buộc? | Giá trị mẫu | Ghi chú |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | **Bắt buộc** | `Production` | Bật fail-fast và tắt auto-migrate mặc định |
| `ConnectionStrings__DefaultConnection` | **Bắt buộc** | `Server=tcp:<SQL_SERVER>.database.windows.net,1433;Initial Catalog=<DB_NAME>;User ID=<SQL_USER>;Password=<SQL_PASSWORD>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;` | Có thể đặt ở tab *Connection strings* với tên `DefaultConnection`, loại `SQLAzure` |
| `Jwt__Key` | **Bắt buộc** | `<RANDOM_SECRET_AT_LEAST_32_BYTES>` | Tối thiểu 32 byte UTF-8, không chứa `YOUR_JWT_SECRET` hay `CHANGE_ME` |
| `Cors__AllowedOrigins__0` | **Bắt buộc** (để Frontend gọi được) | `https://<FRONTEND_DOMAIN>` | Không có `/` ở cuối. Origin thứ hai dùng `__1` |
| `Jwt__Issuer` | Nên đặt rõ | `SmartMacroApi` | Mặc định trong `appsettings.Production.json` |
| `Jwt__Audience` | Nên đặt rõ | `SmartMacroClient` | Mặc định trong `appsettings.Production.json` |
| `Jwt__ExpireMinutes` | Tùy chọn | `15` | |
| `Jwt__RefreshTokenExpireDays` | Tùy chọn | `7` | |
| `DataProtection__KeysFolder` | Khuyến nghị | `/home/dp-keys` | `/home` là phân vùng bền vững, không mất khi redeploy |
| `Database__AutoMigrateOnStartup` | **Không đặt** (hoặc `false`) | `false` | Không đặt = `false` ở Production. Migration chạy thủ công (mục 3) để không đánh thức DB mỗi lần restart |
| `FileLogging__Enabled` | Không cần | `false` | `appsettings.Production.json` đã đặt `false`; log ra Console và được Log Stream thu |
| `Research__Enabled` | Không cần | `false` | Module AI phụ, mặc định tắt |
| `Anthropic__ApiKey` / `Anthropic__Model` | Không cần khi Research tắt | (để trống) | |

### Fail-fast khi khởi động

Ở mọi môi trường khác `Development`, API dừng ngay sau khi dựng host (trước khi chạm DB) nếu:

- `Jwt:Key` rỗng, ngắn hơn 32 byte, hoặc chứa `YOUR_JWT_SECRET` / `CHANGE_ME` (không phân biệt hoa thường);
- `ConnectionStrings:DefaultConnection` rỗng hoặc chứa `YOUR_SERVER` / `CHANGE_ME`.

Thông báo lỗi chỉ nêu tên khóa, ví dụ (nguyên văn khi chạy thử không đặt secret):

```text
System.InvalidOperationException: Cấu hình bắt buộc bị thiếu hoặc không hợp lệ (rỗng, quá ngắn hoặc còn placeholder): Jwt:Key, ConnectionStrings:DefaultConnection. Đặt các khóa này qua biến môi trường (dùng '__' thay cho ':') hoặc App Settings trước khi khởi động.
```

Tiến trình thoát với mã `1`. Xem lỗi trong *Log stream* của Web App.

### Health check

- Azure Health Check, warm-up và mọi uptime monitor: **chỉ** trỏ tới `/health` (không chạm DB).
- `/health/ready` mở kết nối SQL, sẽ đánh thức DB: chỉ gọi tay khi cần kiểm tra sau deploy/migration.

## 2. Chuẩn bị trước khi chạy migration

1. Azure Portal → SQL Server `<SQL_SERVER>` → *Networking* → *Firewall rules* → **Add your client IPv4 address**. Có thể xóa rule này sau khi chạy xong.
2. Repo có tool manifest `dotnet-tools.json` ở **thư mục gốc** (không nằm trong `.config/`), khai báo `dotnet-ef` 10.0.15. Không cần cài global; chạy `dotnet tool restore` một lần.

## 3. Chạy migration thủ công từ máy cá nhân (PowerShell)

Chạy từ thư mục gốc repo. Mật khẩu được nhập ẩn bằng `Read-Host -AsSecureString`, không xuất hiện trong lệnh hay lịch sử PowerShell.

```powershell
dotnet tool restore

# 1. Nhập mật khẩu ẩn, chuyển sang chuỗi chỉ trong phiên hiện tại
$sqlUser = "<SQL_USER>"
$securePassword = Read-Host "Mật khẩu SQL cho $sqlUser" -AsSecureString
$plainPassword = [System.Net.NetworkCredential]::new("", $securePassword).Password

$env:ConnectionStrings__DefaultConnection = "Server=tcp:<SQL_SERVER>.database.windows.net,1433;Initial Catalog=<DB_NAME>;User ID=$sqlUser;Password=$plainPassword;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
Remove-Variable plainPassword

# 2. (Khuyến nghị) Xuất script để đọc trước. Không cần kết nối DB.
dotnet tool run dotnet-ef migrations script --idempotent --project SmartMacro.Api --startup-project SmartMacro.Api --output migration_preview.sql

# 3. Áp dụng migration. Nếu DB đang auto-pause, lần đầu có thể chậm (retry tối đa 5 lần).
dotnet tool run dotnet-ef database update --project SmartMacro.Api --startup-project SmartMacro.Api

# 4. Dọn dẹp ngay sau khi xong
Remove-Item Env:ConnectionStrings__DefaultConnection
Remove-Variable securePassword, sqlUser
Remove-Item migration_preview.sql -ErrorAction SilentlyContinue
```

Lưu ý:

- **Không cần** đặt `ASPNETCORE_ENVIRONMENT`, `Jwt__Key` hay `Database__AutoMigrateOnStartup` để chạy migration. Công cụ EF dựng host của API nhưng dừng ngay tại `builder.Build()`, nên không chạy tới fail-fast hay auto-migrate. Đã kiểm chứng ngày 2026-12-05 bằng `migrations script --idempotent`: thành công cả khi để môi trường mặc định (EF in `Using environment 'Development'.`) lẫn khi đặt `ASPNETCORE_ENVIRONMENT=Production` mà không có secret nào; hai script sinh ra giống hệt nhau.
- Khi không đặt môi trường, EF dùng `Development` và có thể đọc `appsettings.Development.json`/user-secrets trên máy, nhưng biến môi trường `ConnectionStrings__DefaultConnection` ở trên có độ ưu tiên cao hơn nên lệnh vẫn trỏ đúng Azure SQL.
- Nếu mật khẩu chứa `;`, bọc giá trị trong dấu nháy kép trong connection string. Trong chuỗi PowerShell nháy kép, `""` sinh ra một ký tự `"`, nên viết `Password=""$plainPassword"";`.
- Không đóng tab PowerShell giữa chừng mà chưa chạy bước 4; nếu lỡ đóng, biến môi trường của phiên đó cũng mất theo.
- Sau khi xong, không để SSMS/Azure Data Studio mở kết nối lâu: DB sẽ không auto-pause.
