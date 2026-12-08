import { useEffect, useState, type FormEvent } from "react";
import axios from "axios";
import { Droplet, Trash2 } from "lucide-react";
import { dailyLogApi } from "../../api/dailyLog.api";
import type { DailyWaterLogsResponseDto } from "../../types/dailyLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";

// Cùng khoảng hợp lệ với backend (WaterLogService): mỗi lần 1–5000 ml. Máy chủ vẫn là nơi quyết định cuối cùng.
const MIN_AMOUNT_ML = 1;
const MAX_AMOUNT_ML = 5000;
const QUICK_AMOUNTS_ML = [250, 500] as const;

type LoadState =
  | { kind: "loading" }
  | { kind: "error" }
  | { kind: "ok"; data: DailyWaterLogsResponseDto };

function describeError(err: unknown, fallback: string): string {
  if (axios.isAxiosError(err) && err.response?.status === 400) {
    const data = err.response.data as { detail?: string } | undefined;
    return data?.detail ?? fallback;
  }
  return fallback;
}

function formatTime(isoUtc: string): string {
  const d = new Date(isoUtc);
  if (Number.isNaN(d.getTime())) return "";
  return d.toLocaleTimeString("vi-VN", { hour: "2-digit", minute: "2-digit" });
}

export function WaterLogSection() {
  const [state, setState] = useState<LoadState>({ kind: "loading" });
  const [reloadCount, setReloadCount] = useState<number>(0);
  const [customAmount, setCustomAmount] = useState<string>("");
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  // Tải danh sách hôm nay (theo máy chủ) lần đầu và sau mỗi lần thêm/xóa.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      let next: LoadState;
      try {
        next = { kind: "ok", data: await dailyLogApi.getDailyWaterLogs() };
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

  const addWater = async (amountMl: number) => {
    if (!Number.isInteger(amountMl) || amountMl < MIN_AMOUNT_ML || amountMl > MAX_AMOUNT_ML) {
      setError(`Lượng nước mỗi lần phải là số nguyên từ ${MIN_AMOUNT_ML} đến ${MAX_AMOUNT_ML} ml.`);
      return;
    }
    setIsSaving(true);
    setError(null);
    try {
      await dailyLogApi.createWaterLog({ amountMl });
      setCustomAmount("");
      reload();
    } catch (err) {
      setError(describeError(err, "Không lưu được lần uống nước. Vui lòng thử lại."));
    } finally {
      setIsSaving(false);
    }
  };

  const handleCustomSubmit = (e: FormEvent) => {
    e.preventDefault();
    const text = customAmount.trim();
    void addWater(text ? Number(text) : Number.NaN);
  };

  const handleDelete = async (waterLogId: number) => {
    setIsSaving(true);
    setError(null);
    try {
      await dailyLogApi.deleteWaterLog(waterLogId);
      reload();
    } catch (err) {
      setError(describeError(err, "Không xóa được lần uống nước. Vui lòng thử lại."));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <section className="space-y-3" aria-labelledby="water-log-heading">
      <div className="flex items-center justify-between gap-2">
        <h3 id="water-log-heading" className="text-sm font-semibold text-white flex items-center gap-2">
          <Droplet className="h-4 w-4 text-sky-400" />
          <span>Nước uống</span>
        </h3>
        {state.kind === "ok" && (
          <span className="text-sm text-slate-300">
            Tổng ngày {state.data.date}:{" "}
            <span className="font-bold text-sky-300">{state.data.totalMl} ml</span>
          </span>
        )}
      </div>

      <div className="flex flex-wrap gap-2">
        {QUICK_AMOUNTS_ML.map((amount) => (
          <Button
            key={amount}
            type="button"
            variant="secondary"
            size="sm"
            onClick={() => void addWater(amount)}
            disabled={isSaving || state.kind !== "ok"}
          >
            +{amount} ml
          </Button>
        ))}
      </div>

      <form onSubmit={handleCustomSubmit} noValidate className="flex gap-2 items-end">
        <div className="flex-1">
          <label htmlFor="water-custom-amount" className="block text-xs font-medium text-slate-300 mb-1">
            Lượng khác (ml)
          </label>
          <Input
            id="water-custom-amount"
            type="text"
            inputMode="numeric"
            placeholder="Ví dụ: 330"
            value={customAmount}
            onChange={(e) => setCustomAmount(e.target.value)}
            disabled={isSaving || state.kind !== "ok"}
          />
        </div>
        <Button type="submit" size="default" disabled={isSaving || state.kind !== "ok"}>
          Thêm
        </Button>
      </form>

      {state.kind === "loading" && <p className="text-sm text-slate-400">Đang tải nhật ký nước...</p>}

      {state.kind === "error" && (
        <div
          role="alert"
          className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200 flex items-center justify-between gap-3"
        >
          <span>Không tải được nhật ký nước.</span>
          <Button type="button" variant="outline" size="sm" onClick={reload}>
            Thử lại
          </Button>
        </div>
      )}

      {state.kind === "ok" &&
        (state.data.items.length === 0 ? (
          <p className="text-xs text-slate-500">Chưa ghi lần uống nào hôm nay.</p>
        ) : (
          <ul className="space-y-1 text-sm text-slate-300">
            {state.data.items.map((item) => (
              <li
                key={item.waterLogId}
                className="flex items-center justify-between py-1 border-b border-slate-800/80"
              >
                <span>
                  <span className="text-slate-500 mr-2">{formatTime(item.createdAt)}</span>
                  {item.amountMl} ml
                </span>
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  aria-label={`Xóa lần uống ${item.amountMl} ml`}
                  onClick={() => void handleDelete(item.waterLogId)}
                  disabled={isSaving}
                >
                  <Trash2 className="h-4 w-4 text-red-400" />
                </Button>
              </li>
            ))}
          </ul>
        ))}

      {error && (
        <p role="alert" className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200">
          {error}
        </p>
      )}
    </section>
  );
}
