import { apiClient } from "./client";
import type {
  CreateMealLogRequestDto,
  DailyMacroSummaryResponseDto,
  DailyMealLogsResponseDto,
  MealLogItemResponseDto,
  MealSlot,
  UpdateMealLogRequestDto,
} from "../types/mealLog.types";

export const mealLogApi = {
  getDailyMealLogs: async (date?: string): Promise<DailyMealLogsResponseDto> => {
    const response = await apiClient.get<DailyMealLogsResponseDto>("/meal-logs", {
      params: date ? { date } : undefined,
    });
    return response.data;
  },

  getDailySummary: async (date?: string): Promise<DailyMacroSummaryResponseDto> => {
    const response = await apiClient.get<DailyMacroSummaryResponseDto>("/meal-logs/summary", {
      params: date ? { date } : undefined,
    });
    return response.data;
  },

  createMealLog: async (
    payload: CreateMealLogRequestDto
  ): Promise<MealLogItemResponseDto> => {
    const response = await apiClient.post<MealLogItemResponseDto>("/meal-logs", payload);
    return response.data;
  },

  updateMealLog: async (
    logId: number,
    payload: UpdateMealLogRequestDto
  ): Promise<MealLogItemResponseDto> => {
    const response = await apiClient.put<MealLogItemResponseDto>(
      `/meal-logs/${logId}`,
      payload
    );
    return response.data;
  },

  deleteMealLog: async (logId: number): Promise<void> => {
    await apiClient.delete(`/meal-logs/${logId}`);
  },

  deleteMealSlot: async (date: string, mealSlot: MealSlot): Promise<void> => {
    await apiClient.delete("/meal-logs/slot", {
      params: { date, mealSlot },
    });
  },
};
