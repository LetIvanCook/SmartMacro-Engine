# ADR 0003: Nạp thực phẩm USDA bằng seeder (mã nội bộ, nhận lại dòng cũ)

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (S2-02)
- Liên quan: ADR 0001 (`0001-vtn-fct-2007-reference-foods.md`), `docs/walkthroughs/2026-12-08_S2-02.md`

## 1. Bối cảnh

Trạng thái 3 database theo xác nhận của chủ dự án ngày 2026-12-08:

| Database | Món ăn | Migration | Ghi chú |
|---|---|---|---|
| **DB cũ `SmartMacroEngine`** (SQL Server local) | 377 món `source='usda'` (food_id 1..377), tên tiếng Anh, chưa có mã nguồn | Chỉ `InitialCreate` | **Không phải** DB mà app dùng ở Development. Bản xuất bảng `foods` và mọi câu SQL khảo sát của S2-02 chạy trên DB này. |
| **DB của app ở Development** | 35 món: 34 `system_verified` (tên tiếng Việt, id 1–5 và 38–66) và 1 `user_submitted` (id 67, "cà phê sữa"); 0 món USDA | Đã có 5 migration, thiếu `AddFoodSourceReference` | Lần chạy Development đầu tiên sau khi merge sẽ tự áp migration đó rồi mới seed. |
| **Azure SQL** | 114 món VTN-FCT 2007 (seed ở S2-01); 0 USDA; không có 34 món `system_verified` | Đủ | |

Mục tiêu: đưa bộ USDA lên Azure (và DB của app) theo cách **tái lập được**, tức dữ liệu nhúng trong assembly cộng seeder, giống VTN ở ADR 0001. Đồng thời, nếu seeder gặp một DB đã có sẵn các dòng USDA cũ (như DB cũ), nó **không được tạo dòng trùng**.

## 2. Nguồn dữ liệu

**Chưa xác định.** Repo và chủ dự án đều không có thông tin về bộ dữ liệu, phiên bản hay cách import của 377 món này. ADR này **không khẳng định** đây là bộ dữ liệu USDA nào hay phiên bản nào.

Những gì biết được từ chính bản xuất:

- `source='usda'`, `is_verified=1`, `created_by` NULL ở cả 377 dòng.
- `created_at` là 2026-07-27, chia làm 2 đợt: 200 dòng và 177 dòng.
- Danh mục trỏ tới 19 trong 28 danh mục tiếng Anh của bảng `food_categories` trong DB cũ.
- Không có cột mã USDA (FDC ID hay NDB number).

Hệ quả: `SourceFoodCode` của món USDA là **mã nội bộ SmartMacro**, bằng `food_id` của món trong DB cũ, **không phải mã USDA**. Điều này được ghi trong `SourceRef` của từng món:

> `USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro {code}`

Giấy phép: vì chưa xác định được nguồn nên chưa xác định được giấy phép. **Chủ dự án chịu trách nhiệm** xác nhận quyền sử dụng trước khi dùng số liệu này trong luận văn. Dữ liệu dùng cho mục đích học thuật.

Khác biệt định nghĩa carbohydrate và xơ giữa USDA ("by difference", gồm xơ) và VTN-FCT 2007 (glucid không gồm celluloza) đã nêu ở **ADR 0001, mục 5**. ADR này chỉ tham chiếu, không nhắc lại.

## 3. Quyết định

1. **Không đổi schema.** `source varchar(20)` chứa được `'usda'`. Hai cột `source_food_code`, `source_ref` và unique index có lọc `UQ_foods_source_code` đã có từ S2-01.
2. **Dữ liệu**: `SmartMacro.Api/Data/Seed/usda_foods.json` gồm 377 mục, nhúng vào assembly (`EmbeddedResource`, `LogicalName` cố định `SmartMacro.Api.Data.Seed.usda_foods.json`). File được sinh bằng `tools/usda_foods/build_usda_seed.py` từ bản xuất nằm ngoài repo và không được commit.

   | Trường `Food` | Giá trị |
   |---|---|
   | `FoodName` | Tên tiếng Anh gốc, đã làm sạch khoảng trắng (mục 4) |
   | `KcalPer100g`, `ProteinGPer100g`, `CarbsGPer100g`, `FatGPer100g`, `FiberGPer100g` | Lấy nguyên từ DB cũ. Xơ NULL ở 192 món. |
   | `CategoryId` | Theo **tên danh mục USDA gốc** (phương án A, mục 6). Seeder tạo danh mục còn thiếu theo tên, không phân biệt hoa thường. |
   | `IsVerified` | `true` |
   | `Source` / `SourceFoodCode` / `SourceRef` | `usda` / mã nội bộ / chuỗi ở mục 2 |

