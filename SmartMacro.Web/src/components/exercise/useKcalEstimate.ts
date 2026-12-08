import { useEffect, useState } from "react";
import { exerciseLogApi } from "../../api/exerciseLog.api";
import type { ExerciseKcalEstimateResponseDto } from "../../types/exerciseLog.types";
import { ESTIMATE_DEBOUNCE_MS, describeError } from "./exerciseFormRules";

export type KcalEstimateState =
  | { kind: "idle" }
  | { kind: "loading" }
  | { kind: "ok"; data: ExerciseKcalEstimateResponseDto }
  | { kind: "error"; message: string };

type Settled =
  | { key: string; kind: "ok"; data: ExerciseKcalEstimateResponseDto }
  | { key: string; kind: "error"; message: string };

/**
 * Gọi GET /api/exercise-logs/estimate sau ESTIMATE_DEBOUNCE_MS (400 ms) kể từ lần đổi cuối.
 * Không gọi khi chưa chọn hoạt động hoặc số phút rỗng/ngoài 1–600 (durationMinutes = null).
 * Kết quả được gắn với khóa "mã|phút", nên kết quả cũ không bao giờ hiện cho lựa chọn mới.
 */
export function useKcalEstimate(compendiumCode: string, durationMinutes: number | null): KcalEstimateState {
  const key = compendiumCode && durationMinutes !== null ? `${compendiumCode}|${durationMinutes}` : null;
  const [settled, setSettled] = useState<Settled | null>(null);

  useEffect(() => {
    if (key === null || durationMinutes === null) return;

    const controller = new AbortController();
    const timer = window.setTimeout(() => {
      void (async () => {
        try {
          const data = await exerciseLogApi.estimate(compendiumCode, durationMinutes, controller.signal);
          if (!controller.signal.aborted) setSettled({ key, kind: "ok", data });
        } catch (err) {
          if (!controller.signal.aborted)
            setSettled({ key, kind: "error", message: describeError(err, "Không ước tính được kcal lúc này.") });
        }
      })();
    }, ESTIMATE_DEBOUNCE_MS);

    return () => {
      window.clearTimeout(timer);
      controller.abort();
    };
  }, [key, compendiumCode, durationMinutes]);

  if (key === null) return { kind: "idle" };
  if (settled === null || settled.key !== key) return { kind: "loading" };
  return settled.kind === "ok" ? { kind: "ok", data: settled.data } : { kind: "error", message: settled.message };
}
