import { useState, type FormEvent } from "react";
import { Plus, Trash2 } from "lucide-react";
import { exerciseLogApi } from "../../api/exerciseLog.api";
import type { ExerciseActivityResponseDto, ExerciseSetRequestDto } from "../../types/exerciseLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";
import { KcalEstimateText } from "./KcalEstimateText";
import {
  MAX_DURATION_MINUTES,
  MAX_EXERCISE_NAME_LENGTH,
  MAX_REPS,
  MAX_SETS,
  MAX_SET_WEIGHT_KG,
  MIN_DURATION_MINUTES,
  MIN_REPS,
  MIN_SET_WEIGHT_KG,
  SELECT_CLASS_NAME,
  describeError,
  parseDecimal,
  parseDurationMinutes,
  parseInteger,
} from "./exerciseFormRules";
import { STRENGTH_EXERCISE_OPTIONS } from "./strengthExerciseOptions";
import { useKcalEstimate } from "./useKcalEstimate";

interface StrengthFormProps {
  /** Chỉ các hoạt động nhóm strength (dùng để ước tính kcal, tùy chọn). */
  activities: ExerciseActivityResponseDto[];
  onSaved: () => void;
}

interface SetRow {
  id: number;
  reps: string;
  weightKg: string;
}

let nextRowId = 1;
const newRow = (reps = "", weightKg = ""): SetRow => ({ id: nextRowId++, reps, weightKg });

