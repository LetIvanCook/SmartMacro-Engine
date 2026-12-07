import { AlertTriangle, Info } from "lucide-react";
import type {
  EnergyGoalSource,
  WorkoutActivitySuggestionDto,
  WorkoutStatus,
  WorkoutSuggestionResponseDto,
} from "../../types/workout.types";

const STATUS_MESSAGES: Record<WorkoutStatus, { text: string; className: string }> = {
  on_target: {
    text: "Lượng đã ăn đang nằm trong ngưỡng đạt của mục tiêu hôm nay.",
    className: "border-emerald-700/60 bg-emerald-950/50 text-emerald-200",
  },
  surplus: {
    text: "Lượng đã ăn đang vượt mục tiêu hôm nay.",
    className: "border-amber-700/60 bg-amber-950/40 text-amber-200",
  },
  below_target: {
    text: "Lượng đã ăn đang thấp hơn mục tiêu hôm nay.",
    className: "border-sky-700/60 bg-sky-950/40 text-sky-200",
  },
  not_applicable: {
    text: "Chưa áp dụng được gợi ý bài tập.",
    className: "border-slate-700 bg-slate-950 text-slate-200",
  },
};

const GOAL_SOURCE_LABELS: Record<EnergyGoalSource, string> = {
  daily_target: "mục tiêu bạn đã đặt",
  tdee_rule: "tính từ TDEE",
};

// Giá trị null (không tính được) hiển thị là "—".
function formatNumber(value: number | null): string {
  if (value == null || !Number.isFinite(value)) return "—";
  return String(Math.round(value * 100) / 100);
}

function formatKcal(value: number | null, prefix = ""): string {
  if (value == null || !Number.isFinite(value)) return "—";
  return `${prefix}${formatNumber(value)} kcal`;
}

function formatGap(value: number | null): string {
  if (value == null || !Number.isFinite(value)) return "—";
  const sign = value > 0 ? "+" : value < 0 ? "−" : "";
  return formatKcal(Math.abs(value), sign);
}

function Metric({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="p-3 rounded-xl bg-slate-950/80 border border-slate-800">
      <p className="text-xs text-slate-400 uppercase">{label}</p>
      <p className="text-lg font-extrabold text-sky-400 mt-1">{value}</p>
      {hint && <p className="text-[11px] text-slate-500">{hint}</p>}
    </div>
  );
}

function ActivityRow({ activity }: { activity: WorkoutActivitySuggestionDto }) {
  return (
    <li className="p-3 rounded-xl bg-slate-950/80 border border-slate-800 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
      <span className="text-sm font-semibold text-slate-100">{activity.activityName}</span>
      {activity.minutes == null ? (
        <span className="text-xs text-slate-400">Gợi ý loại hình tập</span>
      ) : (
        <span className="flex flex-wrap items-center gap-2 text-sm font-semibold text-emerald-400">
          <span>
            {activity.minutes} phút
            {activity.estimatedKcal != null && ` · khoảng ${formatKcal(activity.estimatedKcal)}`}
          </span>
          {activity.cappedAtLimit && (
            <span className="text-xs px-2 py-0.5 rounded-full border border-amber-700/60 bg-amber-950/50 text-amber-200">
              đã chạm trần {activity.minutes} phút
            </span>
          )}
        </span>
      )}
    </li>
  );
}

export function WorkoutSuggestionResult({
  suggestion,
}: {
  suggestion: WorkoutSuggestionResponseDto;
}) {
  const status = STATUS_MESSAGES[suggestion.status];
  const goalSource = suggestion.energyGoalSource
    ? GOAL_SOURCE_LABELS[suggestion.energyGoalSource]
    : undefined;

  return (
    <div className="space-y-4">
      <div className={`p-3.5 rounded-xl border text-sm ${status.className}`}>
        <p className="font-semibold">{status.text}</p>
        {suggestion.notApplicableReason && (
          <p className="mt-1">Lý do: {suggestion.notApplicableReason}</p>
        )}
      </div>

      {suggestion.warnings.length > 0 && (
        <ul className="space-y-2">
          {suggestion.warnings.map((warning) => (
            <li
              key={warning}
              className="p-3.5 rounded-xl border border-amber-500 bg-amber-950/60 text-sm font-semibold text-amber-100 flex gap-2"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" />
              <span>{warning}</span>
            </li>
          ))}
        </ul>
      )}

      <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
        <Metric label="BMR" value={formatKcal(suggestion.bmrKcal)} />
        <Metric label="PAL" value={formatNumber(suggestion.pal)} />
        <Metric label="TDEE" value={formatKcal(suggestion.tdeeKcal)} />
        <Metric
          label="Mục tiêu năng lượng"
          value={formatKcal(suggestion.energyGoalKcal)}
          hint={goalSource}
        />
        <Metric label="Đã ăn" value={formatKcal(suggestion.consumedKcal)} />
        <Metric label="Chênh lệch" value={formatGap(suggestion.gapKcal)} hint="đã ăn − mục tiêu" />
        <Metric label="Ngưỡng đạt" value={formatKcal(suggestion.toleranceKcal, "±")} />
      </div>

      {suggestion.suggestions.length > 0 && (
        <div>
          <h3 className="text-sm font-bold text-white mb-2">Gợi ý bài tập</h3>
          <ul className="space-y-2">
            {suggestion.suggestions.map((activity) => (
              <ActivityRow key={activity.activityCode} activity={activity} />
            ))}
          </ul>
        </div>
      )}

      {suggestion.uncoveredKcal != null && suggestion.uncoveredKcal > 0 && (
        <p className="text-sm text-amber-200">
          Phần chưa bù được bằng tập: <strong>{formatKcal(suggestion.uncoveredKcal)}</strong>.
        </p>
      )}

      {suggestion.notes.length > 0 && (
        <ul className="space-y-1 text-sm text-slate-300">
          {suggestion.notes.map((note) => (
            <li key={note} className="flex gap-2">
              <Info className="h-4 w-4 shrink-0 mt-0.5 text-sky-400" />
              <span>{note}</span>
            </li>
          ))}
        </ul>
      )}

      <p className="text-xs text-slate-400 border-t border-slate-800 pt-3">
        {suggestion.disclaimer}
      </p>

      {suggestion.sources.length > 0 && (
        <details className="text-xs text-slate-500">
          <summary className="cursor-pointer">
            Nguồn tham khảo ({suggestion.sources.length})
          </summary>
          <ul className="list-disc pl-5 mt-2 space-y-1">
            {suggestion.sources.map((source) => (
              <li key={source}>{source}</li>
            ))}
          </ul>
        </details>
      )}
    </div>
  );
}
