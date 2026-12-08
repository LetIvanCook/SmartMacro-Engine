import axios from "axios";
import { apiClient } from "./client";
import { getLocalDateString } from "../lib/date";
import type {
  BodyMetricResponseDto,
  BodyMetricUpsertRequestDto,
  WorkoutSuggestionResponseDto,
} from "../types/workout.types";

// Lời gọi API ngay sau khi tạo tài khoản ở wizard đăng ký (F4).
// Wizard CHƯA gọi setAuth lúc này (nếu gọi, AppRoutes sẽ chuyển /register sang /dashboard trước khi
// lưu xong số đo), nên token được gắn vào header của từng request. Interceptor của apiClient chỉ ghi đè
// Authorization khi store đã có token, nên header này được giữ nguyên.
function withBearer(accessToken: string) {
  return { headers: { Authorization: `Bearer ${accessToken}` } };
}

export type InitialBodyMetricResult =
  | { saved: true; metric: BodyMetricResponseDto; retriedWithYesterday: boolean }
  | { saved: false };

// Thông điệp 400 của BodyMetricService.UpsertAsync khi ngày ghi số đo lớn hơn IAppClock.Today.
function isFutureDateRejection(err: unknown): boolean {
  if (!axios.isAxiosError(err) || err.response?.status !== 400) return false;
  const detail = (err.response.data as { detail?: string } | undefined)?.detail ?? "";
  return detail.includes("tương lai");
}

export const onboardingApi = {
  putBodyMetric: async (
    accessToken: string,
    date: string,
    payload: BodyMetricUpsertRequestDto
  ): Promise<BodyMetricResponseDto> => {
    const response = await apiClient.put<BodyMetricResponseDto>(
      `/body-metrics/${date}`,
      payload,
      withBearer(accessToken)
    );
    return response.data;
  },

  getTodayWorkoutSuggestion: async (
    accessToken: string
  ): Promise<WorkoutSuggestionResponseDto> => {
    const response = await apiClient.get<WorkoutSuggestionResponseDto>(
      "/workout-suggestions/today",
      withBearer(accessToken)
    );
    return response.data;
  },

  /**
   * Lưu số đo đầu tiên cho ngày hôm nay theo đồng hồ thiết bị. Nếu máy lệch múi giờ khiến máy chủ
   * coi ngày đó là tương lai (400 "ngày ở tương lai"), thử lại đúng một lần với ngày hôm trước.
   * Mọi lỗi khác trả { saved: false }; tài khoản vẫn đã được tạo.
   */
  saveInitialBodyMetric: async (
    accessToken: string,
    payload: BodyMetricUpsertRequestDto
  ): Promise<InitialBodyMetricResult> => {
    try {
      const metric = await onboardingApi.putBodyMetric(accessToken, getLocalDateString(), payload);
      return { saved: true, metric, retriedWithYesterday: false };
    } catch (err) {
      if (!isFutureDateRejection(err)) return { saved: false };
    }

    try {
      const metric = await onboardingApi.putBodyMetric(accessToken, getLocalDateString(-1), payload);
      return { saved: true, metric, retriedWithYesterday: true };
    } catch {
      return { saved: false };
    }
  },
};
