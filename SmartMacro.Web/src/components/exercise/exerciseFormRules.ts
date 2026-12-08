import axios from "axios";

// Cùng giới hạn với backend (ExerciseLogService, ADR 0006). Máy chủ vẫn là nơi quyết định cuối cùng.
export const MIN_DURATION_MINUTES = 1;
export const MAX_DURATION_MINUTES = 600;
export const MAX_EXERCISE_NAME_LENGTH = 150;
export const MAX_SETS = 20;
export const MIN_REPS = 1;
export const MAX_REPS = 100;
export const MIN_SET_WEIGHT_KG = 0;
export const MAX_SET_WEIGHT_KG = 500;

/** Thời gian chờ trước khi gọi API ước tính kcal (ms). */
export const ESTIMATE_DEBOUNCE_MS = 400;

export const KCAL_DISCLAIMER = "kcal ước tính, chỉ để tham khảo, không ảnh hưởng gợi ý tập luyện.";

/** Số phút hợp lệ (số nguyên 1–600) hoặc null khi rỗng/sai. */
export function parseDurationMinutes(text: string): number | null {
  const trimmed = text.trim();
  if (!/^\d+$/.test(trimmed)) return null;
  const value = Number(trimmed);
  return value >= MIN_DURATION_MINUTES && value <= MAX_DURATION_MINUTES ? value : null;
}

/** Số nguyên không âm hoặc null. */
export function parseInteger(text: string): number | null {
  const trimmed = text.trim();
  return /^\d+$/.test(trimmed) ? Number(trimmed) : null;
}

/** Số thập phân không âm, nhận cả dấu phẩy, hoặc null. */
export function parseDecimal(text: string): number | null {
  const trimmed = text.trim().replace(",", ".");
  return /^\d+(\.\d+)?$/.test(trimmed) ? Number(trimmed) : null;
}

export function formatKcal(value: number): string {
  return value.toLocaleString("vi-VN", { maximumFractionDigits: 2 });
}

export function describeError(err: unknown, fallback: string): string {
  if (axios.isAxiosError(err) && err.response?.status === 400) {
    const data = err.response.data as { detail?: string } | undefined;
    return data?.detail ?? fallback;
  }
  return fallback;
}

export const SELECT_CLASS_NAME =
  "w-full h-10 rounded-md border border-slate-700 bg-slate-950 px-3 text-sm text-slate-100 focus:outline-none focus:ring-2 focus:ring-emerald-500 disabled:opacity-50";
