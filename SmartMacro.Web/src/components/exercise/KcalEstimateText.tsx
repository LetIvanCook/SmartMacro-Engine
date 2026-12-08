import type { KcalEstimateState } from "./useKcalEstimate";
import { formatKcal } from "./exerciseFormRules";

/** Dòng hiển thị kcal ước tính trước khi lưu (lấy từ máy chủ, frontend không tự tính). */
export function KcalEstimateText({ state }: { state: KcalEstimateState }) {
  if (state.kind === "idle") {
    return <p className="text-xs text-slate-500">Chọn hoạt động và nhập số phút (1–600) để xem kcal ước tính.</p>;
  }
  if (state.kind === "loading") {
    return <p className="text-xs text-slate-400">Đang ước tính kcal...</p>;
  }
  if (state.kind === "error") {
    return <p className="text-xs text-red-300">{state.message}</p>;
  }

  const { data } = state;
  if (data.estimatedKcal === null) {
    return <p className="text-xs text-amber-300">{data.kcalNote}</p>;
  }

  return (
    <p className="text-sm text-slate-300" data-testid="kcal-estimate">
      Ước tính khoảng <span className="font-bold text-orange-300">{formatKcal(data.estimatedKcal)} kcal</span>
      <span className="text-xs text-slate-500">
        {" "}
        (MET {data.met}, cân nặng {data.bodyWeightKg} kg)
      </span>
    </p>
  );
}
