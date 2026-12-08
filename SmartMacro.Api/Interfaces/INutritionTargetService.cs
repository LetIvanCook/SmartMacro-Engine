using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

/// <summary>Đề xuất mục tiêu macro cho người dùng hiện tại (F5). Chỉ đọc, không ghi DB.</summary>
public interface INutritionTargetService
{
    Task<MacroRecommendationResponseDto> GetRecommendationAsync(long userId);
}
