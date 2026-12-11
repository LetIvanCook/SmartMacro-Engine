---
name: session-walkthrough
description: Viết báo cáo kết thúc phiên (walkthrough) của SmartMacro Engine theo AGENTS.md §12 và docs/walkthroughs/_TEMPLATE.md. Dùng ở cuối MỌI phiên làm việc trong repo, kể cả khi task chưa xong, bị chặn hoặc CI đỏ.
---

# Walkthrough cuối phiên (SmartMacro Engine)

Quy tắc gốc: `AGENTS.md` §12. Mẫu: `docs/walkthroughs/_TEMPLATE.md`. Ví dụ tốt gần nhất: `docs/walkthroughs/2026-12-08_F5.md`.

## Tên file

`docs/walkthroughs/<YYYY-MM-DD>_<mã-task>.md`, ngày theo giờ Việt Nam. Nếu cùng task có nhiều phiên, thêm hậu tố như các file cũ: `-step0`, `-PR2`.

## Nguyên tắc nội dung

1. **Chỉ ghi điều đã xảy ra trong phiên này.** Kết quả lệnh là trích nguyên văn, tối đa 30 dòng mỗi lệnh. Lệnh chưa chạy ghi `CHƯA CHẠY` kèm lý do, không bao giờ ghi "pass".
2. **Không có secret:** không nội dung `.env`, token, mật khẩu, connection string, API key.
3. **Ngắn hơn là tốt hơn.** Không chép lại nội dung đã có ở ADR, PR hay diff; trỏ tới đường dẫn. Mục 2 liệt kê việc và file, không giải thích lại code.
4. **Đủ 9 mục của mẫu, đúng thứ tự.** Mục trống ghi `Không có`, không bỏ mục. Mục 6 ("Điều chưa chắc chắn") và mục 8 ("Cần chủ dự án quyết định/kiểm tra") bắt buộc phải có.
5. **CI đỏ:** đính kèm dòng lỗi đầu tiên của log.
6. **Có migration:** đính kèm `Up()`, `Down()` và các bước Azure (xem skill `ef-migration`).
7. **Mục 7:** ghi những việc agent không làm vì quy tắc cấm hoặc thiếu quyền (ví dụ hook chặn lệnh git, không chạy `database update`, không deploy).
8. **Chạy tay / kiểm thử thủ công:** ghi tên DB tạm, kết quả PASS/FAIL, và xác nhận đã dọn dẹp (DB tạm đã xóa, tiến trình đã dừng, cổng đã đóng).

## Mục 4 "Kiểm tra thực tế": tối thiểu phải có

| Lệnh | Ghi gì |
|---|---|
| `dotnet build SmartMacroEngine.slnx --configuration Release` | số Warning, Error |
| `dotnet test SmartMacroEngine.slnx --configuration Release` | `x/y` pass, số test thêm mới |
| `dotnet tool run dotnet-ef migrations has-pending-model-changes ...` | exit code (khi task chạm Models) |
| `npm run lint`, `npx tsc -b --noEmit`, `npm run build` trong `SmartMacro.Web` | exit code, kích thước bundle chính nếu đổi |

## Sau khi viết

1. Cập nhật `docs/status/PROJECT_STATUS.md` bằng cách **sửa** các mục cho đúng hiện trạng (AGENTS.md §5.5); thêm một dòng ngắn vào `docs/status/HISTORY.md`.
2. Add file walkthrough theo tên (không `git add .`), commit `docs(walkthrough): ...` trên cùng nhánh, push.
3. In toàn bộ nội dung file ra màn hình để chủ dự án sao chép (§12.7).
