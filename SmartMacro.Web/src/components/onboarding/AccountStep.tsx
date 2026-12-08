import type { FieldErrors } from "react-hook-form";
import { Lock, Mail, User } from "lucide-react";
import { Input } from "../ui/input";
import { Label } from "../ui/label";
import { MAX_EMAIL_LENGTH, MAX_FULL_NAME_LENGTH } from "./onboardingOptions";
import type { OnboardingFormInput, RegisterField } from "./onboardingSchema";

interface AccountStepProps {
  register: RegisterField;
  errors: FieldErrors<OnboardingFormInput>;
  disabled: boolean;
}

/** Bước 4: họ tên, email, mật khẩu. */
export function AccountStep({ register, errors, disabled }: AccountStepProps) {
  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-lg font-semibold text-slate-100">Tạo tài khoản</h2>
        <p className="text-sm text-slate-400">Bước cuối: thông tin đăng nhập của bạn.</p>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="fullName">Họ và tên</Label>
        <div className="relative">
          <User className="absolute left-3 top-3 h-4 w-4 text-slate-500" aria-hidden="true" />
          <Input
            id="fullName"
            placeholder="Nguyễn Văn A"
            className="pl-9"
            autoComplete="name"
            maxLength={MAX_FULL_NAME_LENGTH}
            disabled={disabled}
            {...register("fullName")}
          />
        </div>
        {errors.fullName && (
          <p className="text-xs text-red-400" role="alert">
            {errors.fullName.message}
          </p>
        )}
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="email">Email</Label>
        <div className="relative">
          <Mail className="absolute left-3 top-3 h-4 w-4 text-slate-500" aria-hidden="true" />
          <Input
            id="email"
            type="email"
            placeholder="nguyenvana@gmail.com"
            className="pl-9"
            autoComplete="email"
            maxLength={MAX_EMAIL_LENGTH}
            disabled={disabled}
            {...register("email")}
          />
        </div>
        {errors.email && (
          <p className="text-xs text-red-400" role="alert">
            {errors.email.message}
          </p>
        )}
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="password">Mật khẩu</Label>
        <div className="relative">
          <Lock className="absolute left-3 top-3 h-4 w-4 text-slate-500" aria-hidden="true" />
          <Input
            id="password"
            type="password"
            placeholder="Tối thiểu 6 ký tự"
            className="pl-9"
            autoComplete="new-password"
            disabled={disabled}
            {...register("password")}
          />
        </div>
        {errors.password && (
          <p className="text-xs text-red-400" role="alert">
            {errors.password.message}
          </p>
        )}
      </div>
    </div>
  );
}
