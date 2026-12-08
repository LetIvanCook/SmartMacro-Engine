import { AlertTriangle, Info } from "lucide-react";
import type { MacroRecommendationResponseDto } from "../../types/nutrition.types";

interface MacroRecommendationCardProps {
  recommendation: MacroRecommendationResponseDto;
}

function formatNumber(value: number | null, digits = 0): string {
  if (value == null || !Number.isFinite(value)) return "—";
  return value.toLocaleString("vi-VN", { maximumFractionDigits: digits });
}

/** Dòng nguồn của E, dùng energyGoalSource do máy chủ trả. */
function describeEnergySource(rec: MacroRecommendationResponseDto): string | null {
  if (rec.energyGoalKcal == null) return null;
  const kcal = `${formatNumber(Math.round(rec.energyGoalKcal))} kcal`;
  if (rec.energyGoalSource === "daily_target") {
    return `Chia theo mục tiêu năng lượng bạn đã đặt hôm nay (${kcal})`;
  }
  return `Dựa trên mục tiêu năng lượng tính từ TDEE (${kcal})`;
}

function MacroStat({ label, grams, percent }: { label: string; grams: number | null; percent: number | null }) {
  return (
    <div className="rounded-lg border border-slate-800 bg-slate-950/60 p-2.5">
      <p className="text-[11px] uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-0.5 text-base font-bold text-slate-100">{formatNumber(grams)} g</p>
      <p className="text-[11px] text-slate-500">{formatNumber(percent, 1)}% năng lượng</p>
    </div>
  );
}

/**
 * Thẻ đề xuất macro (F5). Mọi con số lấy nguyên từ GET /api/nutrition-targets/recommendation;
 * frontend không tính lại. Chỉ hiển thị, không lưu gì.
 */
export function MacroRecommendationCard({ recommendation: rec }: MacroRecommendationCardProps) {
  if (rec.status !== "ok") {
    return (
      <div
        className="flex items-start gap-2 rounded-lg border border-slate-700 bg-slate-950/60 p-3 text-xs text-slate-300"
        data-testid="macro-recommendation-insufficient"
      >
        <Info className="mt-0.5 h-4 w-4 shrink-0 text-slate-400" aria-hidden="true" />
        <span>{rec.message ?? "Chưa đủ dữ liệu để đề xuất macro."}</span>
      </div>
    );
  }

  return (
    <div className="space-y-2" data-testid="macro-recommendation">
      <p className="text-xs text-slate-300">{describeEnergySource(rec)}</p>
      <div className="grid grid-cols-3 gap-2">
        <MacroStat label="Protein" grams={rec.proteinG} percent={rec.proteinPercent} />
        <MacroStat label="Chất béo" grams={rec.fatG} percent={rec.fatPercent} />
        <MacroStat label="Tinh bột" grams={rec.carbsG} percent={rec.carbsPercent} />
      </div>
      {rec.notes.map((note) => (
        <p key={note} className="text-[11px] leading-snug text-slate-400">
          {note}
        </p>
      ))}
      {rec.warnings.map((warning) => (
        <p key={warning} className="flex items-start gap-1.5 text-[11px] leading-snug text-amber-300/90" role="alert">
          <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
          <span>{warning}</span>
        </p>
      ))}
      <p className="text-[11px] leading-snug text-slate-500">{rec.disclaimer}</p>
    </div>
  );
}
