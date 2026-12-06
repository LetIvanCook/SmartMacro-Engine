# ADR 0001: Nạp thực phẩm tham chiếu từ VTN-FCT 2007

- Ngày: 2026-12-06
- Trạng thái: Đã chấp nhận (S2-01 bước 1)
- Liên quan: `docs/walkthroughs/2026-12-06_S2-01-step0.md` (khảo sát), `docs/walkthroughs/2026-12-06_S2-01-step1.md` (thực hiện)

## 1. Bối cảnh

Bảng `foods` trong DB của chủ dự án đang có 377 món USDA (`source='usda'`, tên tiếng Anh). Repo không ghi lại nguồn gốc và phiên bản của bộ USDA này. Ứng dụng phục vụ người dùng Việt Nam và luận văn cần dữ liệu thực phẩm Việt Nam **có nguồn trích dẫn được**. Bộ giải GLOP và nhật ký bữa ăn chỉ dùng 4 trường: kcal, protein, glucid và lipid trên 100 g.

## 2. Nguồn dữ liệu

> Viện Dinh dưỡng (2007). *Bảng thành phần thực phẩm Việt Nam*. Hà Nội: Nhà xuất bản Y học.

Trong code và tài liệu, sách được gọi tắt là **VTN-FCT 2007**.

- **Chỉ đạo biên soạn:** PGS. TS. Nguyễn Công Khẩn (Viện trưởng Viện Dinh dưỡng).
- **Ban biên soạn:** PGS. TS. Nguyễn Công Khẩn, PGS. TS. Nguyễn Thị Lâm, PGS. TS. Hà Thị Anh Đào, ThS. Lê Hồng Dũng, TS. Lê Bạch Mai, KS. Nguyễn Văn Sĩ.
- **Ghi chú:** bản tài liệu số hóa đang dùng không có ISBN, nên ADR không ghi số ISBN.

Sách có 526 thực phẩm chia thành 14 nhóm, mỗi thực phẩm một trang. Các định nghĩa dùng trong ADR này lấy từ phần hướng dẫn của sách (trang PDF 8–11, trang in vii–x):

- Mọi số liệu tính **trên 100 g phần ăn được**. Cột "Thải bỏ (%)" cho biết tỷ lệ bỏ đi so với thực phẩm mua về.
- Năng lượng tính theo hệ số 4 / 9 / 4 kcal/g cho protein / lipid / glucid (7 kcal/g cho cồn); 1 kcal = 4,184 kJ.
- **Glucid tính bằng hiệu số**: 100 − (nước + protein + lipid + celluloza + tro), nên **không gồm** celluloza.
- **Celluloza** đo bằng phương pháp khối lượng. Đây là **xơ thô**, không tương đương xơ tiêu hóa (dietary fiber).
- Dấu "-" nghĩa là **chưa có số liệu**, còn 0 nghĩa là không có chất đó.

File PDF nằm ngoài repo và không được commit. Repo không chứa văn bản trang nào của sách; chỉ chứa số liệu đã chọn cùng số trang để truy vết.

## 3. Quyết định

1. **Thêm món VTN thành bản ghi mới** với `Source='vtn_fct_2007'`. Không ghi đè, không xóa, không sửa món có `Source` khác hoặc có `CreatedBy`.
2. **Schema tối thiểu** (migration `AddFoodSourceReference`, chỉ thêm):
   - `source_food_code int NULL`: mã số thực phẩm trong sách;
   - `source_ref nvarchar(100) NULL`: trích dẫn ngắn, dạng `VTN-FCT 2007, tr.<trang in>` kèm `; thải bỏ <n>%` khi sách có số này (kể cả 0%);
   - unique index có lọc `UQ_foods_source_code` trên `(source, source_food_code)` với điều kiện `source_food_code IS NOT NULL`, làm khóa tự nhiên cho seeder.
   - Không thêm `NameEn`, `IsEstimated`, `WastePct`. Tỷ lệ thải bỏ chỉ ghi trong `source_ref`, engine không dùng.
3. **Ánh xạ sang `Food`:**

   | Trường `Food` | Lấy từ sách |
   |---|---|
   | `FoodName` | Tên tiếng Việt, đã chuyển từ TCVN3 sang Unicode, viết hoa chữ cái đầu (TCVN3 không có chữ hoa có dấu nên sách in "ổi", "ớt"…) |
   | `KcalPer100g`, `ProteinGPer100g`, `CarbsGPer100g`, `FatGPer100g` | Năng lượng (KCal), Protein, Glucid, Lipid trên 100 g phần ăn được |
   | `FiberGPer100g` | **NULL**: celluloza là xơ thô, không ánh xạ sang xơ tiêu hóa |
   | `IsVerified` | `true` |
   | `CategoryId` | Theo 4 danh mục, nhận diện bằng `CategoryName`: Tinh bột (nhóm sách 1, 2), Đạm chính (3, 7, 8, 9), Rau củ & trái cây (4, 5), Béo & sữa (6, 10) |

