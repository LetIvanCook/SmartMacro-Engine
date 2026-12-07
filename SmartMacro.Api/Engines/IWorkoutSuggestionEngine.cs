using SmartMacro.Api.Data;
using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Engines;

/// <summary>Trạng thái của kết quả gợi ý.</summary>
public static class WorkoutSuggestionStatuses
{
    public const string OnTarget = "on_target";
    public const string Surplus = "surplus";
    public const string BelowTarget = "below_target";
    public const string NotApplicable = "not_applicable";
}

/// <summary>Nguồn của mục tiêu năng lượng E.</summary>
public static class EnergyGoalSources
{
    /// <summary>E = TargetKcal của DailyTarget hôm nay.</summary>
    public const string DailyTarget = "daily_target";

    /// <summary>E tính từ TDEE theo goal_type (cutting: TDEE − 500; maintenance, bulking: TDEE).</summary>
    public const string TdeeRule = "tdee_rule";
}

/// <summary>
/// Đầu vào của engine, do service nạp từ DB. Chuỗi hồ sơ để nguyên giá trị đã lưu; engine tự kiểm tra.
/// </summary>
/// <param name="Today">Ngày nghiệp vụ (IAppClock.Today).</param>
/// <param name="WeightKg">Cân nặng mới nhất.</param>
/// <param name="HeightCm">Chiều cao mới nhất khác null, hoặc null nếu chưa từng nhập.</param>
/// <param name="DailyTargetKcal">TargetKcal của DailyTarget hôm nay, nếu có.</param>
/// <param name="ConsumedKcal">Tổng KcalSnapshot nhật ký bữa ăn hôm nay (C).</param>
/// <param name="Activities">Danh sách hoạt động có MET (2024 Adult Compendium).</param>
public sealed record WorkoutSuggestionInput(
    DateOnly Today,
    DateOnly DateOfBirth,
    string? BiologicalSex,
    string? ActivityLevel,
    string? GoalType,
    decimal WeightKg,
    decimal? HeightCm,
    decimal? DailyTargetKcal,
    decimal ConsumedKcal,
    IReadOnlyList<ExerciseActivity> Activities);

/// <summary>
/// Luật gợi ý bài tập R0–R7 (xem docs/decisions/0002-workout-suggestions.md). Hàm thuần:
/// không đọc DB, không đọc đồng hồ hệ thống.
/// </summary>
public interface IWorkoutSuggestionEngine
{
    WorkoutSuggestionResponseDto Evaluate(WorkoutSuggestionInput input);
}
