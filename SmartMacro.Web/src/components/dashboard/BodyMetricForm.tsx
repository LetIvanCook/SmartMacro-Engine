import { useEffect, useState, type FormEvent } from "react";
import axios from "axios";
import { workoutApi } from "../../api/workout.api";
import { getLocalDateString } from "../../lib/date";
import type {
  BodyMetricResponseDto,
  BodyMetricUpsertRequestDto,
} from "../../types/workout.types";
import { Button } from "../ui/button";
import { Input } from "../ui/input";

interface BodyMetricFormProps {
  /** Gọi sau khi máy chủ đã lưu số đo. */
  onSaved: (metric: BodyMetricResponseDto) => void;
}

// Cùng khoảng hợp lệ với backend (BodyMetricService): 20 < kg <= 300 và 100 <= cm <= 250.
// Backend làm tròn 2 chữ số rồi mới kiểm tra; máy chủ vẫn là nơi quyết định cuối cùng.
const MIN_WEIGHT_KG_EXCLUSIVE = 20;
const MAX_WEIGHT_KG = 300;
const MIN_HEIGHT_CM = 100;
const MAX_HEIGHT_CM = 250;

// Nhận cả dấu phẩy thập phân ("65,5"). Chuỗi không phải số cho ra NaN.
function parseDecimal(text: string): number {
  return Math.round(Number(text.trim().replace(",", ".")) * 100) / 100;
}

function validate(
  weightText: string,
  heightText: string
): { payload: BodyMetricUpsertRequestDto } | { error: string } {
  const weightKg = parseDecimal(weightText);
  if (!weightText.trim() || !Number.isFinite(weightKg)) {
    return { error: "Vui lòng nhập cân nặng bằng số (kg)." };
  }
  if (weightKg <= MIN_WEIGHT_KG_EXCLUSIVE || weightKg > MAX_WEIGHT_KG) {
    return {
      error: `Cân nặng phải lớn hơn ${MIN_WEIGHT_KG_EXCLUSIVE} kg và không quá ${MAX_WEIGHT_KG} kg.`,
    };
  }

  if (!heightText.trim()) {
    return { payload: { weightKg, heightCm: null } };
  }
  const heightCm = parseDecimal(heightText);
  if (!Number.isFinite(heightCm) || heightCm < MIN_HEIGHT_CM || heightCm > MAX_HEIGHT_CM) {
    return { error: `Chiều cao phải trong khoảng ${MIN_HEIGHT_CM}–${MAX_HEIGHT_CM} cm.` };
  }
  return { payload: { weightKg, heightCm } };
}

function describeSaveError(err: unknown, date: string): string {
  if (axios.isAxiosError(err) && err.response?.status === 400) {
    const data = err.response.data as { detail?: string } | undefined;
    const reason = data?.detail ?? "Hãy kiểm tra lại cân nặng, chiều cao và ngày giờ.";
    return `Máy chủ không nhận số đo ngày ${date} (ngày theo đồng hồ thiết bị). ${reason}`;
  }
  return "Không lưu được số đo. Vui lòng kiểm tra kết nối và thử lại.";
}

export function BodyMetricForm({ onSaved }: BodyMetricFormProps) {
  const [weight, setWeight] = useState<string>("");
  const [height, setHeight] = useState<string>("");
  const [latestDate, setLatestDate] = useState<string | null>(null);
  const [isPrefilling, setIsPrefilling] = useState<boolean>(true);
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  // Điền sẵn số đo mới nhất. Khóa ô nhập trong lúc tải để không đè lên chữ đang gõ.
  useEffect(() => {
    let ignore = false;
    void (async () => {
      try {
        const latest = await workoutApi.getLatestBodyMetric();
        if (ignore || !latest) return;
        setWeight(String(latest.weightKg));
        setHeight(latest.heightCm == null ? "" : String(latest.heightCm));
        setLatestDate(latest.recordedDate);
      } catch {
        if (!ignore) {
          setError("Không tải được số đo gần nhất. Bạn vẫn có thể nhập số đo mới.");
        }
      } finally {
        if (!ignore) setIsPrefilling(false);
      }
    })();

    return () => {
      ignore = true;
    };
  }, []);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const result = validate(weight, height);
    if ("error" in result) {
      setError(result.error);
      return;
    }

    const date = getLocalDateString();
    setIsSaving(true);
    setError(null);
    try {
      onSaved(await workoutApi.putBodyMetric(date, result.payload));
    } catch (err) {
      setError(describeSaveError(err, date));
    } finally {
      setIsSaving(false);
    }
  };

  const isBusy = isPrefilling || isSaving;

  return (
    <form onSubmit={(e) => void handleSubmit(e)} noValidate className="space-y-3">
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-end">
        <div>
          <label htmlFor="body-weight" className="block text-xs font-medium text-slate-300 mb-1">
            Cân nặng (kg)
          </label>
          <Input
            id="body-weight"
            type="text"
            inputMode="decimal"
            placeholder="Ví dụ: 65"
            value={weight}
            onChange={(e) => setWeight(e.target.value)}
            disabled={isBusy}
          />
        </div>

        <div>
          <label htmlFor="body-height" className="block text-xs font-medium text-slate-300 mb-1">
            Chiều cao (cm)
          </label>
          <Input
            id="body-height"
            type="text"
            inputMode="decimal"
            placeholder="Ví dụ: 170"
            value={height}
            onChange={(e) => setHeight(e.target.value)}
            disabled={isBusy}
          />
        </div>

        <Button type="submit" disabled={isBusy}>
          {isSaving ? "Đang lưu..." : "Lưu số đo"}
        </Button>
      </div>

      <p className="text-xs text-slate-500">
        {latestDate ? `Đang điền sẵn số đo ngày ${latestDate}. ` : ""}
        Số đo được lưu cho ngày hôm nay. Cần nhập chiều cao ít nhất một lần để tính BMR.
      </p>

      {error && (
        <p
          role="alert"
          className="p-3 rounded-xl border border-red-700/60 bg-red-950/50 text-sm text-red-200"
        >
          {error}
        </p>
      )}
    </form>
  );
}
