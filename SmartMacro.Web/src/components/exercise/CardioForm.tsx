import { useState, type FormEvent } from "react";
import { exerciseLogApi } from "../../api/exerciseLog.api";
import type { ExerciseActivityResponseDto } from "../../types/exerciseLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";
import { KcalEstimateText } from "./KcalEstimateText";
import {
  MAX_DURATION_MINUTES,
  MIN_DURATION_MINUTES,
  SELECT_CLASS_NAME,
  describeError,
  parseDurationMinutes,
} from "./exerciseFormRules";
import { useKcalEstimate } from "./useKcalEstimate";

interface CardioFormProps {
  /** Chỉ các hoạt động nhóm aerobic. */
  activities: ExerciseActivityResponseDto[];
  onSaved: () => void;
}

/** Ghi một bài Cardio: chọn hoạt động Compendium + số phút, xem kcal ước tính trước khi lưu. */
export function CardioForm({ activities, onSaved }: CardioFormProps) {
  const [compendiumCode, setCompendiumCode] = useState<string>("");
  const [minutesText, setMinutesText] = useState<string>("");
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const durationMinutes = parseDurationMinutes(minutesText);
  const estimate = useKcalEstimate(compendiumCode, durationMinutes);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!compendiumCode) {
      setError("Hãy chọn hoạt động.");
      return;
    }
    if (durationMinutes === null) {
      setError(`Số phút phải là số nguyên từ ${MIN_DURATION_MINUTES} đến ${MAX_DURATION_MINUTES}.`);
      return;
    }

    setIsSaving(true);
    setError(null);
    try {
      await exerciseLogApi.createCardio({ compendiumCode, durationMinutes });
      setMinutesText("");
      onSaved();
    } catch (err) {
      setError(describeError(err, "Không lưu được bài cardio. Vui lòng thử lại."));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <form onSubmit={(e) => void handleSubmit(e)} noValidate className="space-y-3" aria-label="Ghi bài cardio">
      <div>
        <label htmlFor="cardio-activity" className="block text-xs font-medium text-slate-300 mb-1">
          Hoạt động (2024 Adult Compendium)
        </label>
        <select
          id="cardio-activity"
          value={compendiumCode}
          onChange={(e) => setCompendiumCode(e.target.value)}
          disabled={isSaving}
          className={SELECT_CLASS_NAME}
        >
          <option value="">-- Chọn hoạt động --</option>
          {activities.map((activity) => (
            <option key={activity.compendiumCode} value={activity.compendiumCode}>
              {activity.nameVi} (MET {activity.met})
            </option>
          ))}
        </select>
      </div>

      <div>
        <label htmlFor="cardio-minutes" className="block text-xs font-medium text-slate-300 mb-1">
          Số phút ({MIN_DURATION_MINUTES}–{MAX_DURATION_MINUTES})
        </label>
        <Input
          id="cardio-minutes"
          type="text"
          inputMode="numeric"
          placeholder="Ví dụ: 30"
          value={minutesText}
          onChange={(e) => setMinutesText(e.target.value)}
          disabled={isSaving}
        />
      </div>

      <KcalEstimateText state={estimate} />

      <Button type="submit" disabled={isSaving}>
        {isSaving ? "Đang lưu..." : "Lưu bài cardio"}
      </Button>

      {error && (
        <p role="alert" className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200">
          {error}
        </p>
      )}
    </form>
  );
}
