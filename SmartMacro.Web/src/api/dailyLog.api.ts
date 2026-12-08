import { apiClient } from "./client";
import type {
  CreateWaterLogRequestDto,
  DailyCheckinResponseDto,
  DailyCheckinUpsertRequestDto,
  DailyWaterLogsResponseDto,
  WaterLogItemResponseDto,
} from "../types/dailyLog.types";

// Không truyền ngày thì máy chủ dùng "hôm nay" theo giờ Việt Nam (IAppClock), không dùng đồng hồ thiết bị.
export const dailyLogApi = {
  getDailyWaterLogs: async (date?: string): Promise<DailyWaterLogsResponseDto> => {
    const response = await apiClient.get<DailyWaterLogsResponseDto>("/water-logs", {
      params: date ? { date } : undefined,
    });
    return response.data;
  },

  createWaterLog: async (payload: CreateWaterLogRequestDto): Promise<WaterLogItemResponseDto> => {
    const response = await apiClient.post<WaterLogItemResponseDto>("/water-logs", payload);
    return response.data;
  },

  deleteWaterLog: async (waterLogId: number): Promise<void> => {
    await apiClient.delete(`/water-logs/${waterLogId}`);
  },

  getDailyCheckin: async (date?: string): Promise<DailyCheckinResponseDto> => {
    const response = await apiClient.get<DailyCheckinResponseDto>("/daily-checkins", {
      params: date ? { date } : undefined,
    });
    return response.data;
  },

  putDailyCheckin: async (
    date: string,
    payload: DailyCheckinUpsertRequestDto
  ): Promise<DailyCheckinResponseDto> => {
    const response = await apiClient.put<DailyCheckinResponseDto>(`/daily-checkins/${date}`, payload);
    return response.data;
  },
};
