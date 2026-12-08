// Nhãn, màu và định dạng dùng chung cho tab Tiến trình.
// Màu theo MacroProgressBars: kcal sky, protein rose, carbs amber, fat emerald.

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
