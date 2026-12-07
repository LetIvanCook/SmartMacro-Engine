// Kiểu dữ liệu của API số đo cơ thể và gợi ý bài tập (JSON camelCase).
// Đối chiếu với SmartMacro.Api/DTOs/BodyMetricDTOs.cs và WorkoutSuggestionDTOs.cs.

export interface BodyMetricResponseDto {
  recordedDate: string; // YYYY-MM-DD
  weightKg: number;
  heightCm: number | null;
}

export interface BodyMetricUpsertRequestDto {
  weightKg: number;
  heightCm?: number | null;
}

export type WorkoutStatus = "on_target" | "surplus" | "below_target" | "not_applicable";

export type EnergyGoalSource = "daily_target" | "tdee_rule";

export interface WorkoutProfileDto {
  ageYears: number | null;
  biologicalSex: string | null;
  weightKg: number;
  heightCm: number | null;
  activityLevel: string | null;
  goalType: string | null;
}

export interface WorkoutActivitySuggestionDto {
  activityCode: string;
  activityName: string;
  met: number;
  minutes: number | null; // null: gợi ý loại hình tập, không tính thời lượng và kcal
  estimatedKcal: number | null;
  cappedAtLimit: boolean;
}

export interface WorkoutSuggestionResponseDto {
  date: string; // YYYY-MM-DD, theo ngày của máy chủ
  status: WorkoutStatus;
  notApplicableReason: string | null;
  profile: WorkoutProfileDto;
  bmrKcal: number | null;
  pal: number | null;
  tdeeKcal: number | null;
  energyGoalKcal: number | null;
  energyGoalSource: EnergyGoalSource | null;
  consumedKcal: number;
  gapKcal: number | null; // đã ăn − mục tiêu
  toleranceKcal: number | null;
  safeFloorKcal: number | null;
  suggestions: WorkoutActivitySuggestionDto[];
  uncoveredKcal: number | null;
  warnings: string[];
  notes: string[];
  disclaimer: string;
  sources: string[];
}
