// Nhật ký hằng ngày nhập tay (F2): nước uống, bước chân, giờ ngủ. Khớp DailyLogDTOs.cs.

export interface CreateWaterLogRequestDto {
  amountMl: number;
  /** YYYY-MM-DD. Không gửi thì máy chủ lấy hôm nay theo giờ Việt Nam. */
  logDate?: string;
}

export interface WaterLogItemResponseDto {
  waterLogId: number;
  logDate: string;
  amountMl: number;
  /** Thời điểm ghi, UTC (ISO có hậu tố Z). */
  createdAt: string;
}

export interface DailyWaterLogsResponseDto {
  date: string;
  totalMl: number;
  items: WaterLogItemResponseDto[];
}

/** Luôn gửi đủ hai trường: trường null nghĩa là xóa giá trị đó của ngày. */
export interface DailyCheckinUpsertRequestDto {
  steps: number | null;
  sleepMinutes: number | null;
}

export interface DailyCheckinResponseDto {
  date: string;
  steps: number | null;
  sleepMinutes: number | null;
}
