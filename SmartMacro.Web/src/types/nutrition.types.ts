// Kiểu dữ liệu của GET /api/nutrition-targets/recommendation (F5, JSON camelCase).
// Đối chiếu với SmartMacro.Api/DTOs/MacroRecommendationDTOs.cs.

export type MacroRecommendationStatus = "ok" | "insufficient_data";

export type EnergyGoalSource = "daily_target" | "tdee_rule";

export interface MacroRecommendationResponseDto {
  status: MacroRecommendationStatus;
  /** Hướng dẫn khi chưa đủ dữ liệu; null khi status = ok. */
  message: string | null;
  energyGoalKcal: number | null;
  energyGoalSource: EnergyGoalSource | null;
  weightKg: number | null;
  activityLevel: string | null;
  goalType: string | null;
  proteinGPerKg: number | null;
  proteinCapped: boolean;
  proteinG: number | null;
  fatG: number | null;
  carbsG: number | null;
  proteinPercent: number | null;
  fatPercent: number | null;
  carbsPercent: number | null;
  notes: string[];
  warnings: string[];
  disclaimer: string;
  sources: string[];
}