4. **Danh sách 114 món**: lấy danh sách đã duyệt ở bước 0 (`docs/data/S2-01_candidate_foods.csv`), **loại 8 món có lipid "-"** và thay bằng 8 món cùng danh mục có đủ số liệu:

   | Loại | Thay bằng |
   |---|---|
   | Bún 1020 | Gạo nếp máy (Loại thường) 1002 |
   | Củ từ 2007 | Củ ấu 2001 |
   | Bí đao 4002 | Mướp 4054 |
   | Đậu cô ve 4029 | Đậu Hà Lan 4031 |
   | Rau mồng tơi 4080 | Rau giền cơm 4072 |
   | Rau ngót 4086 | Rau khoai lang 4076 |
   | Dứa ta 5014 | Dứa tây 5015 |
   | Quả thanh long 5044 | Quít 5047 |

   Lý do loại: cột `fat_g_per_100g` là `NOT NULL` và engine cần số. Ghi 0 thay cho "-" là đưa giả định vào dữ liệu ("-" là chưa có số liệu, không phải 0). Giữ Cá nục (8020) vì chỉ thiếu tỷ lệ thải bỏ, không thiếu macro. Danh sách cuối cùng nằm trong `SmartMacro.Api/Data/Seed/vtn_fct_2007_foods.json`; file CSV của bước 0 giữ nguyên làm hồ sơ khảo sát.

5. **Seeder trong ứng dụng (phương án B)** thay vì `HasData` trong migration (A) hay script SQL `MERGE` chạy tay (C):
   - Cờ `Database:SeedReferenceData`: không đặt thì chỉ bật ở Development, giống `Database:AutoMigrateOnStartup`. `docker-compose.yml` đặt `true`. Seeder chạy **sau** migrate.
   - Idempotent theo `(Source, SourceFoodCode)`; danh mục nhận diện theo `CategoryName`. Món chưa có thì thêm. Món đã có và `CreatedBy IS NULL` thì cập nhật `FoodName`, `CategoryId`, 4 macro, `FiberGPer100g = NULL` và `SourceRef` khi có trường khác. Món đã có nhưng có `CreatedBy` thì bỏ qua và ghi cảnh báo. **Không bao giờ xóa.**
   - Log số lượng thêm / cập nhật / không đổi / bỏ qua, không log giá trị dữ liệu.
   - Ngoài Development, lỗi seeder được log rồi ném lại (app dừng, giống migrate). Ở Development chỉ log.
   - Mọi thay đổi ghi bằng **một** lần `SaveChanges`, vốn là một transaction, bọc trong `Database.CreateExecutionStrategy()` để tương thích với `EnableRetryOnFailure`. Không dùng `BeginTransaction` thủ công.
   - Cờ tắt thì seeder không tạo scope, không tạo DbContext, nên không mở kết nối DB. Điều này quan trọng với Azure SQL serverless (auto-pause).
   - Dữ liệu là file JSON **nhúng vào assembly** (`EmbeddedResource`), nên luôn có trong gói `dotnet publish` và không đọc theo đường dẫn tương đối.

   Không chọn phương án A vì phải gán sẵn `FoodId` (DB đã dùng đến 377) và mỗi lần sửa số liệu lại cần một migration. Không chọn C vì không có test tự động và dễ lệch giữa các môi trường.

6. **Không làm món chế biến sẵn ở S2** (cơm, phở, trứng rán…). Sách không có nhóm món ăn chế biến. Tính từ nguyên liệu cần định lượng công thức, hệ số nở/hao hụt và lượng dầu thấm **có nguồn**; nếu tự đặt thì đó là giả định của agent đưa vào luận văn. Phần này tách thành task sau, chỉ làm khi có nguồn định lượng.

## 4. Cách trích và kiểm chứng

Công cụ: `tools/vtn_fct/extract_vtn_fct.py`, xem README cùng thư mục. Script chỉ dùng thư viện chuẩn của Python và Poppler `pdftotext`.

1. **Hai lần trích độc lập**: `pdftotext -layout` (đọc theo nhãn ở cột trái) và `pdftotext -raw` (đọc theo dòng). So từng trường: 9 trường × 526 trang = **4734 trường, 0 sai khác**. Script dừng nếu có sai khác.
2. **Kiểm tra công thức năng lượng 4P + 4G + 9L** (công thức của chính sách):
   - Trong toàn bộ 526 món, chỉ 2 món lệch quá max(5 kcal, 5%): Riềng (lipid "-") và Rượu trắng (có cồn). Cả hai đều không được chọn.
   - Trong 114 món được chọn, độ lệch lớn nhất là 3,75%, trung bình 0,42%. Phần lệch đến từ việc sách làm tròn kcal thành số nguyên.
   - Test `ReferenceFoodDataTests` chặn mọi món lệch quá 5% trừ khi có cờ `energyCheckExempt` (hiện không món nào có cờ này).
