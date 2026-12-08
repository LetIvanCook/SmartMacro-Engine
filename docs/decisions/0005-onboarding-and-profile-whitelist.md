# ADR 0005: Wizard đăng ký nhiều bước và whitelist hồ sơ khi đăng ký

- Ngày: 2026-12-08
- Trạng thái: Đã chấp nhận (F4)
- Liên quan: ADR 0002 (`0002-workout-suggestions.md`), `docs/walkthroughs/2026-12-08_F4.md`

## 1. Bối cảnh

Trước F4:
- `/register` là một form một trang. Form không có ô cân nặng hay chiều cao. Người dùng mới chỉ nhập được số đo ở panel "Gợi ý tập luyện" trên dashboard.
- `POST /api/auth/register` lưu thẳng `biological_sex`, `activity_level`, `goal_type` và `date_of_birth`, không kiểm tra gì (`AuthService.RegisterAsync`). DB của chủ dự án đã có một người dùng với `activity_level='string'` và `goal_type='string'`. DB cũng không có CHECK constraint cho các cột này.
- Bộ tính BMR/TDEE (ADR 0002) chỉ hiểu một tập giá trị cố định. Giá trị khác làm gợi ý tập trả `not_applicable`.

Ràng buộc của F4, vì sáng hôm sau là buổi demo:
- không đổi schema, không tạo migration;
- không đổi hợp đồng API đăng ký/đăng nhập, không đổi luồng đăng nhập;
- không viết lại công thức BMR/TDEE ở frontend;
- không thêm package.

## 2. Quyết định

### 2.1. Whitelist ở `POST /api/auth/register`

`AuthService.ValidateProfile` kiểm tra hồ sơ trước khi tạo user. Tập giá trị lấy từ `EnergyRuleConstants`, tức đúng tập mà bộ tính năng lượng nhận:

| Trường | Giá trị hợp lệ | Nguồn trong code |
|---|---|---|
| `biologicalSex` | `male`, `female` | `SexMale`, `SexFemale` |
| `activityLevel` | `sedentary`, `light`, `moderate`, `heavy`, `athlete` | khóa của `PalByActivityLevel` |
| `goalType` | `cutting`, `maintenance`, `bulking` | `GoalTypes` |

- Giá trị được chuẩn hóa bằng `NormalizeProfileValue` (bỏ khoảng trắng hai đầu, chữ thường) rồi mới so khớp. **Giá trị đã chuẩn hóa là giá trị được lưu.** Vì vậy `"Male"` vẫn được nhận như trước, và dữ liệu mới luôn ở dạng chuẩn.
- Giá trị sai thì ném `ArgumentException`; `GlobalExceptionHandler` có sẵn trả **400 ProblemDetails** (`title: "Bad Request"`) với thông điệp tiếng Việt liệt kê các giá trị hợp lệ.
- **Thứ tự kiểm tra:** việc tra email trùng (409) vẫn chạy trước, kiểm tra hồ sơ chạy sau. Lý do: test có sẵn `Register_EmailAlreadyExists_ThrowsException` gửi request không có giới tính và ngày sinh, và mong đợi 409. Giữ thứ tự này thì hành vi 409 không đổi và không phải sửa test đó. Cái giá là request sai hồ sơ vẫn tốn một truy vấn tra email.

### 2.2. Ngày sinh

- Ngày sinh phải nằm trong `[1900-01-01, IAppClock.Today]`; "hôm nay" tính theo ngày Việt Nam như mọi ngày nghiệp vụ khác.
- **Mốc 1900-01-01 là lựa chọn thiết kế, không có nguồn khoa học.** Mục đích chỉ là chặn giá trị rõ ràng vô lý, đặc biệt là `DateOnly` mặc định `0001-01-01` khi client bỏ trống trường.
- Backend không đặt tuổi tối thiểu. Frontend hiện ghi chú (không chặn) khi tuổi nằm ngoài 19–59, vì gợi ý tập chỉ áp dụng cho khoảng tuổi này (`EnergyRuleConstants.MinAgeYears`/`MaxAgeYears`, ADR 0002).

### 2.3. Phạm vi whitelist

- **Chỉ** áp cho `POST /api/auth/register`. `PUT /api/users/{id}` (chỉ chủ sở hữu được gọi từ SEC-01; frontend không gọi) vẫn nhận giá trị tùy ý và được đưa vào backlog.
- Dữ liệu cũ **không bị sửa**. Người dùng đã có giá trị sai vẫn đăng nhập bình thường; gợi ý tập của họ vẫn `not_applicable` như trước.

### 2.4. Wizard 4 bước ở frontend

- `/register` vẫn là route cũ. `RegisterPage.tsx` chỉ còn render `components/onboarding/OnboardingWizard`.
- Các bước: 1. Mục tiêu, 2. Mức vận động, 3. Thông tin cơ thể, 4. Tài khoản.
- Một instance `react-hook-form` cho cả 4 bước, nên dữ liệu được giữ khi quay lại. Bấm "Tiếp tục" chỉ kiểm tra các trường của bước hiện tại (`trigger`).
- Giới hạn kiểm tra giống backend:
  - ngày sinh: `AuthService.MinDateOfBirth`;
  - cân nặng và chiều cao: `BodyMetricService`;
  - độ dài họ tên/email: độ dài cột trong `SmartMacroDbContext`.
