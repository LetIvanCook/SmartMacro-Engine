import { useEffect, useState } from "react";
import { Dumbbell } from "lucide-react";
import { exerciseLogApi } from "../../api/exerciseLog.api";
import type {
  DailyExerciseLogsResponseDto,
  ExerciseActivityResponseDto,
  ExerciseLogItemResponseDto,
} from "../../types/exerciseLog.types";
import { Button } from "../ui/button";
import { CardioForm } from "./CardioForm";
import { ExerciseLogList } from "./ExerciseLogList";
import { StrengthForm } from "./StrengthForm";
import { KCAL_DISCLAIMER, describeError, formatKcal } from "./exerciseFormRules";

type LoadState =
  | { kind: "loading" }
  | { kind: "error" }
  | { kind: "ok"; activities: ExerciseActivityResponseDto[]; daily: DailyExerciseLogsResponseDto };

type Tab = "cardio" | "strength";

/**
 * Thẻ "Bài tập hôm nay" (F3, ADR 0006): ghi bài Cardio và Strength, xem và xóa bài đã ghi trong ngày.
 * Chỉ ghi lại và hiển thị: kcal ước tính không ảnh hưởng gợi ý tập luyện hay mục tiêu năng lượng.
 */
export function ExerciseLogPanel() {
  const [state, setState] = useState<LoadState>({ kind: "loading" });
  const [reloadCount, setReloadCount] = useState<number>(0);
  const [tab, setTab] = useState<Tab>("cardio");
  const [isDeleting, setIsDeleting] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  // Tải danh mục hoạt động và bài hôm nay (theo máy chủ) lần đầu và sau mỗi lần thêm/xóa.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      let next: LoadState;
      try {
        const [activities, daily] = await Promise.all([exerciseLogApi.getActivities(), exerciseLogApi.getDaily()]);
        next = { kind: "ok", activities, daily };
      } catch {
        next = { kind: "error" };
      }
      if (!ignore) setState(next);
    })();

    return () => {
      ignore = true;
    };
  }, [reloadCount]);

  const reload = () => setReloadCount((count) => count + 1);

  const handleDelete = async (item: ExerciseLogItemResponseDto) => {
    setIsDeleting(true);
    setError(null);
    try {
      await exerciseLogApi.deleteLog(item.exerciseLogId);
      reload();
    } catch (err) {
      setError(describeError(err, "Không xóa được bài tập. Vui lòng thử lại."));
    } finally {
      setIsDeleting(false);
    }
  };

  const tabClass = (value: Tab) =>
    `flex-1 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
      tab === value ? "bg-emerald-600 text-white" : "text-slate-300 hover:bg-slate-800"
    }`;

  return (
    <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-6 space-y-5" data-testid="exercise-log-panel">
      <div>
        <h2 className="text-lg font-bold text-white flex items-center gap-2">
          <Dumbbell className="h-5 w-5 text-emerald-400" />
          <span>Bài Tập Hôm Nay</span>
        </h2>
        <p className="text-xs text-amber-300/90">{KCAL_DISCLAIMER}</p>
      </div>

      {state.kind === "loading" && <p className="text-sm text-slate-400">Đang tải nhật ký bài tập...</p>}

      {state.kind === "error" && (
        <div
          role="alert"
          className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200 flex items-center justify-between gap-3"
        >
          <span>Không tải được nhật ký bài tập.</span>
          <Button type="button" variant="outline" size="sm" onClick={reload}>
            Thử lại
          </Button>
        </div>
      )}

      {state.kind === "ok" && (
        <>
          <div role="tablist" aria-label="Loại bài tập" className="flex gap-1 rounded-xl bg-slate-950/60 p-1">
            <button
              type="button"
              role="tab"
              id="exercise-tab-cardio"
              aria-selected={tab === "cardio"}
              aria-controls="exercise-tabpanel"
              className={tabClass("cardio")}
              onClick={() => setTab("cardio")}
            >
              Cardio
            </button>
            <button
              type="button"
              role="tab"
              id="exercise-tab-strength"
              aria-selected={tab === "strength"}
              aria-controls="exercise-tabpanel"
              className={tabClass("strength")}
              onClick={() => setTab("strength")}
            >
              Strength
            </button>
          </div>

          <div role="tabpanel" id="exercise-tabpanel" aria-labelledby={`exercise-tab-${tab}`}>
            {tab === "cardio" ? (
              <CardioForm
                activities={state.activities.filter((a) => a.category === "aerobic")}
                onSaved={reload}
              />
            ) : (
              <StrengthForm
                activities={state.activities.filter((a) => a.category === "strength")}
                onSaved={reload}
              />
            )}
          </div>

          <div className="border-t border-slate-800" />

          <section className="space-y-2" aria-labelledby="exercise-today-heading">
            <div className="flex items-center justify-between gap-2">
              <h3 id="exercise-today-heading" className="text-sm font-semibold text-white">
                Đã ghi ngày {state.daily.date}
              </h3>
              <span className="text-sm text-slate-300">
                Tổng ước tính:{" "}
                <span className="font-bold text-orange-300">{formatKcal(state.daily.totalEstimatedKcal)} kcal</span>
              </span>
            </div>
            <ExerciseLogList items={state.daily.items} onDelete={(item) => void handleDelete(item)} disabled={isDeleting} />
          </section>
        </>
      )}

      {error && (
        <p role="alert" className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200">
          {error}
        </p>
      )}
    </div>
  );
}
