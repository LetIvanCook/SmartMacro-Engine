import { useEffect, useRef, useState, type FormEvent } from "react";
import { useForm, useWatch, type FieldErrors } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Link, useNavigate } from "react-router-dom";
import axios from "axios";
import { AlertCircle, ArrowLeft, ArrowRight, Dumbbell, Loader2 } from "lucide-react";
import { authApi } from "../../api/auth.api";
import { onboardingApi, type InitialBodyMetricResult } from "../../api/onboarding.api";
import { useAuthStore } from "../../stores/auth.store";
import type { AuthResponseDto } from "../../types/auth.types";
import type { WorkoutSuggestionResponseDto } from "../../types/workout.types";
import type { MacroRecommendationResponseDto } from "../../types/nutrition.types";
import { nutritionApi } from "../../api/nutrition.api";
import { Button } from "../ui/button";
import { Card, CardContent, CardFooter } from "../ui/card";
import { AccountStep } from "./AccountStep";
import { BodyStep } from "./BodyStep";
import { ChoiceStep } from "./ChoiceStep";
import { OnboardingSummary } from "./OnboardingSummary";
import { WizardProgress } from "./WizardProgress";
import { ACTIVITY_OPTIONS, GOAL_OPTIONS } from "./onboardingOptions";
import {
  ONBOARDING_DEFAULTS,
  STEP_COUNT,
  STEP_FIELDS,
  onboardingSchema,
  parseDecimal,
  type OnboardingFormInput,
  type OnboardingFormValues,
  type RegisterField,
} from "./onboardingSchema";

interface CreatedAccount {
  auth: AuthResponseDto;
  fullName: string;
  bodyMetric: InitialBodyMetricResult;
  suggestion: WorkoutSuggestionResponseDto | null;
  recommendation: MacroRecommendationResponseDto | null;
}

function describeRegisterError(err: unknown): string {
  if (!axios.isAxiosError(err)) return "Đăng ký không thành công. Vui lòng thử lại.";
  if (!err.response) return "Không kết nối được máy chủ. Vui lòng kiểm tra mạng và thử lại.";
  if (err.response.status === 409) {
    return "Email này đã được đăng ký. Vui lòng dùng email khác hoặc đăng nhập.";
  }
  const detail = (err.response.data as { detail?: string } | undefined)?.detail;
  if (err.response.status === 400) {
    return detail ?? "Thông tin chưa hợp lệ. Vui lòng kiểm tra lại các bước.";
  }
  return "Đăng ký không thành công. Vui lòng thử lại sau.";
}

/**
 * Wizard đăng ký 4 bước (F4). Một form react-hook-form cho cả 4 bước nên dữ liệu được giữ khi quay lại.
 * Sau khi tạo tài khoản: lưu số đo đầu tiên, tải tóm tắt năng lượng, rồi chỉ gọi setAuth khi người dùng
 * bấm "Vào trang chính". Xem docs/decisions/0005-onboarding-and-profile-whitelist.md.
 */
