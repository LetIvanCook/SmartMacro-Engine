# tools/usda_foods: sinh file seed USDA

Script `build_usda_seed.py` sinh lại file seed `SmartMacro.Api/Data/Seed/usda_foods.json` từ bản xuất bảng `foods` (các dòng `source='usda'`) của **DB cũ SmartMacroEngine**.

- **Nguồn gốc bộ USDA (bộ dữ liệu, phiên bản) chưa xác định.** File seed không khẳng định bộ dữ liệu hay phiên bản USDA nào.
- `code` trong file seed là **mã nội bộ SmartMacro**, bằng `food_id` của dòng đó trong DB cũ. Đây **không phải** mã USDA (FDC ID hay NDB number).

Quyết định thiết kế: `docs/decisions/0003-usda-reference-foods.md`.

## Yêu cầu

- Python 3.10 trở lên. Chỉ dùng thư viện chuẩn, không cần `pip install`.
- Hai file đầu vào, đặt **ngoài repo** và **không commit**:
  1. **Bản xuất `foods`**: CSV có dòng tiêu đề, gồm ít nhất các cột `food_id, food_name, kcal_per_100g, protein_g_per_100g, carbs_g_per_100g, fat_g_per_100g, fiber_g_per_100g, source, created_by` và một trong hai cột `category_name` hoặc `category_id`. Ví dụ câu truy vấn:
     ```sql
     SELECT * FROM foods WHERE source = 'usda' ORDER BY food_id;
     ```
  2. **Bảng danh mục**: chỉ cần khi bản xuất có `category_id` mà không có `category_name`. CSV hoặc TSV có tiêu đề `category_id, category_name`:
     ```sql
     SELECT category_id, category_name FROM food_categories ORDER BY category_id;
     ```
  Trong SSMS, muốn lưu kết quả kèm tiêu đề thì bật *Tools → Options → Query Results → SQL Server → Results to Grid → Include column headers when copying or saving the results*. Tùy chọn chỉ áp dụng cho cửa sổ truy vấn mở mới.

## Cách chạy

Chạy từ thư mục gốc repo:

```bash
python -I tools/usda_foods/build_usda_seed.py --foods <CSV_FOODS> --categories <CSV_HOẶC_TSV_DANH_MỤC>
```

| Tham số | Bắt buộc | Ý nghĩa |
|---|---|---|
| `--foods` | Có | Bản xuất bảng `foods` (ngoài repo) |
| `--categories` | Khi bản xuất chỉ có `category_id` | Bảng `food_categories` (ngoài repo) |
| `--out` | Không (mặc định `SmartMacro.Api/Data/Seed/usda_foods.json`) | File JSON seed sẽ ghi |
| `--expected-rows` | Không (mặc định `377`) | Số dòng hợp lệ kỳ vọng |
| `--report` | Không | Ghi thêm báo cáo kiểm tra ra file |

Mã thoát `0` nghĩa là mọi kiểm tra đều qua và file seed đã được ghi. Mã khác `0` nghĩa là có lỗi, và **file seed không bị ghi đè**.

Trên Windows, nếu console không hiển thị được tiếng Việt, thêm `-X utf8`: `python -I -X utf8 tools/usda_foods/...`.

## Script làm gì

1. Kiểm tra đủ cột, mọi dòng có `source='usda'`, `food_id` không trùng, và số dòng đúng kỳ vọng. Dòng có `created_by` khác NULL (món người dùng tạo) bị loại và được báo cáo.
2. Với mỗi dòng:
   - **Làm sạch tên**: đổi NBSP (U+00A0) và khoảng trắng liên tiếp thành một dấu cách, bỏ khoảng trắng đầu/cuối. Hai tên trong bản xuất hiện tại bị đổi theo cách này: mã 324 và 349.
   - Tra tên danh mục.
   - Kiểm tra số liệu: nằm trong `decimal(6,2)`, không âm, kcal khác 0, đủ 4 macro. Xơ được phép NULL.
3. **Nhóm trùng tên**: so tên đã làm sạch, không phân biệt hoa thường. Trong mỗi nhóm, mục có mã nhỏ nhất là **mục chuẩn**; các mục còn lại có `duplicateOf` trỏ về mã đó, kể cả khi số liệu lệch nhẹ (báo cáo liệt kê các nhóm này). Seeder dùng mọi mục để nhận lại dòng cũ, nhưng chỉ chèn mục chuẩn vào DB chưa có.
4. **Kiểm tra năng lượng**: tính |kcal − (4P + 4G + 9L)| / (4P + 4G + 9L). Mục lệch quá **10%** có `energyCheckExempt = true`. USDA tính carbs bằng hiệu số và gộp cả xơ (xem ADR 0001, mục 5), nên rau quả nhiều xơ thường có kcal thấp hơn 4P+4G+9L.
5. Ghi JSON: mã, tên, danh mục (tên danh mục USDA gốc), kcal / protein / fat / carbs / xơ trên 100 g, `sourceRef = "USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro {code}"`, `energyCheckExempt`, `duplicateOf`. Danh sách danh mục xếp theo chữ cái; món xếp theo mã.

## Sau khi chạy

- Chạy hai lần phải ra file giống hệt nhau (so bằng `sha256sum`/`Get-FileHash`).
- Chạy `dotnet test SmartMacro.Tests --filter "FullyQualifiedName~UsdaFoodDataTests"` để kiểm tra lại file dữ liệu.
- Seeder dùng chính sách không ghi đè cho USDA: sửa số liệu trong file **không** làm đổi dinh dưỡng của dòng đã có trong DB. Seeder chỉ ghi cảnh báo "lệch giá trị". Xem ADR 0003.