/** Ghi một bài Strength: tên bài + danh sách set; kcal chỉ ước tính khi chọn hoạt động Compendium và số phút. */
export function StrengthForm({ activities, onSaved }: StrengthFormProps) {
  const [exerciseName, setExerciseName] = useState<string>("");
  const [rows, setRows] = useState<SetRow[]>(() => [newRow()]);
  const [withKcal, setWithKcal] = useState<boolean>(false);
  const [compendiumCode, setCompendiumCode] = useState<string>("");
  const [minutesText, setMinutesText] = useState<string>("");
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const durationMinutes = parseDurationMinutes(minutesText);
  const estimate = useKcalEstimate(withKcal ? compendiumCode : "", withKcal ? durationMinutes : null);

  const updateRow = (id: number, field: "reps" | "weightKg", value: string) =>
    setRows((current) => current.map((row) => (row.id === id ? { ...row, [field]: value } : row)));

  const addRow = () =>
    setRows((current) => {
      if (current.length >= MAX_SETS) return current;
      // Set mới chép số của set cuối để nhập nhanh.
      const last = current[current.length - 1];
      return [...current, newRow(last?.reps ?? "", last?.weightKg ?? "")];
    });

  const removeRow = (id: number) =>
    setRows((current) => (current.length <= 1 ? current : current.filter((row) => row.id !== id)));

  const buildSets = (): ExerciseSetRequestDto[] | string => {
    const sets: ExerciseSetRequestDto[] = [];
    for (const [index, row] of rows.entries()) {
      const reps = parseInteger(row.reps);
      if (reps === null || reps < MIN_REPS || reps > MAX_REPS)
        return `Set ${index + 1}: số lần lặp phải là số nguyên từ ${MIN_REPS} đến ${MAX_REPS}.`;
      const weightKg = row.weightKg.trim() === "" ? 0 : parseDecimal(row.weightKg);
      if (weightKg === null || weightKg < MIN_SET_WEIGHT_KG || weightKg > MAX_SET_WEIGHT_KG)
        return `Set ${index + 1}: mức tạ phải từ ${MIN_SET_WEIGHT_KG} đến ${MAX_SET_WEIGHT_KG} kg (0 với bài bodyweight).`;
      sets.push({ reps, weightKg });
    }
    return sets;
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const name = exerciseName.trim();
    if (!name) {
      setError("Hãy nhập tên bài tập.");
      return;
    }
    if (name.length > MAX_EXERCISE_NAME_LENGTH) {
      setError(`Tên bài tập tối đa ${MAX_EXERCISE_NAME_LENGTH} ký tự.`);
      return;
    }
    const sets = buildSets();
    if (typeof sets === "string") {
      setError(sets);
      return;
    }
    if (withKcal && (!compendiumCode || durationMinutes === null)) {
      setError(
        `Để ước tính kcal, hãy chọn hoạt động và nhập số phút từ ${MIN_DURATION_MINUTES} đến ${MAX_DURATION_MINUTES}, hoặc bỏ chọn ước tính kcal.`
      );
      return;
    }

    setIsSaving(true);
    setError(null);
    try {
      await exerciseLogApi.createStrength({
        exerciseName: name,
        sets,
        ...(withKcal && durationMinutes !== null ? { compendiumCode, durationMinutes } : {}),
      });
      setExerciseName("");
      setRows([newRow()]);
      setMinutesText("");
      onSaved();
    } catch (err) {
      setError(describeError(err, "Không lưu được bài sức mạnh. Vui lòng thử lại."));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <form onSubmit={(e) => void handleSubmit(e)} noValidate className="space-y-3" aria-label="Ghi bài sức mạnh">
      <div>
        <label htmlFor="strength-name" className="block text-xs font-medium text-slate-300 mb-1">
          Tên bài tập (chọn gợi ý hoặc tự nhập)
        </label>
        <Input
          id="strength-name"
          type="text"
          list="strength-exercise-options"
          maxLength={MAX_EXERCISE_NAME_LENGTH}
          placeholder="Ví dụ: Squat"
          value={exerciseName}
          onChange={(e) => setExerciseName(e.target.value)}
          disabled={isSaving}
        />
        <datalist id="strength-exercise-options">
          {STRENGTH_EXERCISE_OPTIONS.map((option) => (
            <option key={option} value={option} />
          ))}
        </datalist>
      </div>

      <fieldset className="space-y-2">
        <legend className="text-xs font-medium text-slate-300 mb-1">
          Các set ({rows.length}/{MAX_SETS}) · tạ = 0 với bài bodyweight
        </legend>
        {rows.map((row, index) => (
          <div key={row.id} className="flex items-end gap-2" data-testid="strength-set-row">
            <span className="w-12 shrink-0 pb-2 text-xs text-slate-400">Set {index + 1}</span>
            <div className="flex-1">
              <label htmlFor={`set-reps-${row.id}`} className="block text-[11px] text-slate-400 mb-1">
                Số lần
              </label>
              <Input
                id={`set-reps-${row.id}`}
                type="text"
                inputMode="numeric"
                placeholder="10"
                value={row.reps}
                onChange={(e) => updateRow(row.id, "reps", e.target.value)}
                disabled={isSaving}
              />
            </div>
            <div className="flex-1">
              <label htmlFor={`set-weight-${row.id}`} className="block text-[11px] text-slate-400 mb-1">
                Tạ (kg)
              </label>
              <Input
                id={`set-weight-${row.id}`}
                type="text"
                inputMode="decimal"
                placeholder="0"
                value={row.weightKg}
                onChange={(e) => updateRow(row.id, "weightKg", e.target.value)}
                disabled={isSaving}
              />
            </div>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              aria-label={`Xóa set ${index + 1}`}
              title={`Xóa set ${index + 1}`}
              onClick={() => removeRow(row.id)}
              disabled={isSaving || rows.length <= 1}
            >
              <Trash2 className="h-4 w-4 text-red-400" />
            </Button>
          </div>
        ))}
        <Button
          type="button"
          variant="secondary"
          size="sm"
          onClick={addRow}
          disabled={isSaving || rows.length >= MAX_SETS}
        >
          <Plus className="h-4 w-4" /> Thêm set
        </Button>
      </fieldset>

      <div className="space-y-2 rounded-xl border border-slate-800 p-3">
        <label className="flex items-center gap-2 text-sm text-slate-300">
          <input
            type="checkbox"
            checked={withKcal}
            onChange={(e) => setWithKcal(e.target.checked)}
            disabled={isSaving}
          />
          Ước tính kcal (tùy chọn: chọn hoạt động Compendium và số phút)
        </label>
        {withKcal && (
          <>
            <div>
              <label htmlFor="strength-activity" className="block text-xs font-medium text-slate-300 mb-1">
                Hoạt động (2024 Adult Compendium)
              </label>
              <select
                id="strength-activity"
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
              <label htmlFor="strength-minutes" className="block text-xs font-medium text-slate-300 mb-1">
                Số phút ({MIN_DURATION_MINUTES}–{MAX_DURATION_MINUTES})
              </label>
              <Input
                id="strength-minutes"
                type="text"
                inputMode="numeric"
                placeholder="Ví dụ: 45"
                value={minutesText}
                onChange={(e) => setMinutesText(e.target.value)}
                disabled={isSaving}
              />
            </div>
            <KcalEstimateText state={estimate} />
          </>
        )}
      </div>

      <Button type="submit" disabled={isSaving}>
        {isSaving ? "Đang lưu..." : "Lưu bài sức mạnh"}
      </Button>

      {error && (
        <p role="alert" className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200">
          {error}
        </p>
      )}
    </form>
  );
}
