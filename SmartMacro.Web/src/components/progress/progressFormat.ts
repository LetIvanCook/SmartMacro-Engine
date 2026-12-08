// Nhãn, màu và định dạng dùng chung cho tab Tiến trình.
// Màu theo MacroProgressBars: kcal sky, protein rose, carbs amber, fat emerald.
// Cân nặng, nước, bước chân, giấc ngủ chỉ vẽ một mình nên mỗi chỉ số một màu riêng.

export interface SeriesMeta {
  label: string;
  color: string;
  /** Lớp Tailwind cho chữ tiêu đề thẻ tóm tắt. */
  textClass: string;
}

const SERIES_META: Record<string, SeriesMeta> = {
  kcal: { label: "Năng lượng", color: "#38bdf8", textClass: "text-sky-400" },
  protein_g: { label: "Protein", color: "#fb7185", textClass: "text-rose-400" },
  carbs_g: { label: "Carbs", color: "#fbbf24", textClass: "text-amber-400" },
  fat_g: { label: "Fat", color: "#34d399", textClass: "text-emerald-400" },
  weight_kg: { label: "Cân nặng", color: "#a78bfa", textClass: "text-violet-400" },
  water_ml: { label: "Nước", color: "#22d3ee", textClass: "text-cyan-400" },
  steps: { label: "Bước chân", color: "#fb923c", textClass: "text-orange-400" },
  sleep_hours: { label: "Giấc ngủ", color: "#818cf8", textClass: "text-indigo-400" },
};

export function getSeriesMeta(key: string): SeriesMeta {
  return SERIES_META[key] ?? { label: key, color: "#94a3b8", textClass: "text-slate-300" };
}

const numberFormat = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 1 });

export function formatNumber(value: number): string {
  return numberFormat.format(value);
}

export function formatValue(value: number | null, unit: string): string {
  return value === null ? "—" : `${formatNumber(value)} ${unit}`;
}

/** Số giờ thập phân từ API → giờ và phút, làm tròn đến phút: 7.33 → "7 giờ 20 phút". */
export function formatHoursMinutes(hours: number | null): string {
  if (hours === null) return "—";
  const totalMinutes = Math.round(hours * 60);
  return `${Math.floor(totalMinutes / 60)} giờ ${totalMinutes % 60} phút`;
}

/** "2026-12-07" → "07/12". Tách chuỗi, không qua Date để tránh lệch múi giờ. */
export function formatShortDate(isoDate: string): string {
  const [, month, day] = isoDate.split("-");
  return `${day}/${month}`;
}

/** "2026-12-07" → "07/12/2026". */
export function formatFullDate(isoDate: string): string {
  const [year, month, day] = isoDate.split("-");
  return `${day}/${month}/${year}`;
}
