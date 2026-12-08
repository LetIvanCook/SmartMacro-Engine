using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Data;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test NutritionTargetService (F5): E và cân nặng lấy đúng như WorkoutSuggestionService (service thật),
/// chỉ dữ liệu của người dùng được hỏi, và không ghi gì vào DB. EF Core InMemory, đồng hồ cố định 2026-12-07.
/// </summary>
public class NutritionTargetServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 3, 0, 0, TimeSpan.Zero);

    private readonly SmartMacroDbContext _db;
    private readonly WorkoutSuggestionService _workout;
    private readonly NutritionTargetService _sut;

    public NutritionTargetServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_NutritionTarget_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        var clock = new AppClock(new FakeTimeProvider(FixedUtcNow));

        _workout = new WorkoutSuggestionService(
            _db,
            clock,
            new MealLogService(_db, clock),
            new WorkoutSuggestionEngine(new EnergyCalculator()),
            Compendium2024Data.Load());

        _sut = new NutritionTargetService(_db, clock, _workout, new MacroRecommendationEngine());
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    // Nam, 25 tuổi (sinh 2001-06-15), mức vận động và mục tiêu tùy test.
    private void SeedUser(long userId, string activity = "moderate", string goal = "cutting")
    {
        _db.Users.Add(new User
        {
            UserId = userId,
            Email = $"user{userId}@test.com",
            PasswordHash = new string('x', 60),
            DateOfBirth = new DateOnly(2001, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = activity,
            GoalType = goal,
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

    private void SeedTarget(long userId, DateOnly date, decimal kcal)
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
    public async Task NoBodyMetric_ReturnsInsufficientData_InsteadOf404()
    {
        SeedUser(1);

        var r = await _sut.GetRecommendationAsync(1);

        r.Status.Should().Be(MacroRecommendationStatuses.InsufficientData);
        r.Message.Should().Be(MacroRecommendationConstants.MissingWeightMessage);
        r.ProteinG.Should().BeNull();
    }

    [Fact]
    public async Task WeightWithoutHeight_NoDailyTarget_ReturnsInsufficientData_WithWorkoutReason()
    {
        SeedUser(1);
        SeedMetric(1, Today, 70m, null);

        var r = await _sut.GetRecommendationAsync(1);

        r.Status.Should().Be(MacroRecommendationStatuses.InsufficientData);
        r.Message.Should().Contain("chiều cao");
        r.CarbsG.Should().BeNull();
    }

    [Fact]
    public async Task FullProfile_UsesSameEnergyGoalAndWeightAsWorkoutSuggestion()
    {
        SeedUser(1, activity: "moderate", goal: "cutting");
        SeedMetric(1, Today.AddDays(-3), 80m, 180m);
        SeedMetric(1, Today, 78m, null);

        var workout = await _workout.GetTodayAsync(1);
        var r = await _sut.GetRecommendationAsync(1);

        r.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.EnergyGoalKcal.Should().Be(workout.EnergyGoalKcal);
        r.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
        r.WeightKg.Should().Be(78m, "cân nặng mới nhất");
        r.ProteinGPerKg.Should().Be(2.0m, "moderate + cutting");
        r.ProteinG.Should().Be(156, "78 × 2,0 = 156 g");
    }

    [Fact]
    public async Task TodayDailyTarget_IsUsedAsEnergyGoal()
    {
        SeedUser(1, activity: "moderate", goal: "maintenance");
        SeedMetric(1, Today, 70m, 175m);
        SeedTarget(1, Today, 2500m);

        var r = await _sut.GetRecommendationAsync(1);

        // Khớp ca tính tay Moderate_Maintenance của engine: 112 / 69 / 357.
        r.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.EnergyGoalKcal.Should().Be(2500m);
        r.EnergyGoalSource.Should().Be(EnergyGoalSources.DailyTarget);
        r.ProteinG.Should().Be(112);
        r.FatG.Should().Be(69);
        r.CarbsG.Should().Be(357);
    }

    [Fact]
    public async Task OtherUsersData_IsNotUsed()
    {
        SeedUser(1);
        SeedUser(2, activity: "sedentary", goal: "maintenance");
        SeedMetric(1, Today, 80m, 180m);
        SeedTarget(1, Today, 3000m);

        var r2 = await _sut.GetRecommendationAsync(2);

        r2.Status.Should().Be(MacroRecommendationStatuses.InsufficientData, "user 2 chưa có số đo; số đo của user 1 không được dùng");
    }

    [Fact]
    public async Task DoesNotWriteAnything()
    {
        SeedUser(1);
        SeedMetric(1, Today, 70m, 175m);
        var targetsBefore = await _db.DailyTargets.CountAsync();
        var metricsBefore = await _db.UserBodyMetrics.CountAsync();

        await _sut.GetRecommendationAsync(1);

        (await _db.DailyTargets.CountAsync()).Should().Be(targetsBefore);
        (await _db.UserBodyMetrics.CountAsync()).Should().Be(metricsBefore);
        _db.ChangeTracker.HasChanges().Should().BeFalse();
    }
}
