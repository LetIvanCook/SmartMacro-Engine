import { useEffect, useState } from "react";
import { Dumbbell } from "lucide-react";
import { workoutApi, type TodayWorkoutResult } from "../../api/workout.api";
import type { BodyMetricResponseDto } from "../../types/workout.types";
import { Button } from "../ui/button";
import { BodyMetricForm } from "./BodyMetricForm";
import { WorkoutSuggestionResult } from "./WorkoutSuggestionResult";

type PanelState = TodayWorkoutResult | { kind: "loading" };

export function WorkoutSuggestionPanel() {
  const [state, setState] = useState<PanelState>({ kind: "loading" });
  const [reloadCount, setReloadCount] = useState<number>(0);
  const [isRefreshing, setIsRefreshing] = useState<boolean>(false);
  const [isFormOpen, setIsFormOpen] = useState<boolean>(false);
  const [savedMessage, setSavedMessage] = useState<string | null>(null);

  // Tải lần đầu và mỗi lần reloadCount tăng; kết quả của lần tải cũ bị bỏ qua.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      let next: PanelState;
      try {
        next = await workoutApi.loadTodayWorkout();
      } catch {
        next = { kind: "unavailable" };
      }
      if (!ignore) {
        setState(next);
        setIsRefreshing(false);
      }
    })();

    return () => {
      ignore = true;
    };
  }, [reloadCount]);

  const reload = () => {
    setIsRefreshing(true);
    setReloadCount((count) => count + 1);
  };

  const handleRecalculate = () => {
    setSavedMessage(null);
    reload();
  };

  const handleSaved = (metric: BodyMetricResponseDto) => {
    setIsFormOpen(false);
    setSavedMessage(`Đã lưu số đo ngày ${metric.recordedDate}.`);
    reload();
  };

  return (
    <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-6 space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
        <div>
          <h2 className="text-lg font-bold text-white flex items-center gap-2">
            <Dumbbell className="h-5 w-5 text-emerald-400" />
            <span>Gợi Ý Bài Tập Hôm Nay</span>
          </h2>
          <p className="text-xs text-slate-400">
            Ước tính từ số đo cơ thể, mục tiêu năng lượng và nhật ký bữa ăn
            {state.kind === "ok" ? ` ngày ${state.suggestion.date}` : ""}.
          </p>
        </div>

        {state.kind === "ok" && (
          <div className="flex gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setIsFormOpen((open) => !open)}
            >
              {isFormOpen ? "Đóng form số đo" : "Cập nhật số đo"}
            </Button>
            <Button
              type="button"
              variant="secondary"
              size="sm"
              onClick={handleRecalculate}
              disabled={isRefreshing}
            >
              {isRefreshing ? "Đang tính..." : "Tính lại"}
            </Button>
          </div>
        )}
      </div>

      {savedMessage && (
        <p
          role="status"
          className="p-3 rounded-xl border border-emerald-700/60 bg-emerald-950/50 text-sm text-emerald-200"
        >
          {savedMessage}
        </p>
      )}

      {state.kind === "loading" && (
        <p className="text-sm text-slate-400">Đang tải gợi ý bài tập...</p>
      )}

      {state.kind === "unavailable" && (
        <div
          role="alert"
          className="p-3.5 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200 flex items-center justify-between gap-3"
        >
          <span>Không tải được gợi ý bài tập.</span>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={handleRecalculate}
            disabled={isRefreshing}
          >
            {isRefreshing ? "Đang tải..." : "Thử lại"}
          </Button>
        </div>
      )}

      {state.kind === "no_body_metric" && (
        <>
          <p className="text-sm text-slate-300">
            Chưa có số đo cơ thể. Hãy nhập cân nặng và chiều cao để nhận gợi ý.
          </p>
          <BodyMetricForm onSaved={handleSaved} />
        </>
      )}

      {state.kind === "ok" && (
        <>
          {isFormOpen && <BodyMetricForm onSaved={handleSaved} />}
          <WorkoutSuggestionResult suggestion={state.suggestion} />
        </>
      )}
    </div>
  );
}