3. **Kiểm tra phụ**: kJ so với kcal × 4,184 (0 món lệch); tổng thành phần so với 100 (8 món lệch, đều là đồ uống có cồn, không được chọn).
4. **Kiểm tay 15 món** do chủ dự án làm: 3 món mỗi danh mục chọn ngẫu nhiên với seed `20261206`, cộng 3 món bị đánh dấu ở bước 0. Mở PDF theo **số trang PDF** và so tên, năng lượng, P, L, G, celluloza, thải bỏ. Bảng ở mục 6 của walkthrough bước 0. Sai 1 ô là dừng và rà lại bộ trích. 8 món thay thế không nằm trong mẫu này; trang PDF của chúng có trong walkthrough bước 1.
   - **Kết quả đối chiếu (2026-12-06):** chủ dự án đã đối chiếu tay với PDF theo số trang PDF, gồm 15 món của bước 0 và 8 món thay thế. Kết quả khớp toàn bộ.
5. Kết quả tái tạo được: chạy script hai lần ra file JSON giống hệt nhau (cùng SHA-256). Các số của 106 món giữ lại khớp 100% với bản trích ở bước 0.

Giới hạn đã biết:
- Bảng chuyển TCVN3 sang Unicode do agent viết theo hiểu biết về TCVN 5712:1993, chưa đối chiếu văn bản chuẩn. Bằng chứng gián tiếp: 526/526 tên không còn ký tự lạ, các tên đã đọc đều có nghĩa, và kiểm tay xác nhận thêm.
- Phép kiểm tra 4P + 4G + 9L không phát hiện được số sai mà vẫn tự nhất quán. Vì vậy vẫn cần kiểm tay.

## 5. Khác biệt giữa hai nguồn dữ liệu

| Điểm | VTN-FCT 2007 | Bộ USDA đang có trong DB |
|---|---|---|
| Glucid / carbohydrate | Tính bằng hiệu số và **không gồm** celluloza | "Carbohydrate, by difference" của USDA **gồm** xơ tiêu hóa |
| Xơ | Celluloza (xơ thô, phương pháp khối lượng), **không lưu** | Dietary fiber (có ở một phần món) |
| Đơn vị | 100 g **phần ăn được** | 100 g phần ăn được theo mô tả món của USDA |
| Trạng thái | Phần lớn là **nguyên liệu sống**; tên chỉ đôi khi ghi rõ (luộc, khô, rán…) | Tên mô tả trạng thái (raw, cooked…) |
| Ngôn ngữ tên | Tiếng Việt | Tiếng Anh |

Hệ quả: cùng một thực phẩm có thể có carbs khác nhau đáng kể giữa hai nguồn. Ví dụ súp lơ xanh: sách ghi glucid 2,9 g và celluloza 3,2 g trên 100 g. Không được trộn số của hai nguồn cho cùng một món, và khi so sánh trong luận văn phải nêu khác biệt định nghĩa này.

## 6. Cùng tồn tại với dữ liệu USDA

- Hai bộ dữ liệu là các bản ghi riêng, phân biệt bằng `source`. Seeder chỉ đọc và ghi các dòng `source='vtn_fct_2007'`; món USDA và món người dùng giữ nguyên (đã có test với 377 món USDA giả lập cùng món người dùng).
- Không gộp hay khử trùng giữa hai nguồn. Tìm bằng tiếng Việt sẽ thấy món VTN, tìm bằng tiếng Anh sẽ thấy món USDA. Engine tối ưu chỉ dùng món người dùng đã đưa vào tồn kho, nên không có chuyện hai nguồn bị cộng dồn tự động.
- Việc ưu tiên một nguồn trên giao diện hay tìm kiếm là quyết định riêng, chưa làm ở bước này.

## 7. Hệ quả

- Khi sửa lỗi số liệu: sửa `SELECTION` hoặc bộ trích, chạy lại script, commit file JSON; lần khởi động kế tiếp sẽ cập nhật tại chỗ.
- **Rủi ro snapshot nhật ký**: `MealLogService.UpdateMealLogAsync` hiện **luôn** tính lại snapshot từ giá trị `Food` hiện tại khi sửa một dòng nhật ký, kể cả khi không đổi gram. Vì vậy nếu số của một món VTN được cập nhật, các dòng nhật ký cũ của món đó sẽ đổi macro ở lần sửa kế tiếp. Bước này không sửa `MealLogService`; muốn chỉ tính lại khi `ConsumedGrams` đổi thì cần task riêng.
- **Azure**: nạp dữ liệu một lần bằng cách bật tạm cờ (xem `docs/deploy/AZURE_APP_SETTINGS.md`, mục 4). Lần khởi động đó đánh thức DB serverless.
- Test tích hợp đặt `Database:SeedReferenceData=false` trong `CustomWebApplicationFactory`; seeder có test riêng trên SQLite.

## 8. Giấy phép và mục đích sử dụng

Sách do Viện Dinh dưỡng biên soạn và NXB Y học xuất bản. Agent **không xác định được** điều khoản cho phép tái sử dụng số liệu trong phần mềm. **Chủ dự án chịu trách nhiệm xác nhận** quyền sử dụng. Dữ liệu được dùng cho **mục đích học thuật** (đồ án môn học và luận văn tốt nghiệp), có trích dẫn nguồn và số trang cho từng món. Repo chỉ chứa 114 bộ số liệu đã chọn, không chứa bản sao sách hay văn bản trang.
