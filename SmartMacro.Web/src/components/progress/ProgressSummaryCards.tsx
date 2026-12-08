import type { ProgressSeriesDto } from "../../types/progress.types";
import { formatHoursMinutes, formatValue, getSeriesMeta } from "./progressFormat";

interface ProgressSummaryCardsProps {
  series: ProgressSeriesDto[];
}

/** Chỉ các series này có khái niệm mục tiêu (DailyTarget); các series khác không hiện "đạt X/Y". */
const SERIES_WITH_TARGET = new Set(["kcal", "protein_g", "carbs_g", "fat_g"]);

export function ProgressSummaryCards({ series }: ProgressSummaryCardsProps) {
  return (
    <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
      {series.map((s) => {
        const meta = getSeriesMeta(s.key);
        const { summary } = s;
        const hasTargetConcept = SERIES_WITH_TARGET.has(s.key);

        return (
          <div
            key={s.key}
            className="bg-slate-950/60 border border-slate-800 rounded-xl p-4 space-y-2"
          >
            <div className="flex items-baseline justify-between gap-2">
              <h3 className={`text-sm font-bold ${meta.textClass}`}>{meta.label}</h3>
              {hasTargetConcept && (
                <span className="text-xs text-slate-400">
                  Mục tiêu hiện tại: {formatValue(s.target, s.unit)}
                </span>
              )}
            </div>

            <dl className="grid grid-cols-2 gap-2 text-sm">
              <div>
                <dt className="text-xs text-slate-400">Trung bình</dt>
                <dd className="font-semibold text-white">
                  {s.key === "sleep_hours"
                    ? formatHoursMinutes(summary.average)
                    : formatValue(summary.average, s.unit)}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-slate-400">Ngày có dữ liệu</dt>
                <dd className="font-semibold text-white">{summary.daysWithData}</dd>
              </div>
              {hasTargetConcept && (
                <div className="col-span-2">
                  <dt className="text-xs text-slate-400">
                    Đạt mục tiêu (sai số ±{summary.tolerancePercent}%)
                  </dt>
                  <dd className="font-semibold text-white">
                    {summary.daysWithinTarget === null
                      ? "Chưa có ngày nào có cả nhật ký và mục tiêu"
                      : `${summary.daysWithinTarget}/${summary.daysWithTarget} ngày`}
                  </dd>
                </div>
              )}
            </dl>
          </div>
        );
      })}
    </div>
  );
}
