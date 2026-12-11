---
name: ef-migration
description: Quy trình thay đổi schema của SmartMacro Engine bằng EF Core migration, từ sửa Models đến script SQL cho Azure. Dùng khi task chạm vào SmartMacro.Api/Models/, SmartMacroDbContext.cs hoặc cần thêm/sửa bảng, cột, index.
---

# EF Core migration (SmartMacro Engine)

Quy tắc gốc: `AGENTS.md` §7 và §12.5. Skill này là các bước cụ thể để làm đúng các quy tắc đó.

## Không bao giờ làm

- Chạy `dotnet ef database update` vào DB của chủ dự án hoặc Azure khi chưa được xác nhận.
- Chạy `dotnet run --project SmartMacro.Api` trỏ vào DB của chủ dự án khi có migration chưa áp mà chưa được xác nhận: ở Development, `Program.cs` gọi `Migrate()` lúc khởi động.
- Đọc `appsettings.Development.json` hay user-secrets để lấy connection string.
- Commit migration ở nhánh khác hoặc task khác với thay đổi Models.

## Các bước

1. **Lên kế hoạch trước** (AGENTS.md §5.2): bảng/cột nào thêm, sửa; có xóa hay đổi kiểu gì không; dữ liệu cũ bị ảnh hưởng ra sao. Ưu tiên thay đổi chỉ thêm (additive). Chờ chủ dự án xác nhận.
2. **Sửa Models / `SmartMacroDbContext.cs`.**
   - Tên bảng/cột theo snake_case như các bảng hiện có.
   - Cột chứa tiếng Việt dùng `nvarchar` (xem migration `SupportUnicodeVietnameseColumns`).
   - Bảng thuộc user: FK tới `users` với `ON DELETE CASCADE`, giống `water_logs`, `exercise_logs`.
   - `HasTrigger` chỉ khai báo cho EF biết; migration **không** tạo trigger.
3. **Tạo migration:**
   ```bash
   dotnet tool restore
   dotnet tool run dotnet-ef migrations add <TenMigration> --project SmartMacro.Api --startup-project SmartMacro.Api
   ```
4. **Đọc file migration vừa sinh** (`SmartMacro.Api/Migrations/<timestamp>_<Ten>.cs`):
   - Tìm mọi `Drop*`, `AlterColumn`, `RenameColumn` trong `Up()`. Có cái nào ngoài ý muốn thì dừng lại và báo.
   - Kiểm tra `Down()` đảo ngược đúng `Up()`.
5. **Kiểm tra model sạch:**
   ```bash
   dotnet tool run dotnet-ef migrations has-pending-model-changes --project SmartMacro.Api --startup-project SmartMacro.Api
   ```
   Phải exit 0.
6. **Test.** `CustomWebApplicationFactory` dùng SQLite in-memory với `EnsureCreated`, nên **test không chạy migration**. Muốn kiểm chứng chính migration thì chạy trên **LocalDB tạm** với tên riêng, ví dụ `SmartMacro<Task>Check_<yyyyMMddHHmmss>`:
   - truyền connection bằng `--connection`, không sửa file cấu hình;
   - kịch bản 1: DB mới, migrate từ đầu;
   - kịch bản 2: DB đang ở migration trước, có dữ liệu giả lập, rồi nâng cấp;
   - xóa DB tạm và dừng mọi tiến trình API khi xong, ghi lại việc đã xóa.
7. **Script SQL cho Azure** (Azure tắt auto-migrate ngoài Development, nên chủ dự án áp tay):
   ```bash
   dotnet tool run dotnet-ef migrations script <MigrationTruoc> <TenMigration> --idempotent --project SmartMacro.Api --startup-project SmartMacro.Api --output <thư mục tạm ngoài repo>/<TenMigration>.sql
   ```
   - Xóa các dòng `GO` (Query editor của Azure Portal không hiểu `GO`). Không sửa gì khác.
   - Nếu script có `ALTER TABLE ... ADD` cột rồi `CREATE INDEX` trên chính cột đó trong cùng batch, nó sẽ lỗi khi chạy nguyên batch (đã gặp với `AddFoodSourceReference`). Báo lại, không tự viết lại script.
   - Không commit file `.sql`. Dán nguyên văn vào walkthrough.
8. **Ghi vào walkthrough** (skill `session-walkthrough`):
   - nội dung `Up()` và `Down()`;
   - script SQL không `GO`;
   - các bước cho chủ dự án: kiểm tra `__EFMigrationsHistory`, sao lưu, chạy script **trước** khi deploy code, câu truy vấn kiểm tra sau khi chạy, đoạn hoàn tác tương đương `Down()` (ghi rõ đã chạy thử hay chưa).
9. **Cập nhật `docs/status/PROJECT_STATUS.md`**, mục "Môi trường triển khai": Azure chưa có migration mới.

## Trước khi commit

- `has-pending-model-changes` sạch.
- `dotnet build` 0 warning, `dotnet test` tất cả pass.
- Migration, Designer và `SmartMacroDbContextModelSnapshot.cs` nằm cùng commit với thay đổi Models.