- Chiều cao **bắt buộc** trong wizard (backend cho phép bỏ trống), vì thiếu chiều cao thì không tính được BMR.
- Mô tả mục tiêu bám đúng hành vi backend: cutting dùng E = TDEE − 500; maintenance và bulking dùng E = TDEE. Không ghi "ăn dư" cho tăng cân vì backend không cộng thêm năng lượng.
- Số ngày/tuần ở mô tả mức vận động lấy lại từ nhãn của form cũ; đây là nhãn giao diện, không phải trích dẫn FAO. Câu "Vận động viên" do agent viết, chủ dự án đã duyệt.
- Cuối bước 1 và bước 2 có dòng "Thông tin chỉ mang tính tham khảo, không thay thế tư vấn của chuyên gia y tế."
- Trường nào đang báo lỗi thì được kiểm tra lại ngay khi người dùng đổi giá trị. Lý do: chế độ `onTouched` chỉ kiểm tra lại sau khi trường bị blur, mà radio và ô ngày thường chưa blur khi người dùng đã sửa xong.

### 2.5. Sau khi tạo tài khoản

1. Gọi `POST /api/auth/register` có sẵn qua `authApi.register`, không qua `useAuth().register` (hàm này tự gọi `setAuth` và chuyển trang).
2. Lưu số đo đầu tiên bằng `PUT /api/body-metrics/{hôm nay theo đồng hồ thiết bị}`. Nếu máy chủ trả 400 có chữ "tương lai" (máy lệch múi giờ, đi trước giờ Việt Nam), **thử lại đúng một lần với ngày hôm trước**. Mọi lỗi khác, hoặc lần thử lại cũng lỗi, chỉ dẫn tới một cảnh báo: tài khoản vẫn đã được tạo, và người dùng được hướng dẫn nhập lại số đo ở dashboard.
3. Nếu lưu được số đo, gọi `GET /api/workout-suggestions/today` (endpoint có sẵn) để hiện màn hình tóm tắt: BMR, PAL, TDEE, mục tiêu năng lượng hôm nay, kèm disclaimer của máy chủ. **Mọi con số đều do máy chủ tính.** Nếu lời gọi này lỗi, màn hình chỉ hiện phần tài khoản.
4. Bước 2 và 3 gắn `Authorization: Bearer <token vừa nhận>` vào từng request (`api/onboarding.api.ts`). Interceptor của `apiClient` chỉ ghi đè header khi store đã có token, nên header này được giữ.
5. `setAuth` chỉ được gọi khi người dùng bấm "Vào trang chính"; sau đó chuyển tới `/dashboard` như trước. Lý do: `AppRoutes` tự chuyển `/register` sang `/dashboard` ngay khi đã đăng nhập, nên nếu gọi `setAuth` sớm thì wizard bị tháo trước khi kịp lưu số đo và hiện tóm tắt.
6. Từ lúc tài khoản đã tạo thì không có nút quay lại, để tránh đăng ký hai lần.

### 2.6. Các phương án đã loại

- **Gọi `setAuth` ngay và sửa `AppRoutes` để không chuyển trang khi đang onboarding:** phải đổi route guard và store, rủi ro hơn ngay trước buổi demo.
- **Hiện tóm tắt trên dashboard:** phải thêm logic vào `DashboardPlaceholderPage.tsx`, trái quy tắc AGENTS.md mục 7.
- **Thêm cân nặng/chiều cao vào DTO đăng ký:** đổi hợp đồng API, không được phép trong F4.

## 3. Hệ quả

- Không đổi schema, không có migration, không đổi DTO, URL hay luồng đăng nhập. Không thêm package.
- `AuthService` nhận thêm `IAppClock` qua DI.
- 12 file integration test đổi payload `"active"` thành `"moderate"` và `"maintain"` thành `"maintenance"`, không đổi logic hay assertion.
- Client cũ gửi giá trị ngoài tập (Swagger, Postman, script) giờ nhận 400 khi đăng ký. Collection Postman "Register" đang dùng giá trị hợp lệ.
- Nếu người dùng đóng tab ở màn hình tóm tắt, tài khoản đã tồn tại nhưng chưa đăng nhập; họ chỉ cần đăng nhập lại.
- Việc phát hiện lỗi "ngày ở tương lai" dựa vào chữ "tương lai" trong thông điệp của `BodyMetricService`. Nếu thông điệp này đổi, việc thử lại với ngày hôm trước sẽ không chạy (vẫn chỉ ra cảnh báo, không mất tài khoản).
- Bundle chính tăng từ 537,64 kB lên 549,81 kB.
- Frontend chưa có test tự động (repo chưa cài Vitest). Giao diện được kiểm bằng Edge headless trong walkthrough F4.
