import { apiClient } from "./client";
import type { MacroRecommendationResponseDto } from "../types/nutrition.types";

export const nutritionApi = {
  /**
   * Đề xuất macro cho hôm nay (F5). Chỉ đọc, máy chủ không ghi gì.
   * `accessToken` chỉ dùng ở wizard đăng ký, khi store chưa có token (xem onboarding.api.ts);
   * interceptor của apiClient chỉ ghi đè Authorization khi store đã có token.
   */
  getRecommendation: async (accessToken?: string): Promise<MacroRecommendationResponseDto> => {
    const response = await apiClient.get<MacroRecommendationResponseDto>(
      "/nutrition-targets/recommendation",
      accessToken ? { headers: { Authorization: `Bearer ${accessToken}` } } : undefined
    );
    return response.data;
  },
};
