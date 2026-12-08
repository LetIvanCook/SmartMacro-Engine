import type { UseFormRegisterReturn } from "react-hook-form";
import * as z from "zod";
import { getLocalDateString } from "../../lib/date";
import {
  ACTIVITY_OPTIONS,
  GOAL_OPTIONS,
  MAX_EMAIL_LENGTH,
  MAX_FULL_NAME_LENGTH,
  MAX_HEIGHT_CM,
  MAX_WEIGHT_KG,
  MIN_DATE_OF_BIRTH,
  MIN_HEIGHT_CM,
  MIN_WEIGHT_KG_EXCLUSIVE,
  SEX_OPTIONS,
} from "./onboardingOptions";

const values = (options: { value: string }[]) => options.map((o) => o.value);

// Nhận cả dấu phẩy thập phân ("65,5"), làm tròn 2 chữ số như backend. Chuỗi không phải số cho ra NaN.
export function parseDecimal(text: string): number {
  const trimmed = text.trim();
  if (!trimmed) return Number.NaN;
  return Math.round(Number(trimmed.replace(",", ".")) * 100) / 100;
}

// Một schema cho cả wizard: mọi trường là chuỗi để giữ đúng chữ người dùng gõ khi quay lại bước trước.
export const onboardingSchema = z.object({
  goalType: z.string().refine((v) => values(GOAL_OPTIONS).includes(v), {
    message: "Vui lòng chọn một mục tiêu.",
  }),
  activityLevel: z.string().refine((v) => values(ACTIVITY_OPTIONS).includes(v), {
    message: "Vui lòng chọn mức vận động.",
  }),
  biologicalSex: z.string().refine((v) => values(SEX_OPTIONS).includes(v), {
    message: "Vui lòng chọn giới tính sinh học.",
  }),
  // Chuỗi YYYY-MM-DD so sánh được theo thứ tự từ điển. "Hôm nay" theo đồng hồ thiết bị;
  // backend kiểm tra lại theo ngày Việt Nam.
  dateOfBirth: z
    .string()
    .min(1, "Vui lòng nhập ngày sinh.")
    .refine((v) => v >= MIN_DATE_OF_BIRTH && v <= getLocalDateString(), {
      message: `Ngày sinh phải từ ${MIN_DATE_OF_BIRTH} đến hôm nay.`,
    }),
  weightKg: z.string().refine(
    (v) => {
      const kg = parseDecimal(v);
      return Number.isFinite(kg) && kg > MIN_WEIGHT_KG_EXCLUSIVE && kg <= MAX_WEIGHT_KG;
    },
    { message: `Cân nặng phải lớn hơn ${MIN_WEIGHT_KG_EXCLUSIVE} kg và không quá ${MAX_WEIGHT_KG} kg.` }
  ),
  // Chiều cao bắt buộc trong wizard (thiếu chiều cao thì backend không tính được BMR).
  heightCm: z.string().refine(
    (v) => {
      const cm = parseDecimal(v);
      return Number.isFinite(cm) && cm >= MIN_HEIGHT_CM && cm <= MAX_HEIGHT_CM;
    },
    { message: `Chiều cao phải trong khoảng ${MIN_HEIGHT_CM}–${MAX_HEIGHT_CM} cm.` }
  ),
  fullName: z
    .string()
    .trim()
    .min(2, "Họ tên phải từ 2 ký tự trở lên.")
    .max(MAX_FULL_NAME_LENGTH, `Họ tên tối đa ${MAX_FULL_NAME_LENGTH} ký tự.`),
  email: z
    .string()
    .trim()
    .min(1, "Email không được để trống.")
    .max(MAX_EMAIL_LENGTH, `Email tối đa ${MAX_EMAIL_LENGTH} ký tự.`)
    .email("Email không hợp lệ."),
  password: z.string().min(6, "Mật khẩu tối thiểu 6 ký tự."),
});

export type OnboardingFormInput = z.input<typeof onboardingSchema>;
export type OnboardingFormValues = z.output<typeof onboardingSchema>;

export const ONBOARDING_DEFAULTS: OnboardingFormInput = {
  goalType: "",
  activityLevel: "",
  biologicalSex: "",
  dateOfBirth: "",
  weightKg: "",
  heightCm: "",
  fullName: "",
  email: "",
  password: "",
};

/** register(name) của wizard, kèm kiểm tra lại khi trường đang có lỗi (xem OnboardingWizard). */
export type RegisterField = (name: keyof OnboardingFormInput) => UseFormRegisterReturn;

export const STEP_COUNT = 4;

// Trường được kiểm tra khi bấm "Tiếp" ở mỗi bước (chỉ số 0..3).
export const STEP_FIELDS: (keyof OnboardingFormInput)[][] = [
  ["goalType"],
  ["activityLevel"],
  ["biologicalSex", "dateOfBirth", "heightCm", "weightKg"],
  ["fullName", "email", "password"],
];

export const STEP_TITLES = ["Mục tiêu", "Mức vận động", "Thông tin cơ thể", "Tài khoản"];

/** Tuổi tròn năm theo ngày thiết bị, chỉ dùng để hiện ghi chú; null nếu ngày không đọc được. */
export function ageFromDateOfBirth(dateOfBirth: string, today = getLocalDateString()): number | null {
  const birth = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateOfBirth);
  const now = /^(\d{4})-(\d{2})-(\d{2})$/.exec(today);
  if (!birth || !now) return null;
  let age = Number(now[1]) - Number(birth[1]);
  if (`${now[2]}-${now[3]}` < `${birth[2]}-${birth[3]}`) age--;
  return age;
}
