// Khớp SmartMacro.Api/DTOs/ProgressDTOs.cs (GET /api/progress, F1 và F1b).

export type ProgressMetric = "calories" | "macros" | "weight" | "water" | "steps" | "sleep";

export type ProgressDays = 7 | 30 | 90;

/** kcal | protein_g | carbs_g | fat_g | weight_kg | water_ml | steps | sleep_hours (có thể thêm sau này). */
export type ProgressSeriesKey = string;

export interface ProgressPointDto {
  /** YYYY-MM-DD theo giờ Việt Nam. */
  date: string;
  /** Null khi ngày đó không có dữ liệu (không phải 0). */
  value: number | null;
  /** Mục tiêu hiệu lực của ngày; null nếu chưa có mục tiêu hoặc chỉ số không có mục tiêu. */
  target: number | null;
}

export interface ProgressSummaryDto {
  average: number | null;
  daysWithData: number;
  daysWithTarget: number;
  daysWithinTarget: number | null;
  tolerancePercent: number;
  /** True nếu hôm nay không được tính vào thống kê (calories, macros, water, steps). */
  excludesToday: boolean;
}

export interface ProgressSeriesDto {
  key: ProgressSeriesKey;
  unit: string;
  /** Mục tiêu hiệu lực của ngày cuối khoảng. */
  target: number | null;
  points: ProgressPointDto[];
  summary: ProgressSummaryDto;
}

export interface ProgressResponseDto {
  metric: ProgressMetric;
  days: number;
  from: string;
  to: string;
  series: ProgressSeriesDto[];
}
