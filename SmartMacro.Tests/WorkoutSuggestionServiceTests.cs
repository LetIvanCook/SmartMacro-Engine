using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Data;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test WorkoutSuggestionService (S3-02): nạp hồ sơ, số đo, DailyTarget hôm nay và tổng kcal đã ăn
/// rồi chuyển cho engine. Dùng EF Core InMemory, MealLogService thật và đồng hồ cố định 2026-12-07.
/// </summary>
public class WorkoutSuggestionServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 3, 0, 0, TimeSpan.Zero);

    private readonly SmartMacroDbContext _db;
    private readonly WorkoutSuggestionService _sut;
    private long _nextLogId = 1;

    public WorkoutSuggestionServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_WorkoutSuggestion_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        var clock = new AppClock(new FakeTimeProvider(FixedUtcNow));

        _sut = new WorkoutSuggestionService(
            _db,
            clock,
            new MealLogService(_db, clock),
            new WorkoutSuggestionEngine(new EnergyCalculator()),
            Compendium2024Data.Load());
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    // Hồ sơ A: nam, 25 tuổi, moderate, cutting
    private void SeedUser(long userId)
    {
        _db.Users.Add(new User
        {
            UserId = userId,
            Email = $"user{userId}@test.com",
            PasswordHash = new string('x', 60),
            DateOfBirth = new DateOnly(2001, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    private void SeedMetric(long userId, DateOnly date, decimal weightKg, decimal? heightCm)
    {
        _db.UserBodyMetrics.Add(new UserBodyMetric
        {
            UserId = userId,
            RecordedDate = date,
            WeightKg = weightKg,
            HeightCm = heightCm,
            CreatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    private void SeedMealLog(long userId, DateOnly date, decimal kcal)
    {
        _db.MealLogs.Add(new MealLog
        {
            LogId = _nextLogId++,
            UserId = userId,
            FoodId = 1,
            LogDate = date,
            MealSlot = "Lunch",
            ConsumedGrams = 100m,
            KcalSnapshot = kcal,
            CreatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    private void SeedDailyTarget(long userId, DateOnly date, decimal kcal)
    {
        _db.DailyTargets.Add(new DailyTarget
        {
            UserId = userId,
            TargetDate = date,
            TargetKcal = kcal,
            TargetProteinG = 150m,
            TargetCarbsG = 200m,
            TargetFatG = 70m,
            CreatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task NoBodyMetrics_ThrowsNotFoundException()
    {
        SeedUser(1);

        var act = () => _sut.GetTodayAsync(1);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UnknownUser_ThrowsNotFoundException()
    {
        var act = () => _sut.GetTodayAsync(99);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task MetricsWithoutAnyHeight_ReturnsNotApplicable()
    {
        SeedUser(1);
        SeedMetric(1, Today, 70m, null);

        var result = await _sut.GetTodayAsync(1);

        result.Status.Should().Be(WorkoutSuggestionStatuses.NotApplicable);
        result.NotApplicableReason.Should().Contain("chiều cao");
        result.Profile.WeightKg.Should().Be(70m);
        result.Profile.HeightCm.Should().BeNull();
    }

    [Fact]
    public async Task UsesLatestWeight_AndLatestNonNullHeight_IgnoringFutureRows()
    {
        SeedUser(1);
        SeedMetric(1, Today.AddDays(-10), 80m, 175m);
        SeedMetric(1, Today.AddDays(-1), 70m, null);
        SeedMetric(1, Today.AddDays(1), 90m, 180m); // không thể tạo qua API; vẫn phải bị bỏ qua

        var result = await _sut.GetTodayAsync(1);

        result.Profile.WeightKg.Should().Be(70m);
        result.Profile.HeightCm.Should().Be(175m);
        result.BmrKcal.Should().Be(1673.75m);
    }

    [Fact]
    public async Task WithoutDailyTarget_UsesTdeeRule_AndSumsOnlyTodaysOwnMealLogs()
    {
        SeedUser(1);
        SeedMetric(1, Today, 70m, 175m);
        SeedMealLog(1, Today, 2000m);
        SeedMealLog(1, Today, 900m);
        SeedMealLog(1, Today.AddDays(-1), 500m); // hôm qua: không tính
        SeedMealLog(2, Today, 1000m);            // người khác: không tính

        var result = await _sut.GetTodayAsync(1);

        result.Date.Should().Be(Today);
        result.ConsumedKcal.Should().Be(2900m);
        result.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
        result.EnergyGoalKcal.Should().Be(2596.44m);
        result.GapKcal.Should().Be(303.56m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
    }

    [Fact]
    public async Task WithDailyTargetToday_UsesItAsEnergyGoal()
    {
        SeedUser(1);
        SeedMetric(1, Today, 70m, 175m);
        SeedDailyTarget(1, Today.AddDays(-1), 1800m); // hôm qua: không dùng
        SeedDailyTarget(1, Today, 2500m);
        SeedMealLog(1, Today, 2500m);

        var result = await _sut.GetTodayAsync(1);

        result.EnergyGoalSource.Should().Be(EnergyGoalSources.DailyTarget);
        result.EnergyGoalKcal.Should().Be(2500m);
        result.GapKcal.Should().Be(0m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.OnTarget);
    }
}
