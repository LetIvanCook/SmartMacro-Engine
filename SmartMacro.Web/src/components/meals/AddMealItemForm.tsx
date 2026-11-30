import { useEffect, useState } from "react";
import { PlusCircle, Search } from "lucide-react";
import { macroApi } from "../../api/macro.api";
import type { FoodResponseDto } from "../../types/macro.types";
import {
  MEAL_SLOTS,
  type CreateMealLogRequestDto,
  type MealSlot,
} from "../../types/mealLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";

interface AddMealItemFormProps {
  selectedDate: string;
  isSubmitting: boolean;
  onAddItem: (payload: CreateMealLogRequestDto) => Promise<void>;
}

function calcPreview(per100g: number, grams: number): string {
  if (!Number.isFinite(grams) || grams <= 0) return "0";
  return ((per100g * grams) / 100).toFixed(1);
}

export function AddMealItemForm({
  selectedDate,
  isSubmitting,
  onAddItem,
}: AddMealItemFormProps) {
  const [mealSlot, setMealSlot] = useState<MealSlot>("Breakfast");
  const [searchKeyword, setSearchKeyword] = useState<string>("");
  const [foods, setFoods] = useState<FoodResponseDto[]>([]);
  const [isSearching, setIsSearching] = useState<boolean>(false);
  const [selectedFoodId, setSelectedFoodId] = useState<string>("");
  const [consumedGrams, setConsumedGrams] = useState<string>("150");
  const [note, setNote] = useState<string>("");

  useEffect(() => {
    let ignore = false;
    const timer = window.setTimeout(() => {
      void (async () => {
        setIsSearching(true);
        try {
          const result = await macroApi.getFoods(searchKeyword.trim(), 50);
          if (ignore) return;
          setFoods(result.items);
          setSelectedFoodId((prev) => {
            if (prev && result.items.some((f) => String(f.foodId) === prev)) {
              return prev;
            }
            return result.items.length > 0 ? String(result.items[0].foodId) : "";
          });
        } catch {
          if (!ignore) {
            setFoods([]);
          }
        } finally {
          if (!ignore) {
            setIsSearching(false);
          }
        }
      })();
    }, 250);

    return () => {
      ignore = true;
      window.clearTimeout(timer);
    };
  }, [searchKeyword]);

  const selectedFood = foods.find((f) => String(f.foodId) === selectedFoodId) ?? null;
  const gramsNum = Number(consumedGrams);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedFoodId || !Number.isFinite(gramsNum) || gramsNum <= 0) return;

    await onAddItem({
      date: selectedDate,
      mealSlot,
      foodId: Number(selectedFoodId),
      consumedGrams: gramsNum,
      note: note.trim() ? note.trim() : null,
    });

    setNote("");
  };

  return (
    <form
      onSubmit={(e) => void handleSubmit(e)}
      className="bg-slate-900/80 border border-slate-800 rounded-2xl p-5 space-y-4"
    >
      <div className="flex items-center gap-2">
        <PlusCircle className="h-5 w-5 text-emerald-400" />
        <h3 className="text-base font-bold text-white">Thêm Món Vào Nhật Ký</h3>
      </div>

      <div>
        <label className="block text-xs font-medium text-slate-300 mb-1.5">
          Chọn bữa ăn
        </label>
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
          {MEAL_SLOTS.map((slot) => (
            <button
              key={slot.value}
              type="button"
              onClick={() => setMealSlot(slot.value)}
              className={`py-2 px-3 rounded-lg text-xs font-semibold border transition-colors cursor-pointer ${
                mealSlot === slot.value
                  ? "bg-emerald-600 text-white border-emerald-500"
                  : "bg-slate-950 text-slate-300 border-slate-800 hover:border-slate-700"
              }`}
            >
              {slot.label}
            </button>
          ))}
        </div>
      </div>

      <div>
        <label className="block text-xs font-medium text-slate-300 mb-1">
          Tìm thực phẩm (theo tên)
        </label>
        <div className="relative">
          <Search className="h-4 w-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <Input
            type="text"
            placeholder="Ví dụ: Ức gà, Cơm trắng, Trứng..."
            value={searchKeyword}
            onChange={(e) => setSearchKeyword(e.target.value)}
            className="pl-9"
          />
        </div>
      </div>

      <div>
        <label className="block text-xs font-medium text-slate-300 mb-1">
          Chọn món ăn {isSearching ? "(đang tìm...)" : `(${foods.length} kết quả)`}
        </label>
        <select
          value={selectedFoodId}
          onChange={(e) => setSelectedFoodId(e.target.value)}
          required
          className="w-full h-10 rounded-md border border-slate-700 bg-slate-950 px-3 text-sm text-slate-100 focus:outline-none focus:ring-2 focus:ring-emerald-500"
        >
          {foods.length === 0 ? (
            <option value="">
              {isSearching ? "Đang tải danh sách món..." : "Không tìm thấy món phù hợp"}
            </option>
          ) : (
            foods.map((food) => (
              <option key={food.foodId} value={String(food.foodId)}>
                {food.foodName} ({food.kcalPer100g} kcal / 100g)
              </option>
            ))
          )}
        </select>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div>
          <label className="block text-xs font-medium text-slate-300 mb-1">
            Khối lượng (gram, 1–5000)
          </label>
          <Input
            type="number"
            min="1"
            max="5000"
            step="1"
            required
            value={consumedGrams}
            onChange={(e) => setConsumedGrams(e.target.value)}
          />
        </div>

        <div>
          <label className="block text-xs font-medium text-slate-300 mb-1">
            Ghi chú (tùy chọn, tối đa 200 ký tự)
          </label>
          <Input
            type="text"
            maxLength={200}
            placeholder="VD: Áp chảo, ít dầu..."
            value={note}
            onChange={(e) => setNote(e.target.value)}
          />
        </div>
      </div>

      {selectedFood && Number.isFinite(gramsNum) && gramsNum > 0 && (
        <div className="p-3 rounded-xl bg-slate-950 border border-slate-800 text-xs text-slate-300 flex flex-wrap items-center justify-between gap-2">
          <span className="text-slate-400">Ước tính cho {gramsNum}g:</span>
          <div className="flex flex-wrap gap-3 font-semibold">
            <span className="text-sky-400">
              {calcPreview(selectedFood.kcalPer100g, gramsNum)} kcal
            </span>
            <span className="text-rose-400">
              P: {calcPreview(selectedFood.proteinGPer100g, gramsNum)}g
            </span>
            <span className="text-amber-400">
              C: {calcPreview(selectedFood.carbsGPer100g, gramsNum)}g
            </span>
            <span className="text-emerald-400">
              F: {calcPreview(selectedFood.fatGPer100g, gramsNum)}g
            </span>
          </div>
        </div>
      )}

      <Button
        type="submit"
        disabled={isSubmitting || !selectedFoodId}
        className="w-full"
      >
        {isSubmitting ? "Đang lưu..." : "Ghi vào nhật ký bữa ăn"}
      </Button>
    </form>
  );
}
