# tools/vtn_fct: trích dữ liệu VTN-FCT 2007

Script `extract_vtn_fct.py` sinh lại file seed `SmartMacro.Api/Data/Seed/vtn_fct_2007_foods.json` từ PDF của sách:

> Viện Dinh dưỡng (2007). *Bảng thành phần thực phẩm Việt Nam*. Hà Nội: Nhà xuất bản Y học.

Quyết định thiết kế và cách kiểm chứng: `docs/decisions/0001-vtn-fct-2007-reference-foods.md`.

## Yêu cầu

- Python 3.10 trở lên. Chỉ dùng thư viện chuẩn, không cần `pip install`.
- **Poppler `pdftotext`** (đã thử với Poppler 26.09.0). Script kiểm tra dòng phiên bản của `pdftotext -v` và **từ chối** nếu không phải Poppler.
  - Trên Windows, Git for Windows có kèm một `pdftotext` của Xpdf (4.00), thường đứng trước Poppler trong `PATH` của Git Bash. Bản Xpdf dàn trang khác, làm hỏng việc đọc tiêu đề 3 trang (đã gặp khi phát triển). Khi đó hãy truyền đường dẫn Poppler bằng `--pdftotext`.
- File PDF của sách. **Không đặt PDF trong repo** và không commit văn bản trích từ PDF. Script ghi bản trích tạm vào thư mục tạm của hệ thống và tự xóa khi xong.

## Cách chạy

Chạy từ thư mục gốc repo:

```bash
python -I tools/vtn_fct/extract_vtn_fct.py --pdf <ĐƯỜNG_DẪN_PDF> --pdftotext <ĐƯỜNG_DẪN_POPPLER_PDFTOTEXT>
```

| Tham số | Bắt buộc | Ý nghĩa |
|---|---|---|
| `--pdf` | Có | Đường dẫn file PDF (ngoài repo) |
| `--pdftotext` | Không (mặc định `pdftotext` trong `PATH`) | Lệnh hoặc đường dẫn `pdftotext` của Poppler |
| `--out` | Không (mặc định `SmartMacro.Api/Data/Seed/vtn_fct_2007_foods.json`) | File JSON seed sẽ ghi |
| `--report` | Không | Ghi thêm báo cáo kiểm tra ra file (ví dụ để đính kèm walkthrough) |

Mã thoát `0` nghĩa là mọi kiểm tra đều qua và file seed đã được ghi. Mã khác `0` nghĩa là có lỗi, và **file seed không bị ghi đè**.

## Script làm gì

1. Trích PDF hai lần độc lập: `pdftotext -layout` và `pdftotext -raw`.
2. Đọc một bản ghi cho mỗi trang thực phẩm từ bản `-layout`, gồm mã số, STT, tên, trang in, nước, năng lượng (kcal, kJ), protein, lipid, glucid, celluloza, tro và thải bỏ. Tên món in bằng font TCVN3 (ABC) được đổi sang Unicode theo bảng trong script.
3. Kiểm tra:
   - đủ 526 thực phẩm, STT và mã số không trùng, mọi tên đã chuyển hết ký tự;
   - so chéo 9 trường × 526 trang giữa `-layout` và `-raw` (phải 0 sai khác);
   - năng lượng so với 4P + 4G + 9L, kJ so với kcal × 4,184, tổng nước + P + L + G + xơ + tro so với 100 (chỉ báo cáo; trong sách có 2 món lệch năng lượng là Riềng và Rượu trắng, đều không được chọn).
4. Chọn món theo mã số trong sách (`SELECTION` trong script: 114 món, 4 danh mục) rồi ghi JSON. Mỗi món gồm mã, tên (viết hoa chữ cái đầu), danh mục, trang in, trang PDF, kcal/protein/lipid/glucid trên 100 g phần ăn được, tỷ lệ thải bỏ, `sourceRef` và cờ `energyCheckExempt` (true khi lệch quá 5% so với 4P+4G+9L). Món được chọn mà có ô "-" ở kcal/P/L/G thì script dừng với lỗi.

Celluloza **không** được đưa vào file seed: đó là xơ thô, không phải xơ tiêu hóa (xem ADR).

## Sau khi chạy

- Chạy hai lần phải ra file giống hệt nhau (so bằng `sha256sum`/`Get-FileHash`).
- `git diff SmartMacro.Api/Data/Seed/vtn_fct_2007_foods.json` cho biết món nào thay đổi. Khi seeder chạy lại, nó cập nhật các món VTN đã có theo file mới và không xóa món nào.
- Chạy `dotnet test SmartMacro.Tests --filter "FullyQualifiedName~ReferenceFoodDataTests"` để kiểm tra lại file dữ liệu.
