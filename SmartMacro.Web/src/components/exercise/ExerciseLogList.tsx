import { Trash2 } from "lucide-react";
import type { ExerciseLogItemResponseDto } from "../../types/exerciseLog.types";
import { Button } from "../ui/button";
import { formatKcal } from "./exerciseFormRules";

interface ExerciseLogListProps {
  items: ExerciseLogItemResponseDto[];
  onDelete: (item: ExerciseLogItemResponseDto) => void;
  disabled: boolean;
}

function formatSets(item: ExerciseLogItemResponseDto): string {
  return item.sets.map((set) => `${set.reps}×${set.weightKg > 0 ? `${set.weightKg} kg` : "bodyweight"}`).join(", ");
}

/** Danh sách bài đã ghi trong ngày, mỗi bài có nút xóa. kcal là snapshot lúc ghi. */
export function ExerciseLogList({ items, onDelete, disabled }: ExerciseLogListProps) {
  if (items.length === 0) {
    return <p className="text-xs text-slate-500">Chưa ghi bài tập nào hôm nay.</p>;
  }

  return (
    <ul className="space-y-2 text-sm text-slate-300" aria-label="Bài tập đã ghi hôm nay">
      {items.map((item) => (
        <li
          key={item.exerciseLogId}
          className="flex items-start justify-between gap-2 py-2 border-b border-slate-800/80"
          data-testid="exercise-log-item"
        >
          <div className="min-w-0 space-y-0.5">
            <p className="font-medium text-slate-100 break-words">
              <span
                className={`mr-2 rounded px-1.5 py-0.5 text-[10px] uppercase ${
                  item.exerciseType === "cardio" ? "bg-sky-900/60 text-sky-200" : "bg-violet-900/60 text-violet-200"
                }`}
              >
                {item.exerciseType === "cardio" ? "Cardio" : "Strength"}
              </span>
              {item.exerciseName}
            </p>
            {item.sets.length > 0 && (
              <p className="text-xs text-slate-400">
                {item.sets.length} set: {formatSets(item)}
              </p>
            )}
            <p className="text-xs text-slate-400">
              {item.durationMinutes !== null && <>{item.durationMinutes} phút · </>}
              {item.estimatedKcal !== null ? (
                <span className="text-orange-300">~{formatKcal(item.estimatedKcal)} kcal ước tính</span>
              ) : (
                <span className="text-slate-500">{item.kcalNote}</span>
              )}
            </p>
          </div>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            aria-label={`Xóa bài ${item.exerciseName}`}
            title={`Xóa bài ${item.exerciseName}`}
            onClick={() => onDelete(item)}
            disabled={disabled}
          >
            <Trash2 className="h-4 w-4 text-red-400" />
          </Button>
        </li>
      ))}
    </ul>
  );
}
