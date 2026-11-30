import { useState } from "react";
import { Check, Pencil, Trash2, UtensilsCrossed, X } from "lucide-react";
import {
  MEAL_SLOTS,
  type MealLogItemResponseDto,
  type MealSlot,
  type MealSlotGroupDto,
  type UpdateMealLogRequestDto,
} from "../../types/mealLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";

interface MealSlotListProps {
  meals: MealSlotGroupDto[];
  isMutating: boolean;
  onUpdateItem: (logId: number, payload: UpdateMealLogRequestDto) => Promise<void>;
  onDeleteItem: (logId: number) => Promise<void>;
  onDeleteSlot: (mealSlot: MealSlot) => Promise<void>;
}

const SLOT_LABELS: Record<MealSlot, string> = {
  Breakfast: "Bữa sáng",
  Lunch: "Bữa trưa",
  Dinner: "Bữa tối",
  Snack: "Bữa phụ",
};

export function MealSlotList({
  meals,
  isMutating,
  onUpdateItem,
  onDeleteItem,
  onDeleteSlot,
}: MealSlotListProps) {
  const [editingLogId, setEditingLogId] = useState<number | null>(null);
  const [editGrams, setEditGrams] = useState<string>("");
  const [editSlot, setEditSlot] = useState<MealSlot>("Breakfast");
  const [editNote, setEditNote] = useState<string>("");

  const startEdit = (item: MealLogItemResponseDto) => {
    setEditingLogId(item.logId);
    setEditGrams(String(item.consumedGrams));
    setEditSlot(item.mealSlot);
    setEditNote(item.note ?? "");
  };

  const cancelEdit = () => {
    setEditingLogId(null);
  };

  const saveEdit = async (logId: number) => {
    const gramsNum = Number(editGrams);
    if (!Number.isFinite(gramsNum) || gramsNum <= 0) return;

    await onUpdateItem(logId, {
      consumedGrams: gramsNum,
      mealSlot: editSlot,
      note: editNote.trim() ? editNote.trim() : null,
    });
    setEditingLogId(null);
  };

  return (
    <div className="space-y-4">
      {meals.map((group) => (
        <div
          key={group.mealSlot}
          className="bg-slate-900/80 border border-slate-800 rounded-2xl p-5 space-y-3"
        >
          <div className="flex flex-wrap items-center justify-between gap-2 pb-2 border-b border-slate-800">
            <div className="flex items-center gap-2">
              <UtensilsCrossed className="h-4 w-4 text-emerald-400" />
              <h4 className="font-bold text-white text-sm">
                {SLOT_LABELS[group.mealSlot] ?? group.mealSlot}
              </h4>
              <span className="text-xs text-slate-400">
                ({group.items.length} món)
              </span>
            </div>

            <div className="flex flex-wrap items-center gap-3 text-xs">
              <span className="text-sky-400 font-semibold">
                {group.totalKcal} kcal
              </span>
              <span className="text-rose-400">P: {group.totalProteinG}g</span>
              <span className="text-amber-400">C: {group.totalCarbsG}g</span>
              <span className="text-emerald-400">F: {group.totalFatG}g</span>

              {group.items.length > 0 && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={isMutating}
                  onClick={() => void onDeleteSlot(group.mealSlot)}
                  className="h-7 px-2 text-xs border-slate-700 text-slate-300 hover:text-red-400 hover:border-red-500/50"
                >
                  <Trash2 className="h-3.5 w-3.5 mr-1" />
                  Xóa cả bữa
                </Button>
              )}
            </div>
          </div>

          {group.items.length === 0 ? (
            <p className="text-xs text-slate-500 italic py-1">
              Chưa có món ăn nào cho bữa này.
            </p>
          ) : (
            <ul className="divide-y divide-slate-800/70">
              {group.items.map((item) => {
                const isEditing = editingLogId === item.logId;

                return (
                  <li key={item.logId} className="py-3 first:pt-1 last:pb-0">
                    {isEditing ? (
                      <div className="space-y-2.5 bg-slate-950/90 p-3 rounded-xl border border-emerald-600/40">
                        <div className="text-xs font-semibold text-white">
                          Chỉnh sửa: {item.foodName}
                        </div>
                        <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
                          <select
                            value={editSlot}
                            onChange={(e) => setEditSlot(e.target.value as MealSlot)}
                            className="h-9 rounded-md border border-slate-700 bg-slate-900 px-2.5 text-xs text-slate-100"
                          >
                            {MEAL_SLOTS.map((slot) => (
                              <option key={slot.value} value={slot.value}>
                                {slot.label}
                              </option>
                            ))}
                          </select>
                          <Input
                            type="number"
                            min="1"
                            max="5000"
                            step="1"
                            value={editGrams}
                            onChange={(e) => setEditGrams(e.target.value)}
                            className="h-9 text-xs"
                            placeholder="Gram"
                          />
                          <Input
                            type="text"
                            maxLength={200}
                            value={editNote}
                            onChange={(e) => setEditNote(e.target.value)}
                            className="h-9 text-xs"
                            placeholder="Ghi chú"
                          />
                        </div>
                        <div className="flex justify-end gap-2">
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={cancelEdit}
                            className="h-8 text-xs"
                          >
                            <X className="h-3.5 w-3.5 mr-1" />
                            Hủy
                          </Button>
                          <Button
                            type="button"
                            size="sm"
                            disabled={isMutating}
                            onClick={() => void saveEdit(item.logId)}
                            className="h-8 text-xs"
                          >
                            <Check className="h-3.5 w-3.5 mr-1" />
                            Lưu
                          </Button>
                        </div>
                      </div>
                    ) : (
                      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                        <div>
                          <div className="flex items-center gap-2">
                            <span className="font-medium text-sm text-slate-100">
                              {item.foodName}
                            </span>
                            <span className="text-xs px-2 py-0.5 rounded-full bg-slate-800 text-emerald-300 font-semibold">
                              {item.consumedGrams} g
                            </span>
                          </div>
                          {item.note && (
                            <p className="text-xs text-slate-400 mt-0.5">
                              Ghi chú: {item.note}
                            </p>
                          )}
                        </div>

                        <div className="flex items-center justify-between sm:justify-end gap-3">
                          <div className="flex items-center gap-2.5 text-xs">
                            <span className="text-sky-400 font-semibold">
                              {item.kcal} kcal
                            </span>
                            <span className="text-rose-400">P:{item.proteinG}g</span>
                            <span className="text-amber-400">C:{item.carbsG}g</span>
                            <span className="text-emerald-400">F:{item.fatG}g</span>
                          </div>

                          <div className="flex items-center gap-1">
                            <button
                              type="button"
                              onClick={() => startEdit(item)}
                              disabled={isMutating}
                              aria-label={`Sửa ${item.foodName}`}
                              className="p-1.5 rounded-lg text-slate-400 hover:text-emerald-400 hover:bg-slate-800 cursor-pointer"
                            >
                              <Pencil className="h-3.5 w-3.5" />
                            </button>
                            <button
                              type="button"
                              onClick={() => void onDeleteItem(item.logId)}
                              disabled={isMutating}
                              aria-label={`Xóa ${item.foodName}`}
                              className="p-1.5 rounded-lg text-slate-400 hover:text-red-400 hover:bg-slate-800 cursor-pointer"
                            >
                              <Trash2 className="h-3.5 w-3.5" />
                            </button>
                          </div>
                        </div>
                      </div>
                    )}
                  </li>
                );
              })}
            </ul>
          )}
        </div>
      ))}
    </div>
  );
}
