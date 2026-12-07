/**
 * Ngày theo múi giờ của trình duyệt, dạng YYYY-MM-DD, lệch `offsetDays` so với hôm nay.
 * Không dùng toISOString() vì hàm đó trả ngày UTC: từ 00:00 đến 06:59 giờ Việt Nam
 * kết quả là ngày hôm trước.
 */
export function getLocalDateString(offsetDays = 0): string {
  const d = new Date();
  d.setDate(d.getDate() + offsetDays);
  const year = d.getFullYear();
  const month = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}
