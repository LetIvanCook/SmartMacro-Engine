import type { UseFormRegisterReturn } from "react-hook-form";
import { CheckCircle2 } from "lucide-react";
import { cn } from "../../lib/utils";
import { MEDICAL_DISCLAIMER, type ChoiceOption } from "./onboardingOptions";

interface ChoiceStepProps {
  title: string;
  subtitle: string;
  options: ChoiceOption[];
  /** Kết quả register(field) của react-hook-form. */
  registration: UseFormRegisterReturn;
  selected: string;
  error?: string;
}

/** Bước chọn một trong nhiều thẻ (bước 1 Mục tiêu, bước 2 Mức vận động). */
export function ChoiceStep({ title, subtitle, options, registration, selected, error }: ChoiceStepProps) {
  return (
    <fieldset className="space-y-3">
      <legend className="mb-1 text-lg font-semibold text-slate-100">{title}</legend>
      <p className="text-sm text-slate-400">{subtitle}</p>

      <div className="space-y-2.5">
        {options.map((option) => {
          const isSelected = selected === option.value;
          return (
            <label
              key={option.value}
              className={cn(
                "flex cursor-pointer items-start gap-3 rounded-xl border p-3.5 transition-colors focus-within:ring-2 focus-within:ring-emerald-500",
                isSelected
                  ? "border-emerald-500 bg-emerald-950/40"
                  : "border-slate-700 bg-slate-900/60 hover:border-slate-500"
              )}
            >
              <input
                type="radio"
                value={option.value}
                className="sr-only"
                {...registration}
              />
              <span className="min-w-0 flex-1">
                <span className="block text-sm font-semibold text-slate-100">{option.label}</span>
                <span className="mt-0.5 block text-xs leading-relaxed text-slate-400">
                  {option.description}
                </span>
              </span>
              <CheckCircle2
                aria-hidden="true"
                className={cn(
                  "mt-0.5 h-5 w-5 shrink-0",
                  isSelected ? "text-emerald-400" : "text-slate-700"
                )}
              />
            </label>
          );
        })}
      </div>

      {error && (
        <p className="text-xs text-red-400" role="alert">
          {error}
        </p>
      )}

      <p className="pt-1 text-[11px] leading-snug text-slate-500">{MEDICAL_DISCLAIMER}</p>
    </fieldset>
  );
}
