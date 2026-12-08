import { useEffect, useState, type FormEvent } from "react";
import axios from "axios";
import { Footprints, Moon } from "lucide-react";
import { dailyLogApi } from "../../api/dailyLog.api";
import type {
  DailyCheckinResponseDto,
  DailyCheckinUpsertRequestDto,
} from "../../types/dailyLog.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";

// Cùng khoảng hợp lệ với backend (DailyCheckinService). Máy chủ vẫn là nơi quyết định cuối cùng.
const MAX_STEPS = 100_000;
const MAX_SLEEP_MINUTES = 1440;

type LoadState = { kind: "loading" } | { kind: "error" } | { kind: "ok"; date: string };

interface FormValues {
  steps: string;
  sleepHours: string;
  sleepMinutes: string;
}

function toFormValues(dto: DailyCheckinResponseDto): FormValues {
  return {
    steps: dto.steps == null ? "" : String(dto.steps),
    sleepHours: dto.sleepMinutes == null ? "" : String(Math.floor(dto.sleepMinutes / 60)),
    sleepMinutes: dto.sleepMinutes == null ? "" : String(dto.sleepMinutes % 60),
  };
}

// Ô trống cho ra null; chuỗi không phải số nguyên không âm cho ra NaN.
function parseWholeNumber(text: string): number | null {
  const trimmed = text.trim();
  if (!trimmed) return null;
  return /^\d+$/.test(trimmed) ? Number(trimmed) : Number.NaN;
}

function validate(values: FormValues): { payload: DailyCheckinUpsertRequestDto } | { error: string } {
  const steps = parseWholeNumber(values.steps);
  if (steps !== null && (Number.isNaN(steps) || steps > MAX_STEPS)) {
    return { error: `Số bước chân phải là số nguyên từ 0 đến ${MAX_STEPS}.` };
  }

  const hours = parseWholeNumber(values.sleepHours);
  const minutes = parseWholeNumber(values.sleepMinutes);
  let sleepMinutes: number | null = null;
  if (hours !== null || minutes !== null) {
    const h = hours ?? 0;
    const m = minutes ?? 0;
    if (Number.isNaN(h) || Number.isNaN(m) || m > 59) {
      return { error: "Giờ ngủ: giờ là số nguyên không âm, phút từ 0 đến 59." };
    }
    sleepMinutes = h * 60 + m;
    if (sleepMinutes > MAX_SLEEP_MINUTES) {
      return { error: "Giờ ngủ không được quá 24 giờ." };
    }
  }

  // Luôn gửi đủ hai trường lấy từ form (đã điền sẵn bằng GET), để lưu một trường không làm mất trường kia.
  return { payload: { steps, sleepMinutes } };
}

