---
name: frontend-feature
description: Thêm một tính năng giao diện vào SmartMacro.Web (React 19 + TypeScript) theo cấu trúc đang dùng: types, api, components/<feature>, nhúng vào dashboard. Dùng khi task tạo màn hình, thẻ (panel/card) hoặc form mới gọi API backend.
---

# Tính năng frontend mới (SmartMacro.Web)

Quy tắc gốc: `AGENTS.md` §7 (Frontend). Ví dụ đầy đủ, nhỏ gọn nhất để bắt chước: F5
(`types/nutrition.types.ts`, `api/nutrition.api.ts`, `components/nutrition/MacroRecommendationCard.tsx`).
Ví dụ có tải dữ liệu, thêm/xóa và trạng thái lỗi: F3 (`components/exercise/ExerciseLogPanel.tsx`).

## Ba file cho mỗi tính năng

1. **`src/types/<feature>.types.ts`**
   - Comment đầu file ghi endpoint và DTO backend để đối chiếu, ví dụ `// Đối chiếu với SmartMacro.Api/DTOs/<X>DTOs.cs.`
   - Tên trường camelCase đúng như JSON. DTO trả về: trường có thể rỗng khai báo `| null` (máy chủ luôn gửi trường đó). DTO gửi lên: trường không bắt buộc dùng `?:`, như `exerciseLog.types.ts`.
2. **`src/api/<feature>.api.ts`**
   - Export một object `<feature>Api` gồm các hàm `async`, gọi qua `apiClient` từ `./client`, trả `response.data`.
   - Đường dẫn không có tiền tố `/api` (đã nằm trong base URL).
   - Không tự gắn token: interceptor của `client.ts` lo việc đó và tự refresh khi gặp 401.
3. **`src/components/<feature>/`**
   - Panel chính là named export `<Feature>Panel`, trừ khi được tải lười.
   - Tải dữ liệu bằng `useEffect` + `useState` với kiểu trạng thái `loading | error | ok` và cờ `ignore` khi unmount, như `ExerciseLogPanel`. Có sẵn `@tanstack/react-query` nhưng các panel hiện không dùng; giữ một kiểu thống nhất trừ khi chủ dự án quyết định khác.
   - Import theo đường dẫn tương đối (`../../api/...`) như code hiện có.
   - Dùng `components/ui/` (`Button`, `Card`, `Input`, `Label`) và icon `lucide-react`; style Tailwind tông `slate`, thẻ `bg-slate-900/80 border border-slate-800 rounded-2xl`.
   - Chữ hiển thị bằng tiếng Việt. Ngày theo giờ Việt Nam dùng `lib/date.ts` (`getLocalDateString`), không dùng `toISOString().slice(0, 10)`.

## Nguyên tắc nghiệp vụ

- **Frontend không tính lại số liệu khoa học** (BMR, TDEE, kcal, macro): lấy nguyên từ API, như `MacroRecommendationCard` và `KcalEstimateText`.
- Lỗi API: hiện thông báo thân thiện; không in nguyên `ProblemDetails` hay stack.
- Kiểm tra hiển thị ở **390px** và 1400px.
- Có nút chỉ có icon thì thêm `aria-label`.

## Nhúng vào trang

`pages/DashboardPlaceholderPage.tsx` đã quá lớn. **Không thêm logic vào đó** (AGENTS.md §7). Chỉ được thêm:
- 1 dòng `import` của panel;
- 1 dòng JSX `<FeaturePanel />` tại tab phù hợp.

Panel nặng hoặc kéo theo thư viện lớn (biểu đồ) thì tải lười: `const XPanel = lazy(() => import("../components/x/XPanel"));` bọc trong `Suspense` (xem `ProgressPanel`, cần `export default`).

## Không làm khi chưa được duyệt

- Thêm package npm (AGENTS.md §7).
- Sửa `api/client.ts`, `stores/auth.store.ts`, `hooks/useAuth.ts`, `routes/`.

## Kiểm tra trước khi báo xong

Trong `SmartMacro.Web/`:
```bash
npm run lint
npx tsc -b --noEmit
npm run build
```
Ghi kích thước bundle chính trước và sau (đang vượt 500 kB). Repo **chưa có test frontend** (không có script `test`): ghi `CHƯA CHẠY — chưa có test runner` trong walkthrough, không tự cài Vitest nếu task không yêu cầu.