3. **Không làm tên tiếng Việt** cho món USDA.

## 4. Làm sạch dữ liệu

- **NBSP**: 2 tên chứa ký tự U+00A0 (NO-BREAK SPACE) là mã 324 (`Corn, sweet, yellow and white kernels, fresh, raw`) và mã 349 (`Beef, tenderloin steak, raw`). Trong file seed, ký tự này được đổi thành khoảng trắng thường, và khoảng trắng liên tiếp được gộp lại. Đây là việc làm sạch dữ liệu: DB mới nhận tên sạch. Khi nhận lại dòng cũ, seeder **không ghi đè tên**; nó so khớp bằng tên đã chuẩn hóa.
- **Tên trùng**: có 47 nhóm (96 dòng) trùng tên sau khi chuẩn hóa (không phân biệt hoa thường, gộp khoảng trắng). Trong mỗi nhóm:
  - **mục chuẩn** là mục có mã (food_id) nhỏ nhất;
  - các mục còn lại có trường `duplicateOf` trỏ về mã đó, tổng cộng **49** mục;
  - kết quả là **328** mục chuẩn.
  - Có 15 nhóm mà các mục lệch nhau nhẹ về giá trị (ví dụ `Broccoli, raw`: mã 5 là 32 kcal, mã 104 là 31 kcal). Chúng vẫn lấy mã nhỏ nhất làm chuẩn; danh sách đầy đủ ở walkthrough S2-02.
  - 3 cặp chỉ khác đuôi `(Includes foods for USDA's Food Distribution Program)` (31/81, 37/88, 55/90) **không** bị coi là trùng, theo quyết định của chủ dự án.
- **Năng lượng**: độ lệch tính bằng |kcal − (4P + 4G + 9L)| / (4P + 4G + 9L).
  - Ngưỡng là **10%**. Ngưỡng này rộng hơn 5% của VTN vì carbs của USDA tính bằng hiệu số và gộp cả xơ.
  - Có đúng **21 mục** vượt ngưỡng (lớn nhất 19,31%) và được đánh dấu `energyCheckExempt`. Đó là mã 3, 4, 5, 12, 16, 19, 30, 32, 33, 36, 38, 39, 53, 55, 59, 85, 86, 90, 93, 104, 105.
  - Cả 21 mục đều có kcal **thấp hơn** 4P+4G+9L, chủ yếu là rau quả nhiều xơ. Điều này phù hợp với việc carbs gồm xơ, nhưng chưa được kiểm chứng là nguyên nhân duy nhất.
  - Mẫu số khác với test VTN (VTN chia cho kcal); ở đây chọn 4P+4G+9L để khớp đúng con số đã được duyệt khi khảo sát.

## 5. Seeder: chính sách theo bộ dữ liệu

`ReferenceDataSeeder` nhận thêm `ReferenceSeedPolicy`. Lúc khởi động, `ReferenceDataStartup` seed lần lượt **VTN rồi USDA**. Mỗi bộ dữ liệu có một lần `SaveChanges` riêng, bọc trong `CreateExecutionStrategy`. Mọi quy tắc của S2-01 giữ nguyên:

- cờ `Database:SeedReferenceData` (không đặt thì chỉ bật ở Development);
- cờ tắt thì không mở kết nối DB;
- ngoài Development, lỗi được log rồi ném lại; ở Development chỉ log rồi chuyển sang bộ kế tiếp.

