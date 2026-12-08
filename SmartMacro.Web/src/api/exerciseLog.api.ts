import { apiClient } from "./client";
import type {
  CreateCardioExerciseRequestDto,
  CreateStrengthExerciseRequestDto,
  DailyExerciseLogsResponseDto,
  ExerciseActivityResponseDto,
  ExerciseKcalEstimateResponseDto,
  ExerciseLogItemResponseDto,
} from "../types/exerciseLog.types";

// Không truyền ngày thì máy chủ dùng "hôm nay" theo giờ Việt Nam (IAppClock), không dùng đồng hồ thiết bị.
// Công thức kcal chỉ nằm ở máy chủ; frontend chỉ hiển thị kết quả.
export const exerciseLogApi = {
  getActivities: async (): Promise<ExerciseActivityResponseDto[]> => {
    const response = await apiClient.get<ExerciseActivityResponseDto[]>("/exercise-logs/activities");
    return response.data;
  },

  estimate: async (
    compendiumCode: string,
    durationMinutes: number,
    signal?: AbortSignal
  ): Promise<ExerciseKcalEstimateResponseDto> => {
    const response = await apiClient.get<ExerciseKcalEstimateResponseDto>("/exercise-logs/estimate", {
      params: { compendiumCode, durationMinutes },
      signal,
    });
    return response.data;
  },

  getDaily: async (date?: string): Promise<DailyExerciseLogsResponseDto> => {
    const response = await apiClient.get<DailyExerciseLogsResponseDto>("/exercise-logs", {
      params: date ? { date } : undefined,
    });
    return response.data;
  },

  createCardio: async (payload: CreateCardioExerciseRequestDto): Promise<ExerciseLogItemResponseDto> => {
    const response = await apiClient.post<ExerciseLogItemResponseDto>("/exercise-logs/cardio", payload);
    return response.data;
  },

  createStrength: async (payload: CreateStrengthExerciseRequestDto): Promise<ExerciseLogItemResponseDto> => {
    const response = await apiClient.post<ExerciseLogItemResponseDto>("/exercise-logs/strength", payload);
    return response.data;
  },

  deleteLog: async (exerciseLogId: number): Promise<void> => {
    await apiClient.delete(`/exercise-logs/${exerciseLogId}`);
  },
};
