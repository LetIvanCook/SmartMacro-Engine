import { STEP_COUNT, STEP_TITLES } from "./onboardingSchema";

interface WizardProgressProps {
  /** Bước hiện tại, đếm từ 0. */
  step: number;
}

export function WizardProgress({ step }: WizardProgressProps) {
  const current = step + 1;
  const percent = Math.round((current / STEP_COUNT) * 100);

  return (
    <div className="space-y-2" data-testid="wizard-progress">
      <div className="flex items-center justify-between text-xs">
        <span className="font-semibold text-emerald-400">
          Bước {current}/{STEP_COUNT}
        </span>
        <span className="text-slate-400">{STEP_TITLES[step]}</span>
      </div>
      <div
        className="h-2 w-full overflow-hidden rounded-full bg-slate-800"
        role="progressbar"
        aria-valuemin={1}
        aria-valuemax={STEP_COUNT}
        aria-valuenow={current}
        aria-label={`Bước ${current} trên ${STEP_COUNT}`}
      >
        <div
          className="h-full rounded-full bg-emerald-500 transition-all duration-300"
          style={{ width: `${percent}%` }}
        />
      </div>
    </div>
  );
}
