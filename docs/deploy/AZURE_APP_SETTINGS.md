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
| `Database__SeedReferenceData` | **Không đặt** (chỉ đặt tạm `true` khi nạp dữ liệu, mục 4) | `false` | Không đặt = `false` ở Production. Bật thì mỗi lần khởi động sẽ mở kết nối DB để seed thực phẩm tham chiếu (VTN-FCT 2007 rồi USDA) |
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

## 4. Nạp dữ liệu thực phẩm tham chiếu lên Azure (VTN-FCT 2007 và USDA, làm một lần)

Seeder `ReferenceDataSeeder` chạy lúc khởi động khi cờ `Database:SeedReferenceData` bật. Ở Production cờ mặc định tắt, nên chỉ bật tạm trong một lần khởi động. Mỗi lần khởi động có cờ, seeder chạy lần lượt hai bộ dữ liệu nhúng trong assembly, **mỗi bộ một transaction**:

1. **VTN-FCT 2007** (`vtn_fct_2007`, 114 món): thêm món còn thiếu, cập nhật món VTN đã có theo file. Chi tiết ở `docs/decisions/0001-vtn-fct-2007-reference-foods.md`.
2. **USDA** (`usda`, 328 món chuẩn; nguồn chưa xác định, mã nội bộ SmartMacro): thêm món còn thiếu và tạo 19 danh mục USDA theo tên nếu chưa có. Seeder **không ghi đè** dinh dưỡng của món USDA đã có, không chèn 49 mục trùng tên, và nhận lại dòng USDA cũ chưa có mã nếu DB có sẵn. Chi tiết ở `docs/decisions/0003-usda-reference-foods.md`.

Seeder idempotent theo `(source, source_food_code)`, nên chạy lại không tạo dòng trùng. Seeder **không bao giờ xóa** và không chạm món của nguồn khác (ví dụ `system_verified`) hay món người dùng tạo.

**Lưu ý chi phí:** lần khởi động có seed sẽ mở kết nối SQL và **đánh thức Azure SQL serverless** nếu DB đang auto-pause. Theo ước tính của chủ dự án, việc này tốn khoảng **900 vCore-giây** (DB chạy đến khi auto-pause trở lại). Nên gộp vào một lần đã cần đánh thức DB, ví dụ ngay sau khi chạy migration ở mục 3.

Các bước:

1. **Áp dụng migration trước** (mục 3), gồm `AddFoodSourceReference` (thêm cột `source_food_code`, `source_ref`). Nếu chưa có migration này, seeder lỗi; ở Production lỗi seeder được ghi log rồi ném lại, app thoát với mã `1`.
2. Deploy bản code có seeder (workflow `deploy-azure.yml`).
3. Azure Portal → Web App → *Environment variables* → thêm `Database__SeedReferenceData` = `true` → *Apply*. Lưu biến môi trường sẽ làm App Service khởi động lại app; nếu không, bấm *Restart* ở trang *Overview*.
4. Kiểm tra *Log stream*. Phải có **hai** dòng, mỗi bộ dữ liệu một dòng. Với Azure tại thời điểm S2-02 (đã có 114 món VTN từ S2-01, chưa có USDA), kỳ vọng:
   `Seed dữ liệu tham chiếu vtn_fct_2007: danh mục thêm 0; món thêm 0, nhận lại 0, cập nhật 0, không đổi 114, bỏ qua 0, trùng không chèn 0, mơ hồ 0; lệch giá trị 0.`
   `Seed dữ liệu tham chiếu usda: danh mục thêm 19; món thêm 328, nhận lại 0, cập nhật 0, không đổi 0, bỏ qua 0, trùng không chèn 49, mơ hồ 0; lệch giá trị 0.`
   - DB trống hoàn toàn thì dòng VTN là `danh mục thêm 4; món thêm 114`.
   - Nếu DB đã có sẵn danh mục cùng tên thì số "danh mục thêm" nhỏ hơn (so tên không phân biệt hoa thường).
   - "mơ hồ" hoặc "lệch giá trị" khác 0 thì đọc các dòng `Warning` ngay trên. Chúng chỉ nêu mã và FoodId, không nêu giá trị.
   - Nếu có dòng `Seed dữ liệu tham chiếu <nguồn> thất bại` thì đọc exception ngay dưới dòng đó. Ở Production, app thoát với mã `1`.
5. **Xóa** biến `Database__SeedReferenceData` → *Apply* (app khởi động lại một lần nữa, lần này không seed và không mở kết nối DB vì cờ tắt).
6. (Tùy chọn) Kiểm tra bằng truy vấn chỉ đọc khi DB còn đang chạy:

   ```sql
   SELECT source, COUNT(*) FROM foods GROUP BY source;
   -- vtn_fct_2007 = 114, usda = 328; các nguồn khác giữ nguyên số trước khi seed
   ```

**Trạng thái Azure**: theo xác nhận của chủ dự án, ngày 2026-12-08 đã nạp VTN-FCT 2007 và USDA và đã tắt `Database__SeedReferenceData`. Số dòng log seed thực tế và SHA đã deploy chưa được ghi lại. 34 món `system_verified` của DB local không có trên Azure. Chạy lại thủ tục này chỉ cần khi có bản dữ liệu mới.

**Chạy local (Development)**: cờ mặc định bật, nên lần chạy đầu tiên sau khi kéo code mới sẽ áp migration còn thiếu rồi seed cả hai bộ dữ liệu. **Sao lưu DB trước** lần chạy đó. `docker-compose.yml` cũng đặt `Database__SeedReferenceData=true`.

Không để `Database__SeedReferenceData=true` lâu dài: mỗi lần restart hay scale-out sẽ đánh thức DB.
