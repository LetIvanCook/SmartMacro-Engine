import type { FieldErrors } from "react-hook-form";
import { Info } from "lucide-react";
import { cn } from "../../lib/utils";
import { getLocalDateString } from "../../lib/date";
import { Input } from "../ui/input";
import { Label } from "../ui/label";
import {
  MAX_HEIGHT_CM,
  MAX_WEIGHT_KG,
  MIN_DATE_OF_BIRTH,
  MIN_HEIGHT_CM,
  SEX_OPTIONS,
  WORKOUT_MAX_AGE,
  WORKOUT_MIN_AGE,
} from "./onboardingOptions";
import { ageFromDateOfBirth, type OnboardingFormInput, type RegisterField } from "./onboardingSchema";

interface BodyStepProps {
  register: RegisterField;
  errors: FieldErrors<OnboardingFormInput>;
  biologicalSex: string;
  dateOfBirth: string;
}

function FieldError({ message }: { message?: string }) {
  if (!message) return null;
  return (
    <p className="text-xs text-red-400" role="alert">
      {message}
    </p>
  );
}

/** Bước 3: giới tính, ngày sinh, chiều cao, cân nặng. Khoảng hợp lệ giống backend. */
export function BodyStep({ register, errors, biologicalSex, dateOfBirth }: BodyStepProps) {
  const age = ageFromDateOfBirth(dateOfBirth);
  const showAgeNote =
    !errors.dateOfBirth && age !== null && age >= 0 && (age < WORKOUT_MIN_AGE || age > WORKOUT_MAX_AGE);

  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-lg font-semibold text-slate-100">Thông tin cơ thể</h2>
        <p className="text-sm text-slate-400">
          Dùng để máy chủ ước tính BMR và TDEE của bạn.
        </p>
      </div>

      <fieldset className="space-y-1.5">
        <legend className="mb-1.5 text-sm font-medium text-slate-300">Giới tính sinh học</legend>
        <div className="grid grid-cols-2 gap-2.5">
          {SEX_OPTIONS.map((option) => (
            <label
              key={option.value}
              className={cn(
                "flex h-11 cursor-pointer items-center justify-center rounded-lg border text-sm font-semibold transition-colors focus-within:ring-2 focus-within:ring-emerald-500",
                biologicalSex === option.value
                  ? "border-emerald-500 bg-emerald-950/40 text-emerald-300"
                  : "border-slate-700 bg-slate-900/60 text-slate-300 hover:border-slate-500"
              )}
            >
              <input
                type="radio"
                value={option.value}
                className="sr-only"
                {...register("biologicalSex")}
              />
              {option.label}
            </label>
          ))}
        </div>
        <FieldError message={errors.biologicalSex?.message} />
      </fieldset>

      <div className="space-y-1.5">
        <Label htmlFor="dateOfBirth">Ngày sinh</Label>
        <Input
          id="dateOfBirth"
          type="date"
          min={MIN_DATE_OF_BIRTH}
          max={getLocalDateString()}
          {...register("dateOfBirth")}
        />
        <FieldError message={errors.dateOfBirth?.message} />
        {showAgeNote && (
          <p className="flex items-start gap-1.5 text-xs text-amber-300/90">
            <Info className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
            Gợi ý bài tập của ứng dụng chỉ áp dụng cho người {WORKOUT_MIN_AGE}–{WORKOUT_MAX_AGE} tuổi.
            Bạn vẫn đăng ký và theo dõi dinh dưỡng bình thường.
          </p>
        )}
      </div>

      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-1.5">
          <Label htmlFor="heightCm">Chiều cao (cm)</Label>
          <Input
            id="heightCm"
            inputMode="decimal"
            placeholder="170"
            autoComplete="off"
            {...register("heightCm")}
          />
          <FieldError message={errors.heightCm?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="weightKg">Cân nặng (kg)</Label>
          <Input
            id="weightKg"
            inputMode="decimal"
            placeholder="65"
            autoComplete="off"
            {...register("weightKg")}
          />
          <FieldError message={errors.weightKg?.message} />
        </div>
      </div>
      <p className="text-[11px] text-slate-500">
        Chiều cao {MIN_HEIGHT_CM}–{MAX_HEIGHT_CM} cm, cân nặng tối đa {MAX_WEIGHT_KG} kg. Có thể nhập số
        thập phân (ví dụ 65,5).
      </p>
    </div>
  );
}
