import { useState } from "react";
import { Sparkles } from "lucide-react";
import { nutritionApi } from "../../api/nutrition.api";
import type { MacroRecommendationResponseDto } from "../../types/nutrition.types";
import { MacroRecommendationCard } from "../nutrition/MacroRecommendationCard";
import { Button } from "../ui/button";

export interface RecommendedTargetValues {
  targetKcal: number;
  targetProteinG: number;
  targetCarbsG: number;
  targetFatG: number;
}

interface UseRecommendationButtonProps {
  /** Điền sẵn vào form mục tiêu ngày. Người dùng vẫn phải tự bấm lưu. */
  onApply: (values: RecommendedTargetValues) => void;
}

type ButtonState =
  | { kind: "idle" }
  | { kind: "loading" }
  | { kind: "loaded"; recommendation: MacroRecommendationResponseDto; applied: boolean }
  | { kind: "error" };

/**
 * Nút "Dùng đề xuất" (F5): tải GET /api/nutrition-targets/recommendation và, nếu đủ dữ liệu,
 * điền kcal/protein/tinh bột/chất béo vào form mục tiêu ngày. Không lưu gì.
 */
export function UseRecommendationButton({ onApply }: UseRecommendationButtonProps) {
  const [state, setState] = useState<ButtonState>({ kind: "idle" });

  const handleClick = async () => {
    setState({ kind: "loading" });
    try {
      const rec = await nutritionApi.getRecommendation();
      const canApply =
        rec.status === "ok" &&
        rec.energyGoalKcal != null &&
        rec.proteinG != null &&
        rec.carbsG != null &&
        rec.fatG != null;
      if (canApply) {
        onApply({
          targetKcal: Math.round(rec.energyGoalKcal!),
          targetProteinG: rec.proteinG!,
          targetCarbsG: rec.carbsG!,
          targetFatG: rec.fatG!,
        });
      }
      setState({ kind: "loaded", recommendation: rec, applied: canApply });
    } catch {
      setState({ kind: "error" });
    }
  };

  return (
    <div className="space-y-2" data-testid="use-recommendation">
      <Button
        type="button"
        variant="outline"
        onClick={() => void handleClick()}
        disabled={state.kind === "loading"}
      >
        <Sparkles className="mr-2 h-4 w-4" aria-hidden="true" />
        {state.kind === "loading" ? "Đang tải đề xuất..." : "Dùng đề xuất"}
      </Button>

      {state.kind === "error" && (
        <p className="text-xs text-red-300" role="alert">
          Không tải được đề xuất. Bạn vẫn có thể tự nhập mục tiêu.
        </p>
      )}

      {state.kind === "loaded" && (
        <div className="rounded-xl border border-slate-800 bg-slate-950/40 p-3 space-y-2">
          {state.applied && (
            <p className="text-xs font-medium text-emerald-300">
              Đã điền sẵn đề xuất vào form. Kiểm tra lại rồi bấm lưu để áp dụng.
            </p>
          )}
          <MacroRecommendationCard recommendation={state.recommendation} />
        </div>
      )}
    </div>
  );
}
