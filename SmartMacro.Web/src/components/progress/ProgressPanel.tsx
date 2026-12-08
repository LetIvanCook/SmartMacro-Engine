import { useEffect, useState } from "react";
import { TrendingUp } from "lucide-react";
import { progressApi } from "../../api/progress.api";
import type {
  ProgressDays,
  ProgressMetric,
  ProgressResponseDto,
} from "../../types/progress.types";
import { Button } from "../ui/button";
import { ProgressChart } from "./ProgressChart";
import { ProgressSummaryCards } from "./ProgressSummaryCards";
import { formatFullDate } from "./progressFormat";

type PanelState =
  | { kind: "loading" }
  | { kind: "error" }
  | { kind: "ok"; data: ProgressResponseDto };

const METRIC_OPTIONS: { value: ProgressMetric; label: string }[] = [
  { value: "calories", label: "Calories" },
  { value: "macros", label: "Macros" },
  { value: "weight", label: "Cân nặng" },
  { value: "water", label: "Nước" },
  { value: "steps", label: "Bước chân" },
  { value: "sleep", label: "Giấc ngủ" },
];

const DAY_OPTIONS: ProgressDays[] = [7, 30, 90];

const NO_MEAL_DATA = "Chưa có nhật ký bữa ăn nào trong khoảng này.";
const DAILY_LOG_HINT = "Nhập ở thẻ Nhật Ký Hằng Ngày trong tab Tổng quan.";

const EMPTY_MESSAGES: Record<ProgressMetric, string> = {
  calories: NO_MEAL_DATA,
  macros: NO_MEAL_DATA,
  weight: "Chưa có số đo cân nặng nào trong khoảng này. Nhập số đo ở tab Tổng quan.",
  water: `Chưa có lần uống nước nào trong khoảng này. ${DAILY_LOG_HINT}`,
  steps: `Chưa có số bước chân nào trong khoảng này. ${DAILY_LOG_HINT}`,
  sleep: `Chưa có giờ ngủ nào trong khoảng này. ${DAILY_LOG_HINT}`,
};

function optionClass(active: boolean): string {
  return `px-3 py-1.5 rounded-lg text-sm font-semibold transition-colors cursor-pointer ${
    active ? "bg-emerald-600 text-white shadow" : "text-slate-400 hover:text-white hover:bg-slate-800/60"
  }`;
}

/** Tab "Tiến trình" (F1). Export mặc định để trang dashboard tải lười bằng React.lazy. */
export default function ProgressPanel() {
  const [metric, setMetric] = useState<ProgressMetric>("calories");
  const [days, setDays] = useState<ProgressDays>(7);
  const [reloadCount, setReloadCount] = useState<number>(0);
  const [state, setState] = useState<PanelState>({ kind: "loading" });

  // Tải lại mỗi khi đổi chỉ số, khoảng ngày hoặc bấm "Thử lại"; kết quả của lần tải cũ bị bỏ qua.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      let next: PanelState;
      try {
        next = { kind: "ok", data: await progressApi.getProgress(metric, days) };
      } catch {
        next = { kind: "error" };
      }
      if (!ignore) setState(next);
    })();

    return () => {
      ignore = true;
    };
  }, [metric, days, reloadCount]);

  const selectMetric = (value: ProgressMetric) => {
    if (value === metric) return;
    setState({ kind: "loading" });
    setMetric(value);
  };

  const selectDays = (value: ProgressDays) => {
    if (value === days) return;
    setState({ kind: "loading" });
    setDays(value);
  };

  const retry = () => {
    setState({ kind: "loading" });
    setReloadCount((count) => count + 1);
  };

  const data = state.kind === "ok" ? state.data : null;
  const hasAnyValue = data?.series.some((s) => s.points.some((p) => p.value !== null)) ?? false;
  const excludesToday = data?.series.some((s) => s.summary.excludesToday) ?? false;
  const hasTargetLine = metric === "calories" || metric === "macros";
  const isManualEntry = metric === "water" || metric === "steps" || metric === "sleep";

  return (
    <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-6 space-y-5">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div>
          <h2 className="text-lg font-bold text-white flex items-center gap-2">
            <TrendingUp className="h-5 w-5 text-emerald-400" />
            <span>Tiến Trình</span>
          </h2>
          <p className="text-xs text-slate-400">
            {data
              ? `Từ ${formatFullDate(data.from)} đến ${formatFullDate(data.to)} (giờ Việt Nam).`
              : "Theo dõi năng lượng, macro, cân nặng, nước, bước chân và giấc ngủ theo ngày."}
          </p>
        </div>

        <div className="flex flex-wrap gap-2">
          <div role="group" aria-label="Chỉ số" className="flex flex-wrap gap-1 bg-slate-950/60 p-1 rounded-xl border border-slate-800">
            {METRIC_OPTIONS.map((option) => (
              <button
                key={option.value}
                type="button"
                aria-pressed={metric === option.value}
                onClick={() => selectMetric(option.value)}
                className={optionClass(metric === option.value)}
              >
                {option.label}
              </button>
            ))}
          </div>
          <div role="group" aria-label="Khoảng thời gian" className="flex gap-1 bg-slate-950/60 p-1 rounded-xl border border-slate-800">
            {DAY_OPTIONS.map((option) => (
              <button
                key={option}
                type="button"
                aria-pressed={days === option}
                onClick={() => selectDays(option)}
                className={optionClass(days === option)}
              >
                {option} ngày
              </button>
            ))}
          </div>
        </div>
      </div>

      {state.kind === "loading" && (
        <p className="text-sm text-slate-400">Đang tải dữ liệu tiến trình...</p>
      )}

      {state.kind === "error" && (
        <div
          role="alert"
          className="p-3.5 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200 flex items-center justify-between gap-3"
        >
          <span>Không tải được dữ liệu tiến trình.</span>
          <Button type="button" variant="outline" size="sm" onClick={retry}>
            Thử lại
          </Button>
        </div>
      )}

      {data && (
        <>
          {!hasAnyValue && (
            <p className="p-3 rounded-xl border border-slate-700 bg-slate-950/60 text-sm text-slate-300">
              {EMPTY_MESSAGES[metric]}
            </p>
          )}

          <ProgressChart metric={data.metric} series={data.series} />

          <p className="text-xs text-slate-400">
            Ngày không có dữ liệu để trống (không tính là 0).
            {hasTargetLine && " Đường nét đứt là mục tiêu của từng ngày."}
            {excludesToday && " Thống kê không tính hôm nay (ngày chưa kết thúc)."}
            {metric === "sleep" && " Giờ ngủ tính cho ngày thức dậy."}
            {isManualEntry && " Đây là dữ liệu nhập tay."}
          </p>

          <ProgressSummaryCards series={data.series} />
        </>
      )}
    </div>
  );
}
