using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Lấy E, cân nặng mới nhất, activity_level và goal_type đúng như GET /api/workout-suggestions/today
/// (gọi <see cref="IWorkoutSuggestionService"/>, không tính lại), rồi giao cho
/// <see cref="IMacroRecommendationEngine"/>. Chỉ đọc; không ghi gì vào DB.
/// </summary>
public class NutritionTargetService : INutritionTargetService
{
    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;
    private readonly IWorkoutSuggestionService _workoutSuggestionService;
    private readonly IMacroRecommendationEngine _engine;

    public NutritionTargetService(
        SmartMacroDbContext db,
        IAppClock clock,
        IWorkoutSuggestionService workoutSuggestionService,
        IMacroRecommendationEngine engine)
    {
        _db = db;
        _clock = clock;
        _workoutSuggestionService = workoutSuggestionService;
        _engine = engine;
    }

    /// <inheritdoc />
    public async Task<MacroRecommendationResponseDto> GetRecommendationAsync(long userId)
    {
        var today = _clock.Today;

        // WorkoutSuggestionService ném NotFoundException khi chưa có số đo nào. Kiểm tra trước để trả
        // "chưa đủ dữ liệu" thay vì 404, mà không lẫn với trường hợp không tìm thấy người dùng.
        var hasWeight = await _db.UserBodyMetrics
            .AsNoTracking()
            .AnyAsync(m => m.UserId == userId && m.RecordedDate <= today);

        if (!hasWeight)
        {
            return _engine.Recommend(new MacroRecommendationInput(
                EnergyGoalKcal: null,
                EnergyGoalSource: null,
                WeightKg: null,
                ActivityLevel: null,
                GoalType: null));
        }

        var suggestion = await _workoutSuggestionService.GetTodayAsync(userId);

        return _engine.Recommend(new MacroRecommendationInput(
            EnergyGoalKcal: suggestion.EnergyGoalKcal,
            EnergyGoalSource: suggestion.EnergyGoalSource,
            WeightKg: suggestion.Profile.WeightKg,
            ActivityLevel: suggestion.Profile.ActivityLevel,
            GoalType: suggestion.Profile.GoalType,
            EnergyUnavailableReason: suggestion.NotApplicableReason));
    }
}
