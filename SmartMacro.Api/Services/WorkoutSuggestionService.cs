using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Data;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Nạp dữ liệu của người dùng cho ngày IAppClock.Today rồi giao cho <see cref="IWorkoutSuggestionEngine"/>:
/// hồ sơ (users), cân nặng mới nhất, chiều cao mới nhất khác null (user_body_metrics),
/// DailyTarget hôm nay và tổng kcal đã ăn. Hai giá trị cuối lấy qua
/// <see cref="IMealLogService.GetDailySummaryAsync"/> để cùng nguồn với GET /api/meal-logs/summary.
/// </summary>
public class WorkoutSuggestionService : IWorkoutSuggestionService
{
    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;
    private readonly IMealLogService _mealLogService;
    private readonly IWorkoutSuggestionEngine _engine;
    private readonly ExerciseActivityDataset _activities;

    public WorkoutSuggestionService(
        SmartMacroDbContext db,
        IAppClock clock,
        IMealLogService mealLogService,
        IWorkoutSuggestionEngine engine,
        ExerciseActivityDataset activities)
    {
        _db = db;
        _clock = clock;
        _mealLogService = mealLogService;
        _engine = engine;
        _activities = activities;
    }

    /// <inheritdoc />
    public async Task<WorkoutSuggestionResponseDto> GetTodayAsync(long userId)
    {
        var today = _clock.Today;

        var user = await _db.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new { u.DateOfBirth, u.BiologicalSex, u.ActivityLevel, u.GoalType })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Không tìm thấy người dùng.");

        var metrics = _db.UserBodyMetrics
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.RecordedDate <= today);

        var latestWeightKg = await metrics
            .OrderByDescending(m => m.RecordedDate)
            .Select(m => (decimal?)m.WeightKg)
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Chưa có số đo cơ thể nào. Hãy nhập cân nặng và chiều cao trước.");

        var latestHeightCm = await metrics
            .Where(m => m.HeightCm != null)
            .OrderByDescending(m => m.RecordedDate)
            .Select(m => m.HeightCm)
            .FirstOrDefaultAsync();

        var summary = await _mealLogService.GetDailySummaryAsync(userId, today);

        var input = new WorkoutSuggestionInput(
            Today: today,
            DateOfBirth: user.DateOfBirth,
            BiologicalSex: user.BiologicalSex,
            ActivityLevel: user.ActivityLevel,
            GoalType: user.GoalType,
            WeightKg: latestWeightKg,
            HeightCm: latestHeightCm,
            DailyTargetKcal: summary.Target?.TargetKcal,
            ConsumedKcal: summary.Consumed.Kcal,
            Activities: _activities.Activities);

        return _engine.Evaluate(input);
    }
}