| | VTN (`UpdateInPlace`, hành vi S2-01, không đổi) | USDA (`InsertAndReclaim`) |
|---|---|---|
| Dòng đã có mã `(source, code)` | Cập nhật tên, danh mục, dinh dưỡng, xơ, `SourceRef` | Chỉ cập nhật `SourceRef`. Dinh dưỡng khác file thì **giữ giá trị DB**, đếm "lệch giá trị" và cảnh báo. |
| Dòng cũ cùng nguồn chưa có mã | Không xét | **Nhận lại** (bên dưới) |
| Mục có `duplicateOf` mà DB chưa có dòng | (không có) | **Không chèn** |
| Dòng có `CreatedBy` | Bỏ qua, cảnh báo | Không bao giờ là ứng viên nhận lại; bỏ qua nếu đã mang mã |
| Xóa | Không bao giờ | Không bao giờ |

**Nhận lại (chống trùng).** Ứng viên là các dòng có `Source='usda'`, `SourceFoodCode IS NULL` và `CreatedBy IS NULL`. Nhận lại một dòng **chỉ** gán `SourceFoodCode` và `SourceRef`: không chèn, không đổi FoodId, tên, danh mục hay dinh dưỡng. Thứ tự xử lý:

1. **Ghép chính xác** theo (tên chuẩn hóa, kcal, protein, carbs, fat, xơ). Tên chuẩn hóa là tên đã gộp mọi khoảng trắng (kể cả NBSP), không phân biệt hoa thường. Trong một nhóm giống hệt nhau, mục được sắp theo mã tăng dần, dòng theo FoodId tăng dần, rồi ghép từng cặp theo thứ tự. Trên DB cũ, cách này cho ra FoodId = mã ở cả 377 dòng (đã chạy tay và có test).
2. Nếu phần còn lại của một tên có **đúng 1 mục và 1 dòng**: nhận lại, giữ giá trị DB, đếm "lệch giá trị" và cảnh báo để chủ dự án quyết định.
3. Nếu tên vẫn còn dòng cũ mà không ghép được một-một (**mơ hồ**): **không chèn, không nhận lại**, đếm "mơ hồ" và cảnh báo (chỉ log mã, không log giá trị).
4. Tên không còn dòng cũ nào: chèn mới, trừ mục có `duplicateOf`.

Log cho mỗi bộ dữ liệu ghi các số đếm: danh mục thêm; món thêm, nhận lại, cập nhật, không đổi, bỏ qua, trùng không chèn, mơ hồ; lệch giá trị.

**Kết quả dự kiến:**

| DB | VTN | USDA |
|---|---|---|
| DB của app (35 món sẵn) | thêm 114 | thêm 328, trùng không chèn 49, nhận lại 0. Tổng 477 dòng; 35 món cũ không đổi. |
| Azure (đã có 114 VTN) | không đổi 114 | thêm 328, trùng không chèn 49 |
| DB cũ (377 USDA chưa có mã) | thêm 114 | **nhận lại 377**, thêm 0; tổng `usda` vẫn 377 |

Ở DB của app và Azure, phần nhận lại không có tác dụng gì. Nó được giữ làm **lưới an toàn** cho DB nào đã có sẵn dòng USDA cũ.

## 6. Phương án đã cân nhắc

**Khóa nhận diện:**
- (a) Mã USDA thật: bản xuất không có mã. Muốn có thì phải tra theo tên và giá trị, tức là đoán. Loại.
- (b) Mã tuần tự, khớp theo tên: mơ hồ ở 47 nhóm trùng tên. Loại.
- (c) Khớp thẳng FoodId = mã: chỉ đúng trên DB cũ, sẽ chèn trùng ở DB khác. Loại.
- **(b′) Chọn**: mã = food_id cũ, khớp theo tên chuẩn hóa cộng 5 giá trị, ghép theo thứ tự. Không phụ thuộc FoodId nhưng vẫn cho ra FoodId = mã trên DB cũ.

**Danh mục:**
- **A. Chọn**: giữ tên danh mục USDA gốc. Không phải tự phân loại; DB cũ và DB mới khớp nhau.
- B1. Ánh xạ sang 4 nhóm nhưng không đổi danh mục khi nhận lại: DB cũ và Azure lệch nhau. Loại.
- B2. Ánh xạ và đổi danh mục khi nhận lại: để sau (mục 8).

