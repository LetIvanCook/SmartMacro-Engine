using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho ProgressService (F1). EF Core InMemory (DB riêng mỗi test) và đồng hồ cố định.
/// Mặc định: 03:00 UTC = 10:00 giờ Việt Nam ngày 2026-12-07, nên khoảng 7 ngày là 2026-12-01..2026-12-07.
/// </summary>
public class ProgressServiceTests : IDisposable
{
    private const long UserA = 1;
    private const long UserB = 2;

    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 3, 0, 0, TimeSpan.Zero);

    private readonly SmartMacroDbContext _db;
    private readonly ProgressService _sut;
    private long _nextLogId = 1;

    public ProgressServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_Progress_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        _sut = new ProgressService(_db, ClockAt(FixedUtcNow));
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    private static AppClock ClockAt(DateTimeOffset utc) => new(new FakeTimeProvider(utc));

    private static DateOnly D(int day) => new(2026, 12, day);

    private void SeedLog(long userId, DateOnly date, decimal kcal, decimal protein = 0m, decimal carbs = 0m, decimal fat = 0m)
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
            ProteinGSnapshot = protein,
            CarbsGSnapshot = carbs,
            FatGSnapshot = fat,
            CreatedAt = FixedUtcNow.UtcDateTime
        });
    }

    private void SeedTarget(long userId, DateOnly date, decimal kcal, decimal protein = 100m, decimal carbs = 200m, decimal fat = 50m)
    {
        _db.DailyTargets.Add(new DailyTarget
        {
            UserId = userId,
            TargetDate = date,
            TargetKcal = kcal,
            TargetProteinG = protein,
            TargetCarbsG = carbs,
            TargetFatG = fat,
            CreatedAt = FixedUtcNow.UtcDateTime
        });
    }

    private void SeedWeight(long userId, DateOnly date, decimal weightKg)
    {
        _db.UserBodyMetrics.Add(new UserBodyMetric
        {
            UserId = userId,
            RecordedDate = date,
            WeightKg = weightKg,
            CreatedAt = FixedUtcNow.UtcDateTime
        });
    }

    private void SeedWater(long userId, DateOnly date, int amountMl)
    {
        _db.WaterLogs.Add(new WaterLog
        {
            UserId = userId,
            LogDate = date,
            AmountMl = amountMl,
            CreatedAt = FixedUtcNow.UtcDateTime
        });
    }

    private void SeedCheckin(long userId, DateOnly date, int? steps = null, int? sleepMinutes = null)
    {
        _db.DailyCheckins.Add(new DailyCheckin
        {
            UserId = userId,
            CheckinDate = date,
            Steps = steps,
            SleepMinutes = sleepMinutes,
            CreatedAt = FixedUtcNow.UtcDateTime,
            UpdatedAt = FixedUtcNow.UtcDateTime
        });
    }

    // ── Tham số ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("calorie")]
    [InlineData("water_ml")] // khóa series, không phải tên metric
    public async Task GetProgress_InvalidMetric_ThrowsArgumentException(string? metric)
    {
        var act = () => _sut.GetProgressAsync(UserA, metric, 7);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*calories, macros, weight, water, steps, sleep*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-7)]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(31)]
    [InlineData(365)]
    public async Task GetProgress_InvalidDays_ThrowsArgumentException(int? days)
    {
        var act = () => _sut.GetProgressAsync(UserA, "calories", days);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*7, 30, 90*");
    }

    [Theory]
    [InlineData("CALORIES", "calories")]
    [InlineData(" Macros ", "macros")]
    [InlineData("Weight", "weight")]
    [InlineData("WATER", "water")]
    [InlineData(" Steps ", "steps")]
    [InlineData("Sleep", "sleep")]
    public async Task GetProgress_MetricIsCaseInsensitive_AndNormalized(string metric, string expected)
    {
        var result = await _sut.GetProgressAsync(UserA, metric, 7);

        result.Metric.Should().Be(expected);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(90)]
    public async Task GetProgress_ReturnsOnePointPerDay_EndingToday(int days)
    {
        var result = await _sut.GetProgressAsync(UserA, "calories", days);

        result.Days.Should().Be(days);
        result.To.Should().Be(Today);
        result.From.Should().Be(Today.AddDays(-(days - 1)));
        var points = result.Series.Single().Points;
        points.Should().HaveCount(days);
        points.Select(p => p.Date).Should().Equal(Enumerable.Range(0, days).Select(i => result.From.AddDays(i)));
    }

    // ── Ngày theo giờ Việt Nam ───────────────────────────────────────

    [Theory]
    [InlineData("2026-12-05T16:59:59Z", "2026-12-05")] // 23:59:59 giờ Việt Nam ngày 05
    [InlineData("2026-12-05T17:00:00Z", "2026-12-06")] // 00:00:00 giờ Việt Nam ngày 06
    public async Task GetProgress_LastDayIsVietnamToday(string utc, string expectedTo)
    {
        SeedLog(UserA, D(6), 500m);
        await _db.SaveChangesAsync();
        var sut = new ProgressService(_db, ClockAt(DateTimeOffset.Parse(utc)));

        var result = await sut.GetProgressAsync(UserA, "calories", 7);

        var expected = DateOnly.Parse(expectedTo);
        result.To.Should().Be(expected);
        var last = result.Series.Single().Points[^1];
        last.Date.Should().Be(expected);
        last.Value.Should().Be(expected == D(6) ? 500m : null);
    }

    // ── Calories ─────────────────────────────────────────────────────

    [Fact]
    public async Task Calories_DayWithoutLogs_IsNull_ButDayWithZeroKcalIsZero()
    {
        SeedLog(UserA, D(3), 0m); // ví dụ chỉ uống nước: có nhật ký, tổng 0 kcal
        SeedLog(UserA, D(5), 400m);
        await _db.SaveChangesAsync();

        var points = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single().Points;

        points.Single(p => p.Date == D(2)).Value.Should().BeNull();
        points.Single(p => p.Date == D(3)).Value.Should().Be(0m);
        points.Single(p => p.Date == D(4)).Value.Should().BeNull();
        points.Single(p => p.Date == D(5)).Value.Should().Be(400m);
    }

    [Fact]
    public async Task Calories_SumsLogsOfSameDay()
    {
        SeedLog(UserA, D(4), 1200.25m);
        SeedLog(UserA, D(4), 899.80m);
        await _db.SaveChangesAsync();

        var points = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single().Points;

        points.Single(p => p.Date == D(4)).Value.Should().Be(2100.05m);
    }

    [Fact]
    public async Task Calories_EffectiveTargetPerDay_StepsAtEachTargetDate_AndIgnoresFutureTargets()
    {
        SeedTarget(UserA, D(3), 2000m);
        SeedTarget(UserA, D(5), 1800m);
        SeedTarget(UserA, D(8), 3000m); // sau To: không được dùng
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();

        series.Points.Select(p => p.Target).Should().Equal(null, null, 2000m, 2000m, 1800m, 1800m, 1800m);
        series.Target.Should().Be(1800m);
    }

    [Fact]
    public async Task Calories_TargetBeforeRange_AppliesFromFirstDay()
    {
        SeedTarget(UserA, new DateOnly(2026, 11, 1), 2200m);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();

        series.Points.Should().OnlyContain(p => p.Target == 2200m);
    }

    [Fact]
    public async Task Calories_Summary_ExcludesToday_AndCountsTargetsPerDay()
    {
        SeedTarget(UserA, D(3), 2000m);
        SeedTarget(UserA, D(5), 1800m);
        SeedLog(UserA, D(1), 1500m);  // chưa có mục tiêu: không vào mẫu số
        SeedLog(UserA, D(3), 1200m);
        SeedLog(UserA, D(3), 900m);   // 2100 / 2000: đạt
        SeedLog(UserA, D(4), 2300m);  // 2300 / 2000: không đạt
        SeedLog(UserA, D(6), 1800m);  // 1800 / 1800: đạt
        SeedLog(UserA, Today, 1000m); // hôm nay: có điểm nhưng không tính
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();

        series.Key.Should().Be("kcal");
        series.Unit.Should().Be("kcal");
        series.Points[^1].Value.Should().Be(1000m);
        series.Summary.Should().BeEquivalentTo(new ProgressSummaryDto
        {
            Average = 1925m, // (1500 + 2100 + 2300 + 1800) / 4
            DaysWithData = 4,
            DaysWithTarget = 3,
            DaysWithinTarget = 2,
            TolerancePercent = 10m,
            ExcludesToday = true
        });
    }

    [Fact]
    public async Task Calories_OnlyTodayHasData_SummaryIsEmpty()
    {
        SeedTarget(UserA, D(1), 2000m);
        SeedLog(UserA, Today, 2000m);
        await _db.SaveChangesAsync();

        var summary = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single().Summary;

        summary.Average.Should().BeNull();
        summary.DaysWithData.Should().Be(0);
        summary.DaysWithTarget.Should().Be(0);
        summary.DaysWithinTarget.Should().BeNull();
    }

    [Fact]
    public async Task Calories_WithoutAnyTarget_DaysWithinTargetIsNull()
    {
        SeedLog(UserA, D(2), 1500m);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();

        series.Target.Should().BeNull();
        series.Summary.DaysWithData.Should().Be(1);
        series.Summary.DaysWithTarget.Should().Be(0);
        series.Summary.DaysWithinTarget.Should().BeNull();
    }

    [Theory]
    [InlineData(2200, true)]
    [InlineData(1800, true)]
    [InlineData(2000, true)]
    [InlineData(2200.01, false)]
    [InlineData(1799.99, false)]
    public void IsWithinTolerance_UsesTenPercentOfTarget(decimal value, bool expected)
    {
        ProgressService.IsWithinTolerance(value, 2000m).Should().Be(expected);
    }

    [Fact]
    public async Task Calories_ExcludesOtherUsersData()
    {
        SeedLog(UserB, D(3), 2500m);
        SeedTarget(UserB, D(1), 2000m);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();

        series.Points.Should().OnlyContain(p => p.Value == null && p.Target == null);
        series.Summary.DaysWithData.Should().Be(0);
    }

    // ── Macros ───────────────────────────────────────────────────────

    [Fact]
    public async Task Macros_ReturnsProteinCarbsFat_WithPerDayTargets()
    {
        SeedTarget(UserA, D(2), 2000m, protein: 150m, carbs: 200m, fat: 60m);
        SeedLog(UserA, D(4), 600m, protein: 50.5m, carbs: 70m, fat: 20m);
        SeedLog(UserA, D(4), 900m, protein: 90m, carbs: 120m, fat: 30m);
        await _db.SaveChangesAsync();

        var result = await _sut.GetProgressAsync(UserA, "macros", 7);

        result.Series.Select(s => s.Key).Should().Equal("protein_g", "carbs_g", "fat_g");
        result.Series.Should().OnlyContain(s => s.Unit == "g");

        var protein = result.Series[0];
        protein.Points.Single(p => p.Date == D(4)).Value.Should().Be(140.5m);
        protein.Points.Single(p => p.Date == D(1)).Target.Should().BeNull();
        protein.Points.Single(p => p.Date == D(4)).Target.Should().Be(150m);
        protein.Summary.DaysWithinTarget.Should().Be(1); // 140,5 / 150: đạt

        var carbs = result.Series[1];
        carbs.Points.Single(p => p.Date == D(4)).Value.Should().Be(190m);
        carbs.Summary.DaysWithinTarget.Should().Be(1); // 190 / 200: đạt

        var fat = result.Series[2];
        fat.Points.Single(p => p.Date == D(4)).Value.Should().Be(50m);
        fat.Target.Should().Be(60m);
        fat.Summary.DaysWithinTarget.Should().Be(0); // 50 / 60: lệch 16,7%
        fat.Summary.ExcludesToday.Should().BeTrue();
    }

    [Fact]
    public async Task CaloriesAndMacros_MatchMealLogServiceDailySummary()
    {
        // Nhiều dòng lẻ mỗi ngày để kiểm tra cùng quy tắc cộng và làm tròn.
        SeedLog(UserA, D(2), 123.45m, 10.11m, 20.22m, 3.33m);
        SeedLog(UserA, D(2), 67.89m, 5.55m, 9.99m, 1.01m);
        SeedLog(UserA, D(5), 333.33m, 33.33m, 0.01m, 9.99m);
        SeedLog(UserA, D(5), 0.67m, 0.67m, 44.44m, 0.01m);
        SeedLog(UserA, D(5), 250m, 12.5m, 30m, 8.25m);
        SeedLog(UserA, Today, 512.34m, 41.2m, 55.5m, 12.12m);
        await _db.SaveChangesAsync();

        var clock = ClockAt(FixedUtcNow);
        var mealLogService = new MealLogService(_db, clock);
        var calories = (await _sut.GetProgressAsync(UserA, "calories", 7)).Series.Single();
        var macros = (await _sut.GetProgressAsync(UserA, "macros", 7)).Series;

        foreach (var date in new[] { D(2), D(5), Today })
        {
            var summary = await mealLogService.GetDailySummaryAsync(UserA, date);
            calories.Points.Single(p => p.Date == date).Value.Should().Be(summary.Consumed.Kcal);
            macros[0].Points.Single(p => p.Date == date).Value.Should().Be(summary.Consumed.ProteinG);
            macros[1].Points.Single(p => p.Date == date).Value.Should().Be(summary.Consumed.CarbsG);
            macros[2].Points.Single(p => p.Date == date).Value.Should().Be(summary.Consumed.FatG);
        }
    }

    // ── Weight ───────────────────────────────────────────────────────

    [Fact]
    public async Task Weight_PointsFromBodyMetrics_IncludesTodayInSummary_AndHasNoTarget()
    {
        SeedWeight(UserA, new DateOnly(2026, 11, 20), 80m); // ngoài khoảng
        SeedWeight(UserA, D(2), 71.5m);
        SeedWeight(UserA, D(4), 71m);
        SeedWeight(UserA, Today, 70.25m);
        SeedWeight(UserB, D(3), 90m);
        SeedTarget(UserA, D(1), 2000m); // mục tiêu kcal không áp vào cân nặng
        await _db.SaveChangesAsync();

        var result = await _sut.GetProgressAsync(UserA, "weight", 7);

        var series = result.Series.Single();
        series.Key.Should().Be("weight_kg");
        series.Unit.Should().Be("kg");
        series.Target.Should().BeNull();
        series.Points.Select(p => p.Value).Should().Equal(null, 71.5m, null, 71m, null, null, 70.25m);
        series.Points.Should().OnlyContain(p => p.Target == null);
        series.Summary.Should().BeEquivalentTo(new ProgressSummaryDto
        {
            Average = 70.92m, // (71,5 + 71 + 70,25) / 3 = 70,9166... → 70,92
            DaysWithData = 3,
            DaysWithTarget = 0,
            DaysWithinTarget = null,
            TolerancePercent = 10m,
            ExcludesToday = false
        });
    }

    // ── Nước (water_logs) ────────────────────────────────────────────

    [Fact]
    public async Task Water_SumsAllEntriesOfSameDay_AndDayWithoutEntriesIsNull()
    {
        SeedWater(UserA, D(2), 200);
        SeedWater(UserA, D(4), 250);
        SeedWater(UserA, D(4), 500);
        SeedWater(UserA, D(4), 330);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "water", 7)).Series.Single();

        series.Key.Should().Be("water_ml");
        series.Unit.Should().Be("ml");
        series.Points.Select(p => p.Value).Should().Equal(null, 200m, null, 1080m, null, null, null);
    }

    [Fact]
    public async Task Water_Summary_ExcludesToday_AndHasNoTarget()
    {
        SeedTarget(UserA, D(1), 2000m); // mục tiêu kcal không áp vào nước
        SeedWater(UserA, D(2), 1000);
        SeedWater(UserA, D(5), 1500);
        SeedWater(UserA, D(5), 500);
        SeedWater(UserA, Today, 300);   // hôm nay: có điểm nhưng không tính
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "water", 7)).Series.Single();

        series.Points[^1].Value.Should().Be(300m);
        series.Target.Should().BeNull();
        series.Points.Should().OnlyContain(p => p.Target == null);
        series.Summary.Should().BeEquivalentTo(new ProgressSummaryDto
        {
            Average = 1500m, // (1000 + 2000) / 2
            DaysWithData = 2,
            DaysWithTarget = 0,
            DaysWithinTarget = null,
            TolerancePercent = 10m,
            ExcludesToday = true
        });
    }

    // ── Bước chân (daily_checkins.steps) ─────────────────────────────

    [Fact]
    public async Task Steps_UsesCheckinValue_NullWithoutRowOrNullSteps_AndExcludesTodayFromSummary()
    {
        SeedTarget(UserA, D(1), 2000m);
        SeedCheckin(UserA, D(2), steps: 8000);
        SeedCheckin(UserA, D(3), steps: null, sleepMinutes: 400); // có dòng nhưng chưa nhập bước
        SeedCheckin(UserA, D(4), steps: 0);                       // nhập 0 khác với chưa nhập
        SeedCheckin(UserA, Today, steps: 3000);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "steps", 7)).Series.Single();

        series.Key.Should().Be("steps");
        series.Unit.Should().Be("bước");
        series.Target.Should().BeNull();
        series.Points.Select(p => p.Value).Should().Equal(null, 8000m, null, 0m, null, null, 3000m);
        series.Points.Should().OnlyContain(p => p.Target == null);
        series.Summary.Should().BeEquivalentTo(new ProgressSummaryDto
        {
            Average = 4000m, // (8000 + 0) / 2
            DaysWithData = 2,
            DaysWithTarget = 0,
            DaysWithinTarget = null,
            TolerancePercent = 10m,
            ExcludesToday = true
        });
    }

    // ── Giấc ngủ (daily_checkins.sleep_minutes) ──────────────────────

    [Fact]
    public async Task Sleep_ConvertsMinutesToHoursRoundedToTwoDecimals_NullWithoutRowOrNullMinutes()
    {
        SeedCheckin(UserA, D(2), sleepMinutes: 440);                  // 7,3333...
        SeedCheckin(UserA, D(3), sleepMinutes: 450);                  // 7,5
        SeedCheckin(UserA, D(4), sleepMinutes: 425);                  // 7,0833...
        SeedCheckin(UserA, D(5), sleepMinutes: 0);                    // nhập 0 khác với chưa nhập
        SeedCheckin(UserA, D(6), steps: 5000, sleepMinutes: null);
        SeedCheckin(UserA, Today, sleepMinutes: 421);                 // 7,0166...
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "sleep", 7)).Series.Single();

        series.Key.Should().Be("sleep_hours");
        series.Unit.Should().Be("giờ");
        series.Points.Select(p => p.Value).Should().Equal(null, 7.33m, 7.5m, 7.08m, 0m, null, 7.02m);
    }

    [Fact]
    public async Task Sleep_Summary_IncludesToday_AndHasNoTarget()
    {
        SeedTarget(UserA, D(1), 2000m);
        SeedCheckin(UserA, D(2), sleepMinutes: 420);
        SeedCheckin(UserA, Today, sleepMinutes: 480); // đêm qua đã ngủ xong: được tính
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, "sleep", 7)).Series.Single();

        series.Target.Should().BeNull();
        series.Points.Should().OnlyContain(p => p.Target == null);
        series.Summary.Should().BeEquivalentTo(new ProgressSummaryDto
        {
            Average = 7.5m, // (7 + 8) / 2
            DaysWithData = 2,
            DaysWithTarget = 0,
            DaysWithinTarget = null,
            TolerancePercent = 10m,
            ExcludesToday = false
        });
    }

    // ── Chung cho nước, bước chân, giấc ngủ ──────────────────────────

    [Theory]
    [InlineData("water", true, 0)]
    [InlineData("steps", true, 0)]
    [InlineData("sleep", false, 1)]
    public async Task DailyLogMetrics_OnlyTodayHasData_CountedOnlyForSleep(
        string metric, bool excludesToday, int daysWithData)
    {
        SeedWater(UserA, Today, 500);
        SeedCheckin(UserA, Today, steps: 4000, sleepMinutes: 450);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, metric, 7)).Series.Single();

        series.Points[^1].Value.Should().NotBeNull();
        series.Summary.ExcludesToday.Should().Be(excludesToday);
        series.Summary.DaysWithData.Should().Be(daysWithData);
        series.Summary.DaysWithinTarget.Should().BeNull();
    }

    [Theory]
    [InlineData("water")]
    [InlineData("steps")]
    [InlineData("sleep")]
    public async Task DailyLogMetrics_ExcludeOtherUsersAndDaysOutsideRange(string metric)
    {
        SeedWater(UserB, D(3), 900);
        SeedCheckin(UserB, D(3), steps: 9000, sleepMinutes: 500);
        SeedWater(UserA, new DateOnly(2026, 11, 30), 700);        // trước From (01/12)
        SeedCheckin(UserA, new DateOnly(2026, 11, 30), steps: 7000, sleepMinutes: 400);
        SeedWater(UserA, D(8), 700);                              // sau To (07/12)
        SeedCheckin(UserA, D(8), steps: 7000, sleepMinutes: 400);
        await _db.SaveChangesAsync();

        var series = (await _sut.GetProgressAsync(UserA, metric, 7)).Series.Single();

        series.Points.Should().HaveCount(7).And.OnlyContain(p => p.Value == null);
        series.Summary.DaysWithData.Should().Be(0);
        series.Summary.Average.Should().BeNull();
    }

    // ── ResolveEffectiveTargets ──────────────────────────────────────

    [Fact]
    public void ResolveEffectiveTargets_NoTargets_AllNull()
    {
        var dates = new[] { D(1), D(2), D(3) };

        var result = ProgressService.ResolveEffectiveTargets(dates, Array.Empty<(DateOnly, string)>());

        result.Values.Should().OnlyContain(v => v == null);
    }

    [Fact]
    public void ResolveEffectiveTargets_PicksLatestTargetOnOrBeforeEachDate()
    {
        var dates = new[] { D(1), D(2), D(3), D(4), D(5) };
        var targets = new[] { (D(2), "A"), (D(4), "B") };

        var result = ProgressService.ResolveEffectiveTargets(dates, targets);

        dates.Select(d => result[d]).Should().Equal(null, "A", "A", "B", "B");
    }
}
