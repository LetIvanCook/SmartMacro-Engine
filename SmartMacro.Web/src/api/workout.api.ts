import axios from "axios";
import { apiClient } from "./client";
import type {
  BodyMetricResponseDto,
  BodyMetricUpsertRequestDto,
  WorkoutSuggestionResponseDto,
} from "../types/workout.types";

/** Kết quả tải gợi ý hôm nay, đã tách "chưa có số đo" khỏi "không tải được". */
export type TodayWorkoutResult =
  | { kind: "ok"; suggestion: WorkoutSuggestionResponseDto }
  | { kind: "no_body_metric" }
  | { kind: "unavailable" };

// 404 nghĩa là "chưa có dữ liệu" và trả null; mọi lỗi khác được ném ra cho nơi gọi xử lý.
async function getOrNullOn404<T>(url: string): Promise<T | null> {
  try {
    const response = await apiClient.get<T>(url);
    return response.data;
  } catch (err) {
    if (axios.isAxiosError(err) && err.response?.status === 404) return null;
    throw err;
  }
}

export const workoutApi = {
  getLatestBodyMetric: async (): Promise<BodyMetricResponseDto | null> => {
    return getOrNullOn404<BodyMetricResponseDto>("/body-metrics/latest");
  },

  putBodyMetric: async (
    date: string,
    payload: BodyMetricUpsertRequestDto
  ): Promise<BodyMetricResponseDto> => {
    const response = await apiClient.put<BodyMetricResponseDto>(
      `/body-metrics/${date}`,
      payload
    );
    return response.data;
  },

  getTodayWorkoutSuggestion: async (): Promise<WorkoutSuggestionResponseDto | null> => {
    return getOrNullOn404<WorkoutSuggestionResponseDto>("/workout-suggestions/today");
  },

  // Gợi ý trả 404 chưa đủ để kết luận là chưa có số đo (ví dụ máy chủ chưa có endpoint gợi ý),
  // nên hỏi thêm số đo mới nhất trước khi quyết định.
  loadTodayWorkout: async (): Promise<TodayWorkoutResult> => {
    const suggestion = await workoutApi.getTodayWorkoutSuggestion();
    if (suggestion) return { kind: "ok", suggestion };

    const latest = await workoutApi.getLatestBodyMetric();
    return latest ? { kind: "unavailable" } : { kind: "no_body_metric" };
  },
};
