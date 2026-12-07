import type { DailyMacroSummaryResponseDto } from "../../types/mealLog.types";

interface MacroProgressBarsProps {
  summary: DailyMacroSummaryResponseDto | null;
}

interface MetricCardConfig {
  key: string;
  label: string;
  unit: string;
  consumed: number;
  target: number | null;
  remaining: number | null;
  percent: number | null;
  accentText: string;
  barColor: string;
  borderColor: string;
}

function formatNum(value: number): string {
  return Number.isInteger(value) ? String(value) : value.toFixed(1);
}

export function MacroProgressBars({ summary }: MacroProgressBarsProps) {
  if (!summary) {
    return null;
  }

  const metrics: MetricCardConfig[] = [
    {
      key: "kcal",
      label: "Năng lượng (Calo)",
      unit: "kcal",
      consumed: summary.consumed.kcal,
      target: summary.target?.targetKcal ?? null,
      remaining: summary.remaining?.kcal ?? null,
      percent: summary.progressPercent?.kcal ?? null,
      accentText: "text-sky-400",
      barColor: "bg-sky-500",
      borderColor: "border-sky-500/30",
    },
    {
      key: "protein",
      label: "Đạm (Protein)",
      unit: "g",
      consumed: summary.consumed.proteinG,
      target: summary.target?.targetProteinG ?? null,
      remaining: summary.remaining?.proteinG ?? null,
      percent: summary.progressPercent?.proteinG ?? null,
      accentText: "text-rose-400",
      barColor: "bg-rose-500",
      borderColor: "border-rose-500/30",
    },
    {
      key: "carbs",
      label: "Tinh bột (Carbs)",
      unit: "g",
      consumed: summary.consumed.carbsG,
      target: summary.target?.targetCarbsG ?? null,
      remaining: summary.remaining?.carbsG ?? null,
      percent: summary.progressPercent?.carbsG ?? null,
      accentText: "text-amber-400",
      barColor: "bg-amber-500",
      borderColor: "border-amber-500/30",
    },
    {
      key: "fat",
      label: "Chất béo (Fat)",
      unit: "g",
      consumed: summary.consumed.fatG,
      target: summary.target?.targetFatG ?? null,
      remaining: summary.remaining?.fatG ?? null,
      percent: summary.progressPercent?.fatG ?? null,
      accentText: "text-emerald-400",
      barColor: "bg-emerald-500",
      borderColor: "border-emerald-500/30",
    },
  ];

  return (
    <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-6 space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
        <div>
          <h3 className="text-base font-bold text-white">
            Tiến Độ Dinh Dưỡng Ngày {summary.date}
          </h3>
          <p className="text-xs text-slate-400">
            Đã ghi {summary.totalItems} món ăn{" "}
            {summary.target
              ? "— so sánh trực tiếp với DailyTargets của ngày này"
              : "— chưa có mục tiêu (DailyTarget) cho ngày này"}
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {metrics.map((metric) => {
          const isOver = metric.percent !== null && metric.percent > 105;
          const barWidth =
            metric.percent !== null ? Math.min(Math.max(metric.percent, 0), 100) : 0;

          return (
            <div
              key={metric.key}
              className={`p-4 rounded-xl bg-slate-950/80 border ${metric.borderColor} space-y-2`}
            >
              <div className="flex items-center justify-between">
                <span className="text-xs text-slate-400 uppercase font-medium">
                  {metric.label}
                </span>
                {metric.percent !== null && (
                  <span
                    className={`text-xs font-semibold ${
                      isOver ? "text-red-400" : "text-slate-300"
                    }`}
                  >
                    {metric.percent.toFixed(1)}%
                  </span>
                )}
              </div>

              <div className="flex items-baseline gap-1.5">
                <span className={`text-2xl font-extrabold ${metric.accentText}`}>
                  {formatNum(metric.consumed)}
                </span>
                <span className="text-xs text-slate-400">
                  {metric.target !== null
                    ? `/ ${formatNum(metric.target)} ${metric.unit}`
                    : metric.unit}
                </span>
              </div>

              {metric.target !== null && (
                <>
                  <div className="h-2 w-full rounded-full bg-slate-800 overflow-hidden">
                    <div
                      className={`h-full rounded-full transition-all duration-300 ${
                        isOver ? "bg-red-500" : metric.barColor
                      }`}
                      style={{ width: `${barWidth}%` }}
                    />
                  </div>
                  <p className="text-[11px] text-slate-400">
                    {metric.remaining !== null && metric.remaining >= 0 ? (
                      <>
                        Còn lại:{" "}
                        <strong className="text-slate-200">
                          {formatNum(metric.remaining)} {metric.unit}
                        </strong>
                      </>
                    ) : (
                      <>
                        Vượt mục tiêu:{" "}
                        <strong className="text-red-400">
                          {formatNum(Math.abs(metric.remaining ?? 0))} {metric.unit}
                        </strong>
                      </>
                    )}
                  </p>
                </>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}
