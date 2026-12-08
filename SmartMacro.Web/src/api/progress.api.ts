import { apiClient } from "./client";
import type {
  ProgressDays,
  ProgressMetric,
  ProgressResponseDto,
} from "../types/progress.types";

export const progressApi = {
  getProgress: async (
    metric: ProgressMetric,
    days: ProgressDays
  ): Promise<ProgressResponseDto> => {
    const response = await apiClient.get<ProgressResponseDto>("/progress", {
      params: { metric, days },
    });
    return response.data;
  },
};
