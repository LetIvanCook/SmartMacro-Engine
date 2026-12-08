// Lựa chọn và giới hạn của wizard đăng ký (F4). Giá trị gửi lên phải khớp whitelist ở backend:
// SmartMacro.Api/Engines/EnergyRuleConstants.cs (SexMale/SexFemale, PalByActivityLevel, GoalTypes).
// Xem docs/decisions/0005-onboarding-and-profile-whitelist.md.

export interface ChoiceOption {
  value: string;
  label: string;
  description: string;
}

// Mô tả bám đúng hành vi backend (ADR 0002): cutting E = TDEE − 500; maintenance và bulking E = TDEE.
export const GOAL_OPTIONS: ChoiceOption[] = [
  {
    value: "cutting",
    label: "Giảm cân",
    description:
      "Ăn ít hơn mức tiêu hao để giảm mỡ. Khi chưa đặt mục tiêu riêng, ứng dụng lấy mức năng lượng = TDEE − 500 kcal/ngày.",
  },
  {
    value: "maintenance",
    label: "Giữ cân",
    description: "Giữ cân nặng hiện tại. Mức năng lượng mặc định = TDEE.",
  },
  {
    value: "bulking",
    label: "Tăng cân",
    description:
      "Ưu tiên tăng cơ. Ứng dụng gợi ý tập sức mạnh từ 2 ngày/tuần; mức năng lượng mặc định vẫn = TDEE, bạn có thể đặt mục tiêu cao hơn trên dashboard.",
  },
];

// Số ngày/tuần lấy lại từ nhãn của form đăng ký cũ; đây là nhãn giao diện, không phải trích dẫn FAO.
// Hệ số PAL tương ứng nằm ở backend (EnergyRuleConstants), frontend không tính BMR/TDEE.
export const ACTIVITY_OPTIONS: ChoiceOption[] = [
  {
    value: "sedentary",
    label: "Ít vận động",
    description: "Làm việc văn phòng, ngồi nhiều, hầu như không tập.",
  },
  {
    value: "light",
    label: "Vận động nhẹ",
    description: "Đi bộ hoặc tập nhẹ 1–3 ngày/tuần.",
  },
  {
    value: "moderate",
    label: "Vừa phải",
    description: "Tập luyện 3–5 ngày/tuần.",
  },
  {
    value: "heavy",
    label: "Nhiều",
    description: "Tập nặng 6–7 ngày/tuần.",
  },
  {
    value: "athlete",
    label: "Vận động viên",
    description: "Tập cường độ cao hằng ngày, hoặc lao động chân tay nặng.",
  },
];

export const SEX_OPTIONS: ChoiceOption[] = [
  { value: "male", label: "Nam", description: "" },
  { value: "female", label: "Nữ", description: "" },
];

export const MEDICAL_DISCLAIMER =
  "Thông tin chỉ mang tính tham khảo, không thay thế tư vấn của chuyên gia y tế.";

// Ngày sinh: cùng khoảng với AuthService.MinDateOfBirth và IAppClock.Today (lựa chọn thiết kế F4).
export const MIN_DATE_OF_BIRTH = "1900-01-01";

// Cân nặng/chiều cao: cùng khoảng với BodyMetricService (20 < kg <= 300, 100 <= cm <= 250).
export const MIN_WEIGHT_KG_EXCLUSIVE = 20;
export const MAX_WEIGHT_KG = 300;
export const MIN_HEIGHT_CM = 100;
export const MAX_HEIGHT_CM = 250;

// Độ dài cột users.full_name (150) và users.email (255) trong SmartMacroDbContext.
export const MAX_FULL_NAME_LENGTH = 150;
export const MAX_EMAIL_LENGTH = 255;

// Gợi ý bài tập chỉ áp dụng cho 19–59 tuổi (EnergyRuleConstants.MinAgeYears/MaxAgeYears,
// theo 2024 Adult Compendium). Ngoài khoảng này chỉ hiện ghi chú, không chặn đăng ký.
export const WORKOUT_MIN_AGE = 19;
export const WORKOUT_MAX_AGE = 59;