export function DailyCheckinForm() {
  const [state, setState] = useState<LoadState>({ kind: "loading" });
  const [reloadCount, setReloadCount] = useState<number>(0);
  const [values, setValues] = useState<FormValues>({ steps: "", sleepHours: "", sleepMinutes: "" });
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [savedMessage, setSavedMessage] = useState<string | null>(null);

  // Điền sẵn dữ liệu hôm nay (theo máy chủ). Chưa tải xong hoặc tải lỗi thì không cho lưu,
  // vì lúc đó form không biết giá trị đang có và có thể ghi đè mất.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      try {
        const dto = await dailyLogApi.getDailyCheckin();
        if (ignore) return;
        setValues(toFormValues(dto));
        setState({ kind: "ok", date: dto.date });
      } catch {
        if (!ignore) setState({ kind: "error" });
      }
    })();

    return () => {
      ignore = true;
    };
  }, [reloadCount]);

  const setField = (field: keyof FormValues, value: string) => {
    setValues((prev) => ({ ...prev, [field]: value }));
    setSavedMessage(null);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (state.kind !== "ok") return;

    const result = validate(values);
    if ("error" in result) {
      setError(result.error);
      return;
    }

    setIsSaving(true);
    setError(null);
    setSavedMessage(null);
    try {
      const saved = await dailyLogApi.putDailyCheckin(state.date, result.payload);
      setValues(toFormValues(saved));
      setSavedMessage(`Đã lưu ngày ${saved.date}.`);
    } catch (err) {
      if (axios.isAxiosError(err) && err.response?.status === 400) {
        const data = err.response.data as { detail?: string } | undefined;
        setError(data?.detail ?? "Máy chủ không nhận dữ liệu. Hãy kiểm tra lại các ô nhập.");
      } else {
        setError("Không lưu được. Vui lòng kiểm tra kết nối và thử lại.");
      }
    } finally {
      setIsSaving(false);
    }
  };

  const isDisabled = isSaving || state.kind !== "ok";

  return (
    <section className="space-y-3" aria-labelledby="daily-checkin-heading">
      <h3 id="daily-checkin-heading" className="text-sm font-semibold text-white">
        Bước chân và giờ ngủ{state.kind === "ok" ? ` ngày ${state.date}` : ""}
      </h3>

      {state.kind === "loading" && <p className="text-sm text-slate-400">Đang tải...</p>}

      {state.kind === "error" && (
        <div
          role="alert"
          className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200 flex items-center justify-between gap-3"
        >
          <span>Không tải được bước chân và giờ ngủ.</span>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => {
              setState({ kind: "loading" });
              setReloadCount((count) => count + 1);
            }}
          >
            Thử lại
          </Button>
        </div>
      )}

      <form onSubmit={(e) => void handleSubmit(e)} noValidate className="space-y-3">
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-end">
          <div>
            <label
              htmlFor="checkin-steps"
              className="text-xs font-medium text-slate-300 mb-1 flex items-center gap-1"
            >
              <Footprints className="h-3.5 w-3.5 text-emerald-400" />
              Số bước chân
            </label>
            <Input
              id="checkin-steps"
              type="text"
              inputMode="numeric"
              placeholder="Ví dụ: 8000"
              value={values.steps}
              onChange={(e) => setField("steps", e.target.value)}
              disabled={isDisabled}
            />
          </div>

          <div className="sm:col-span-2">
            <span className="text-xs font-medium text-slate-300 mb-1 flex items-center gap-1">
              <Moon className="h-3.5 w-3.5 text-indigo-300" />
              Giờ ngủ đêm qua
            </span>
            <div className="flex gap-2 items-center">
              <Input
                id="checkin-sleep-hours"
                aria-label="Số giờ ngủ"
                type="text"
                inputMode="numeric"
                placeholder="giờ"
                value={values.sleepHours}
                onChange={(e) => setField("sleepHours", e.target.value)}
                disabled={isDisabled}
              />
              <span className="text-xs text-slate-400">giờ</span>
              <Input
                id="checkin-sleep-minutes"
                aria-label="Số phút ngủ"
                type="text"
                inputMode="numeric"
                placeholder="phút"
                value={values.sleepMinutes}
                onChange={(e) => setField("sleepMinutes", e.target.value)}
                disabled={isDisabled}
              />
              <span className="text-xs text-slate-400">phút</span>
            </div>
          </div>
        </div>

        <div className="flex flex-col sm:flex-row sm:items-center gap-2 justify-between">
          <p className="text-xs text-slate-500">
            Giờ ngủ đêm qua được tính cho ngày thức dậy (hôm nay). Để trống một ô nghĩa là chưa nhập.
          </p>
          <Button type="submit" disabled={isDisabled}>
            {isSaving ? "Đang lưu..." : "Lưu bước chân & giờ ngủ"}
          </Button>
        </div>

        {savedMessage && (
          <p role="status" className="text-sm text-emerald-300">
            {savedMessage}
          </p>
        )}

        {error && (
          <p role="alert" className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200">
            {error}
          </p>
        )}
      </form>
    </section>
  );
}