Đánh đổi của A: danh sách danh mục lẫn 4 tên tiếng Việt và 19 tên tiếng Anh. Hiện danh mục chỉ dùng để lọc và hiển thị; engine tối ưu không dùng.

## 7. Hệ quả và lưu ý

- **Sao lưu trước khi chạy**: chủ dự án sẽ sao lưu DB của app trước lần chạy Development đầu tiên sau khi merge. Lần chạy đó sẽ áp migration `AddFoodSourceReference` rồi seed 114 VTN cộng 328 USDA.
- **Azure**: nạp một lần theo `docs/deploy/AZURE_APP_SETTINGS.md` mục 4 (thủ tục chung cho VTN và USDA).
- **34 món `system_verified`** ở DB của app chưa rõ nguồn số liệu và **không có trên Azure**. Seeder không đọc, không đổi, không xóa chúng (có test). Nạp chúng lên Azure là task riêng, cần xác định nguồn trước.
- **Sửa số liệu USDA sau này**: sửa file seed **không** làm đổi dòng đã có trong DB (chính sách không ghi đè); seeder chỉ cảnh báo "lệch giá trị". Muốn sửa giá trị trong DB thì cần quyết định và task riêng.
- DB cũ vẫn giữ 47 nhóm tên trùng. Seeder không gộp hay xóa, vì có thể đang có nhật ký hoặc tồn kho tham chiếu.
- Giới hạn: số liệu chưa được đối chiếu với bất kỳ ấn bản USDA nào; phép kiểm tra 4P+4G+9L không phát hiện được số sai mà vẫn tự nhất quán.

## 8. Việc để sau

1. **Gộp danh mục (B2)**: ánh xạ 19 danh mục USDA sang 4 nhóm của VTN. Bảng dưới đây là điểm xuất phát, **không áp dụng trong PR này**. Có 15 dòng không hợp nhóm nào thì để NULL; 16 ngoại lệ cấp món theo tiền lệ VTN.

   | id (DB cũ) | Danh mục USDA | Số dòng | Đề xuất |
   |---|---|---|---|
   | 1 | Dairy and Egg Products | 47 | Béo & sữa; riêng 9 dòng trứng (13, 14, 15, 43, 44, 45, 107, 108, 109) vào Đạm chính |
   | 4 | Fats and Oils | 1 | Béo & sữa |
   | 5 | Poultry Products | 12 | Đạm chính |
   | 7 | Sausages and Luncheon Meats | 10 | Đạm chính |
   | 10 | Pork Products | 7 | Đạm chính |
   | 13 | Beef Products | 21 | Đạm chính |
   | 15 | Finfish and Shellfish Products | 24 | Đạm chính |
   | 16 | Legumes and Legume Products | 22 | Đạm chính |
   | 17 | Lamb, Veal, and Game Products | 2 | Đạm chính |
   | 12 | Nut and Seed Products | 19 | Đạm chính |
   | 9 | Fruits and Fruit Juices | 63 | Rau củ & trái cây |
   | 11 | Vegetables and Vegetable Products | 90 | Rau củ & trái cây; riêng 7 dòng vào Tinh bột: 222, 223, 224 (khoai tây), 225 (khoai lang), 324 (ngô ngọt), 194 (bột khoai tây), 242 (bột sắn) |
   | 20 | Cereal Grains and Pasta | 41 | Tinh bột |
   | 18 | Baked Products | 3 | Tinh bột |
   | 2 | Spices and Herbs | 1 | NULL |
   | 6 | Soups, Sauces, and Gravies | 3 | NULL |
   | 14 | Beverages | 4 | NULL |
   | 19 | Sweets | 2 | NULL |
   | 25 | Restaurant Foods | 5 | NULL |

   Tổng: Đạm chính 128, Rau củ & trái cây 146, Tinh bột 51, Béo & sữa 39, NULL 15.

2. Xác định nguồn và phiên bản thật của bộ USDA, rồi (nếu có) bổ sung mã USDA vào `SourceRef`.
3. Khử trùng tên ở DB cũ, nếu chủ dự án vẫn dùng DB đó.
4. Nạp 34 món `system_verified` lên Azure sau khi xác định nguồn số liệu.
