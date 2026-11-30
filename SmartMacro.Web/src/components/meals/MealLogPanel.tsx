import { useCallback, useEffect, useState } from "react";
import axios from "axios";
import { Calendar, CheckCircle2, ChevronLeft, ChevronRight } from "lucide-react";
import { mealLogApi } from "../../api/mealLog.api";
import type {
  CreateMealLogRequestDto,
  DailyMacroSummaryResponseDto,
  DailyMealLogsResponseDto,
  MealSlot,
  UpdateMealLogRequestDto,
} from "../../types/mealLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";
import { AddMealItemForm } from "./AddMealItemForm";
import { MacroProgressBars } from "./MacroProgressBars";
import { MealSlotList } from "./MealSlotList";

function getLocalDateString(offsetDays = 0): string {
  const d = new Date();
  d.setDate(d.getDate() + offsetDays);
  const year = d.getFullYear();
  const month = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function shiftDateString(dateStr: string, offsetDays: number): string {
  const [y, m, d] = dateStr.split("-").map(Number);
  const date = new Date(y, m - 1, d + offsetDays);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function extractApiError(err: unknown, fallback: string): string {
  if (axios.isAxiosError(err)) {
    const data = err.response?.data as { detail?: string; message?: string } | undefined;
    if (data?.detail) return data.detail;
    if (data?.message) return data.message;
  }
  return fallback;
}

export function MealLogPanel() {
  const [selectedDate, setSelectedDate] = useState<string>(() => getLocalDateString(0));
  const [dailyLogs, setDailyLogs] = useState<DailyMealLogsResponseDto | null>(null);
  const [summary, setSummary] = useState<DailyMacroSummaryResponseDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isMutating, setIsMutating] = useState<boolean>(false);
  const [feedback, setFeedback] = useState<{
    type: "success" | "error";
    text: string;
  } | null>(null);

  const loadData = useCallback(async (date: string) => {
    try {
      const [logsRes, summaryRes] = await Promise.all([
        mealLogApi.getDailyMealLogs(date),
        mealLogApi.getDailySummary(date),
      ]);
      setDailyLogs(logsRes);
      setSummary(summaryRes);
    } catch (err) {
      setFeedback({
        type: "error",
        text: extractApiError(
          err,
          "Không thể tải nhật ký bữa ăn. Vui lòng kiểm tra kết nối Backend API."
        ),
      });
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    let ignore = false;
    void (async () => {
      try {
        const [logsRes, summaryRes] = await Promise.all([
          mealLogApi.getDailyMealLogs(selectedDate),
          mealLogApi.getDailySummary(selectedDate),
        ]);
        if (ignore) return;
        setDailyLogs(logsRes);
        setSummary(summaryRes);
      } catch (err) {
        if (!ignore) {
          setFeedback({
            type: "error",
            text: extractApiError(
              err,
              "Không thể tải nhật ký bữa ăn. Vui lòng kiểm tra kết nối Backend API."
            ),
          });
        }
      } finally {
        if (!ignore) {
          setIsLoading(false);
        }
      }
    })();

    return () => {
      ignore = true;
    };
  }, [selectedDate]);

  const handleAddItem = async (payload: CreateMealLogRequestDto) => {
    setIsMutating(true);
    setFeedback(null);
    try {
      const created = await mealLogApi.createMealLog(payload);
      await loadData(selectedDate);
      setFeedback({
        type: "success",
        text: `Đã ghi ${created.consumedGrams}g ${created.foodName} (${created.kcal} kcal) vào nhật ký.`,
      });
    } catch (err) {
      setFeedback({
        type: "error",
        text: extractApiError(
          err,
          "Không thể thêm món ăn. Hãy kiểm tra khối lượng (1–5000g) và ngày ghi."
        ),
      });
    } finally {
      setIsMutating(false);
    }
  };

  const handleUpdateItem = async (
    logId: number,
    payload: UpdateMealLogRequestDto
  ) => {
    setIsMutating(true);
    setFeedback(null);
    try {
      const updated = await mealLogApi.updateMealLog(logId, payload);
      await loadData(selectedDate);
      setFeedback({
        type: "success",
        text: `Đã cập nhật ${updated.foodName} thành ${updated.consumedGrams}g (${updated.kcal} kcal).`,
      });
    } catch (err) {
      setFeedback({
        type: "error",
        text: extractApiError(err, "Không thể cập nhật món ăn."),
      });
    } finally {
      setIsMutating(false);
    }
  };

  const handleDeleteItem = async (logId: number) => {
    setIsMutating(true);
    setFeedback(null);
    try {
      await mealLogApi.deleteMealLog(logId);
      await loadData(selectedDate);
      setFeedback({
        type: "success",
        text: "Đã xóa món ăn khỏi nhật ký.",
      });
    } catch (err) {
      setFeedback({
        type: "error",
        text: extractApiError(err, "Không thể xóa món ăn."),
      });
    } finally {
      setIsMutating(false);
    }
  };

  const handleDeleteSlot = async (mealSlot: MealSlot) => {
    setIsMutating(true);
    setFeedback(null);
    try {
      await mealLogApi.deleteMealSlot(selectedDate, mealSlot);
      await loadData(selectedDate);
      setFeedback({
        type: "success",
        text: `Đã xóa toàn bộ món ăn trong bữa ${mealSlot}.`,
      });
    } catch (err) {
      setFeedback({
        type: "error",
        text: extractApiError(err, "Không thể xóa bữa ăn."),
      });
    } finally {
      setIsMutating(false);
    }
  };

  return (
    <div className="space-y-6">
      {/* Thanh chọn ngày */}
      <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="flex items-center gap-2">
          <Calendar className="h-5 w-5 text-emerald-400" />
          <div>
            <h2 className="text-lg font-bold text-white">Nhật Ký Bữa Ăn</h2>
            <p className="text-xs text-slate-400">
              Ghi nhận các món ăn theo bữa và theo dõi tiến độ macro trong ngày
            </p>
          </div>
        </div>

        <div className="flex items-center gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => setSelectedDate((prev) => shiftDateString(prev, -1))}
            aria-label="Ngày hôm trước"
          >
            <ChevronLeft className="h-4 w-4" />
          </Button>
          <Input
            type="date"
            value={selectedDate}
            onChange={(e) => {
              if (e.target.value) setSelectedDate(e.target.value);
            }}
            className="w-40 h-9 text-sm"
          />
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => setSelectedDate((prev) => shiftDateString(prev, 1))}
            aria-label="Ngày hôm sau"
          >
            <ChevronRight className="h-4 w-4" />
          </Button>
          <Button
            type="button"
            variant="secondary"
            size="sm"
            onClick={() => setSelectedDate(getLocalDateString(0))}
          >
            Hôm nay
          </Button>
        </div>
      </div>

      {/* Thông báo thao tác */}
      {feedback && (
        <div
          className={`p-3.5 rounded-xl border text-sm flex items-center justify-between ${
            feedback.type === "success"
              ? "bg-emerald-950/50 border-emerald-700/60 text-emerald-200"
              : "bg-red-950/50 border-red-700/60 text-red-200"
          }`}
        >
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            <span>{feedback.text}</span>
          </div>
          <button
            type="button"
            onClick={() => setFeedback(null)}
            className="text-xs underline ml-4 opacity-80 hover:opacity-100 cursor-pointer"
          >
            Đóng
          </button>
        </div>
      )}

      {/* Thanh tiến độ macro */}
      <MacroProgressBars summary={summary} />

      {/* Form thêm món + Danh sách món theo bữa */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-1">
          <AddMealItemForm
            selectedDate={selectedDate}
            isSubmitting={isMutating}
            onAddItem={handleAddItem}
          />
        </div>

        <div className="lg:col-span-2">
          {isLoading && !dailyLogs ? (
            <div className="text-center py-12 text-slate-400 text-sm">
              Đang tải nhật ký bữa ăn...
            </div>
          ) : (
            <MealSlotList
              meals={dailyLogs?.meals ?? []}
              isMutating={isMutating}
              onUpdateItem={handleUpdateItem}
              onDeleteItem={handleDeleteItem}
              onDeleteSlot={handleDeleteSlot}
            />
          )}
        </div>
      </div>
    </div>
  );
}