export function OnboardingWizard() {
  const navigate = useNavigate();
  const setAuth = useAuthStore((state) => state.setAuth);

  const [step, setStep] = useState(0);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [created, setCreated] = useState<CreatedAccount | null>(null);
  const topRef = useRef<HTMLDivElement>(null);

  const {
    register,
    control,
    trigger,
    handleSubmit,
    formState: { errors },
  } = useForm<OnboardingFormInput, unknown, OnboardingFormValues>({
    resolver: zodResolver(onboardingSchema),
    defaultValues: ONBOARDING_DEFAULTS,
    mode: "onTouched",
  });

  // Chế độ onTouched chỉ kiểm tra lại một trường sau khi nó bị blur; radio và ô ngày thường chưa blur khi
  // người dùng sửa xong. Vì vậy trường nào đang báo lỗi thì kiểm tra lại ngay khi đổi giá trị, để lỗi biến
  // mất khi đã sửa đúng. Trường chưa có lỗi giữ nguyên hành vi onTouched (không báo lỗi khi đang gõ).
  const registerField: RegisterField = (name) =>
    register(name, {
      onChange: () => {
        if (errors[name]) void trigger(name);
      },
    });

  const [goalType, activityLevel, biologicalSex, dateOfBirth] = useWatch({
    control,
    name: ["goalType", "activityLevel", "biologicalSex", "dateOfBirth"],
  });

  // Đổi bước (hoặc sang màn hình tóm tắt) thì cuộn lên đầu và đưa focus về đầu thẻ.
  useEffect(() => {
    topRef.current?.scrollIntoView({ block: "start" });
    topRef.current?.focus({ preventScroll: true });
  }, [step, created]);

  const goNext = async () => {
    const valid = await trigger(STEP_FIELDS[step]);
    if (valid) {
      setErrorMessage(null);
      setStep((s) => Math.min(s + 1, STEP_COUNT - 1));
    }
  };

  const goBack = () => {
    setErrorMessage(null);
    setStep((s) => Math.max(s - 1, 0));
  };

  const createAccount = async (values: OnboardingFormValues) => {
    setErrorMessage(null);
    setIsSubmitting(true);

    let auth: AuthResponseDto;
    try {
      auth = await authApi.register({
        email: values.email,
        password: values.password,
        fullName: values.fullName,
        dateOfBirth: values.dateOfBirth,
        biologicalSex: values.biologicalSex,
        activityLevel: values.activityLevel,
        goalType: values.goalType,
      });
    } catch (err) {
      setErrorMessage(describeRegisterError(err));
      setIsSubmitting(false);
      return;
    }

    // Từ đây tài khoản đã tồn tại: lỗi phía sau chỉ là cảnh báo, không chặn người dùng.
    const bodyMetric = await onboardingApi.saveInitialBodyMetric(auth.accessToken, {
      weightKg: parseDecimal(values.weightKg),
      heightCm: parseDecimal(values.heightCm),
    });

    let suggestion: WorkoutSuggestionResponseDto | null = null;
    if (bodyMetric.saved) {
      try {
        suggestion = await onboardingApi.getTodayWorkoutSuggestion(auth.accessToken);
      } catch {
        suggestion = null;
      }
    }

    // Đề xuất macro (F5): lỗi thì bỏ qua, không chặn người dùng.
    let recommendation: MacroRecommendationResponseDto | null = null;
    if (bodyMetric.saved) {
      try {
        recommendation = await nutritionApi.getRecommendation(auth.accessToken);
      } catch {
        recommendation = null;
      }
    }

    setCreated({ auth, fullName: values.fullName, bodyMetric, suggestion, recommendation });
    setIsSubmitting(false);
  };

  // Lỗi ở trường của bước trước (ví dụ ngày sinh không còn hợp lệ) thì đưa người dùng về bước đó.
  const onInvalid = (fieldErrors: FieldErrors<OnboardingFormInput>) => {
    const firstStep = STEP_FIELDS.findIndex((fields) => fields.some((f) => fieldErrors[f]));
    if (firstStep >= 0) setStep(firstStep);
  };

  const onFormSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (isSubmitting || created) return;
    if (step < STEP_COUNT - 1) {
      void goNext();
      return;
    }
    void handleSubmit(createAccount, onInvalid)();
  };

  const finish = () => {
    if (!created) return;
    setAuth(created.auth);
    navigate("/dashboard", { replace: true });
  };

  return (
    <div className="min-h-screen flex items-start sm:items-center justify-center p-4 bg-gradient-to-br from-slate-950 via-slate-900 to-slate-950">
      <div className="w-full max-w-lg">
        <div className="flex flex-col items-center mb-5">
          <div className="h-12 w-12 rounded-2xl bg-gradient-to-tr from-emerald-600 to-teal-400 flex items-center justify-center shadow-lg shadow-emerald-950/50 mb-2 border border-emerald-400/30">
            <Dumbbell className="h-7 w-7 text-slate-950 stroke-[2.5]" aria-hidden="true" />
          </div>
          <h1 className="text-xl font-extrabold tracking-tight text-white text-center">
            Tạo Tài Khoản <span className="text-emerald-400">SmartMacro</span>
          </h1>
        </div>

        <Card className="border-slate-800/80 shadow-2xl">
          <div ref={topRef} tabIndex={-1} className="outline-none scroll-mt-4" />
          <CardContent className="p-5 sm:p-6 space-y-5">
            {created ? (
              <OnboardingSummary
                fullName={created.fullName}
                bodyMetric={created.bodyMetric}
                suggestion={created.suggestion}
                recommendation={created.recommendation}
                onContinue={finish}
              />
            ) : (
              <form onSubmit={onFormSubmit} noValidate className="space-y-5">
                <WizardProgress step={step} />

                {step === 0 && (
                  <ChoiceStep
                    title="Mục tiêu của bạn là gì?"
                    subtitle="Chọn mục tiêu chính trong thời gian tới."
                    options={GOAL_OPTIONS}
                    registration={registerField("goalType")}
                    selected={goalType}
                    error={errors.goalType?.message}
                  />
                )}
                {step === 1 && (
                  <ChoiceStep
                    title="Mức vận động hằng ngày"
                    subtitle="Chọn mức gần đúng nhất với một tuần bình thường của bạn."
                    options={ACTIVITY_OPTIONS}
                    registration={registerField("activityLevel")}
                    selected={activityLevel}
                    error={errors.activityLevel?.message}
                  />
                )}
                {step === 2 && (
                  <BodyStep
                    register={registerField}
                    errors={errors}
                    biologicalSex={biologicalSex}
                    dateOfBirth={dateOfBirth}
                  />
                )}
                {step === 3 && <AccountStep register={registerField} errors={errors} disabled={isSubmitting} />}

                {errorMessage && (
                  <div
                    className="p-3 rounded-lg bg-red-950/50 border border-red-800/50 flex items-start gap-2 text-xs text-red-200"
                    role="alert"
                  >
                    <AlertCircle className="h-4 w-4 text-red-400 shrink-0 mt-0.5" aria-hidden="true" />
                    <span>{errorMessage}</span>
                  </div>
                )}

                <div className="flex gap-2.5">
                  {step > 0 && (
                    <Button
                      type="button"
                      variant="outline"
                      onClick={goBack}
                      disabled={isSubmitting}
                      className="shrink-0"
                    >
                      <ArrowLeft className="mr-1.5 h-4 w-4" aria-hidden="true" />
                      Quay lại
                    </Button>
                  )}
                  <Button type="submit" className="flex-1 font-semibold" disabled={isSubmitting}>
                    {step < STEP_COUNT - 1 ? (
                      <>
                        Tiếp tục
                        <ArrowRight className="ml-1.5 h-4 w-4" aria-hidden="true" />
                      </>
                    ) : isSubmitting ? (
                      <>
                        <Loader2 className="mr-2 h-4 w-4 animate-spin" aria-hidden="true" />
                        Đang tạo tài khoản...
                      </>
                    ) : (
                      "Tạo tài khoản"
                    )}
                  </Button>
                </div>
              </form>
            )}
          </CardContent>

          {!created && (
            <CardFooter className="flex justify-center border-t border-slate-800/80 pt-3 text-sm text-slate-400">
              Đã có tài khoản?{" "}
              <Link
                to="/login"
                className="ml-1.5 font-medium text-emerald-400 hover:text-emerald-300 transition-colors"
              >
                Đăng nhập
              </Link>
            </CardFooter>
          )}
        </Card>
      </div>
    </div>
  );
}
