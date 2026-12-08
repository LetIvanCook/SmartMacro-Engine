// Nhật ký bài tập Cardio và Strength (F3, ADR 0006). Khớp ExerciseLogDTOs.cs.

export type ExerciseType = "cardio" | "strength";

export type ExerciseActivityCategory = "aerobic" | "strength";

/** Một hoạt động trong danh mục 2024 Adult Compendium có sẵn ở máy chủ. */
export interface ExerciseActivityResponseDto {
  compendiumCode: string;
  nameVi: string;
  descriptionEn: string;
  met: number;
  category: ExerciseActivityCategory;
}

export interface CreateCardioExerciseRequestDto {
  compendiumCode: string;
  durationMinutes: number;
  /** YYYY-MM-DD. Không gửi thì máy chủ lấy hôm nay theo giờ Việt Nam. */
  logDate?: string;
}

export interface ExerciseSetRequestDto {
  reps: number;
  weightKg: number;
}

/** compendiumCode và durationMinutes phải đi cùng nhau (cả hai hoặc không có cái nào). */
export interface CreateStrengthExerciseRequestDto {
  exerciseName: string;
  sets: ExerciseSetRequestDto[];
  compendiumCode?: string;
  durationMinutes?: number;
  logDate?: string;
}

export interface ExerciseSetResponseDto {
  setNumber: number;
  reps: number;
  weightKg: number;
}

/** MET, cân nặng cơ thể và kcal là snapshot lúc ghi. */
export interface ExerciseLogItemResponseDto {
  exerciseLogId: number;
  logDate: string;
  exerciseType: ExerciseType;
  compendiumCode: string | null;
  exerciseName: string;
  durationMinutes: number | null;
  met: number | null;
  bodyWeightKg: number | null;
  estimatedKcal: number | null;
  kcalNote: string | null;
  sets: ExerciseSetResponseDto[];
  /** Thời điểm ghi, UTC (ISO có hậu tố Z). */
  createdAt: string;
}

export interface DailyExerciseLogsResponseDto {
  date: string;
  totalEstimatedKcal: number;
  disclaimer: string;
  items: ExerciseLogItemResponseDto[];
}

export interface ExerciseKcalEstimateResponseDto {
  date: string;
  compendiumCode: string;
  nameVi: string;
  met: number;
  durationMinutes: number;
  bodyWeightKg: number | null;
  estimatedKcal: number | null;
  kcalNote: string | null;
  disclaimer: string;
}
