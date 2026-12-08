using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Engines;

/// <summary>Trạng thái của kết quả đề xuất macro.</summary>
public static class MacroRecommendationStatuses
{
    public const string Ok = "ok";
    public const string InsufficientData = "insufficient_data";
}

/// <summary>
/// Đầu vào của engine đề xuất macro, do service lấy từ GET /api/workout-suggestions/today (không tính lại).
/// </summary>
/// <param name="EnergyGoalKcal">Mục tiêu năng lượng hôm nay E; null nếu không tính được.</param>
/// <param name="EnergyGoalSource">daily_target | tdee_rule; null khi không có E.</param>
/// <param name="WeightKg">Cân nặng mới nhất; null nếu chưa có.</param>
/// <param name="ActivityLevel">activity_level đã lưu của người dùng.</param>
/// <param name="GoalType">goal_type đã lưu của người dùng.</param>
/// <param name="EnergyUnavailableReason">Lý do không có E (nếu nơi gọi biết), dùng làm hướng dẫn.</param>
public sealed record MacroRecommendationInput(
    decimal? EnergyGoalKcal,
    string? EnergyGoalSource,
    decimal? WeightKg,
    string? ActivityLevel,
    string? GoalType,
    string? EnergyUnavailableReason = null);

/// <summary>
/// Đề xuất mục tiêu protein, chất béo và tinh bột từ mục tiêu năng lượng E (F5, ADR 0007).
/// Hàm thuần: không đọc DB, không đọc đồng hồ, không ghi gì.
/// </summary>
public interface IMacroRecommendationEngine
{
    MacroRecommendationResponseDto Recommend(MacroRecommendationInput input);
}
