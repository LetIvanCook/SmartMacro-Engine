import { AlertTriangle, ArrowRight, CheckCircle2 } from "lucide-react";
import type { InitialBodyMetricResult } from "../../api/onboarding.api";
import type { WorkoutSuggestionResponseDto } from "../../types/workout.types";
import type { MacroRecommendationResponseDto } from "../../types/nutrition.types";
import { MacroRecommendationCard } from "../nutrition/MacroRecommendationCard";
import { Button } from "../ui/button";

interface OnboardingSummaryProps {
  fullName: string;
  bodyMetric: InitialBodyMetricResult;
  /** null khi không lưu được số đo hoặc không tải được gợi ý: chỉ hiện phần tài khoản. */
  suggestion: WorkoutSuggestionResponseDto | null;
  /** Đề xuất macro (F5); null khi không tải được: bỏ qua phần này. */
  recommendation: MacroRecommendationResponseDto | null;
  onContinue: () => void;
}

function formatKcal(value: number | null): string {
  if (value == null || !Number.isFinite(value)) return "—";
  return `${Math.round(value).toLocaleString("vi-VN")} kcal`;
}

function formatPal(value: number | null): string {
  if (value == null || !Number.isFinite(value)) return "—";
  return value.toLocaleString("vi-VN", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function Stat({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="rounded-lg border border-slate-800 bg-slate-950/60 p-3">
      <p className="text-[11px] uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-0.5 text-base font-bold text-slate-100">{value}</p>
      {hint && <p className="mt-0.5 text-[11px] text-slate-500">{hint}</p>}
    </div>
  );
}

/**
 * Màn hình sau khi tạo tài khoản. Mọi con số lấy nguyên từ GET /api/workout-suggestions/today
 * (máy chủ tính BMR Mifflin-St Jeor, PAL, TDEE); frontend không tính lại.
 */
export function OnboardingSummary({
  fullName,
  bodyMetric,
  suggestion,
  recommendation,
  onContinue,
}: OnboardingSummaryProps) {
  return (
    <div className="space-y-4" data-testid="onboarding-summary">
      <div className="flex items-start gap-3">
        <CheckCircle2 className="mt-0.5 h-6 w-6 shrink-0 text-emerald-400" aria-hidden="true" />
        <div>
          <h2 className="text-lg font-semibold text-slate-100">Tài khoản đã được tạo</h2>
          <p className="text-sm text-slate-400">Chào {fullName}, hồ sơ ban đầu của bạn đã sẵn sàng.</p>
        </div>
      </div>

      {bodyMetric.saved ? (
        <p className="text-xs text-slate-400">
          Đã lưu số đo ngày {bodyMetric.metric.recordedDate}: {bodyMetric.metric.weightKg} kg
          {bodyMetric.metric.heightCm != null && `, ${bodyMetric.metric.heightCm} cm`}.
          {bodyMetric.retriedWithYesterday &&
            " (Máy chủ chưa sang ngày mới theo giờ Việt Nam nên số đo được ghi cho ngày hôm trước.)"}
        </p>
      ) : (
        <div
          className="flex items-start gap-2 rounded-lg border border-amber-700/50 bg-amber-950/40 p-3 text-xs text-amber-200"
          role="alert"
        >
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-400" aria-hidden="true" />
          <span>
            Chưa lưu được cân nặng và chiều cao. Tài khoản vẫn đã được tạo; hãy nhập lại số đo ở mục
            "Gợi ý tập luyện" trên dashboard.
          </span>
        </div>
      )}

      {suggestion && (
        <div className="space-y-2.5">
          <div className="grid grid-cols-2 gap-2.5">
            <Stat label="BMR" value={formatKcal(suggestion.bmrKcal)} hint="Năng lượng lúc nghỉ" />
            <Stat label="Hệ số vận động" value={formatPal(suggestion.pal)} hint="PAL" />
            <Stat label="TDEE" value={formatKcal(suggestion.tdeeKcal)} hint="Tiêu hao mỗi ngày" />
            <Stat
              label="Mục tiêu hôm nay"
              value={formatKcal(suggestion.energyGoalKcal)}
              hint={suggestion.energyGoalSource === "daily_target" ? "Theo mục tiêu đã đặt" : "Tính từ TDEE theo mục tiêu"}
            />
          </div>
          {suggestion.status === "not_applicable" && suggestion.notApplicableReason && (
            <p className="text-xs text-amber-300/90">{suggestion.notApplicableReason}</p>
          )}
          <p className="text-[11px] leading-snug text-slate-500">{suggestion.disclaimer}</p>
        </div>
      )}

      {recommendation && (
        <div className="space-y-2 rounded-xl border border-slate-800 bg-slate-950/40 p-3">
          <h3 className="text-sm font-semibold text-slate-100">Đề xuất macro mỗi ngày</h3>
          <MacroRecommendationCard recommendation={recommendation} />
          {recommendation.status === "ok" && (
            <p className="text-[11px] leading-snug text-slate-500">
              Đây chỉ là gợi ý. Bạn có thể dùng nút "Dùng đề xuất" trong form mục tiêu ngày trên trang chính.
            </p>
          )}
        </div>
      )}

      <Button type="button" className="w-full font-semibold" size="lg" onClick={onContinue}>
        Vào trang chính
        <ArrowRight className="ml-2 h-4 w-4" aria-hidden="true" />
      </Button>
    </div>
  );
}
