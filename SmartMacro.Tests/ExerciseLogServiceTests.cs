using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Data;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho ExerciseLogService (F3, ADR 0006).
/// Đồng hồ cố định 2026-12-07 17:30 UTC = 2026-12-08 00:30 giờ Việt Nam.
/// Mã và MET lấy từ danh mục nhúng compendium_2024_adult_activities.json (12020 = 7,5 MET aerobic,
/// 02054 = 3,5 MET strength). Cân nặng trong test là dữ liệu giả lập.
/// </summary>
public class ExerciseLogServiceTests : IDisposable
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 17, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly VietnamToday = new(2026, 12, 8);
    private static readonly DateOnly UtcDate = new(2026, 12, 7);

    private const string Jogging = "12020";        // aerobic, 7.5 MET
    private const string WeightTraining = "02054"; // strength, 3.5 MET
    private const string Calisthenics = "02022";   // strength, 3.8 MET

    private readonly SmartMacroDbContext _db;
    private readonly ExerciseLogService _sut;

    public ExerciseLogServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_ExerciseLog_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        _sut = new ExerciseLogService(_db, new AppClock(new FakeTimeProvider(FixedUtcNow)), Compendium2024Data.Load());
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    private async Task AddWeightAsync(long userId, DateOnly date, decimal weightKg)
    {
        _db.UserBodyMetrics.Add(new UserBodyMetric { UserId = userId, RecordedDate = date, WeightKg = weightKg });
        await _db.SaveChangesAsync();
    }

    private static CreateCardioExerciseRequestDto Cardio(string? code = Jogging, int minutes = 30, DateOnly? date = null)
        => new() { CompendiumCode = code, DurationMinutes = minutes, LogDate = date };

    private static CreateStrengthExerciseRequestDto Strength(
        string? name = "Squat", List<ExerciseSetRequestDto>? sets = null, string? code = null, int? minutes = null, DateOnly? date = null)
        => new()
        {
            ExerciseName = name,
            Sets = sets ?? new List<ExerciseSetRequestDto> { new() { Reps = 10, WeightKg = 40m } },
            CompendiumCode = code,
            DurationMinutes = minutes,
            LogDate = date
        };

    // ── Danh mục ─────────────────────────────────────────────────────

    [Fact]
    public void GetActivities_ReturnsEmbeddedCompendiumCatalog()
    {
        var activities = _sut.GetActivities();

        activities.Should().HaveCount(Compendium2024Data.Load().Activities.Count);
        var jogging = activities.Single(a => a.CompendiumCode == Jogging);
        jogging.Met.Should().Be(7.5m);
        jogging.Category.Should().Be(ExerciseCategories.Aerobic);
        jogging.NameVi.Should().NotBeNullOrWhiteSpace();
    }

    // ── Cardio ───────────────────────────────────────────────────────

    [Fact]
    public async Task CreateCardio_WithWeight_StoresSnapshotAndNetMetKcal()
    {
        await AddWeightAsync(1, VietnamToday.AddDays(-3), 60m);

        var result = await _sut.CreateCardioAsync(1, Cardio(Jogging, 30));

        // (7,5 − 1) × 60 × 30/60 = 195
        result.EstimatedKcal.Should().Be(195m);
        result.KcalNote.Should().BeNull();
        result.Met.Should().Be(7.5m);
        result.BodyWeightKg.Should().Be(60m);
        result.ExerciseType.Should().Be(ExerciseTypes.Cardio);
        result.CompendiumCode.Should().Be(Jogging);
        result.ExerciseName.Should().Be("Chạy bộ nhẹ, tốc độ tự chọn");
        result.Sets.Should().BeEmpty();
        result.LogDate.Should().Be(VietnamToday);
        result.LogDate.Should().NotBe(UtcDate);

        var saved = await _db.ExerciseLogs.SingleAsync();
        saved.UserId.Should().Be(1);
        saved.EstimatedKcal.Should().Be(195m);
        saved.BodyWeightKg.Should().Be(60m);
        saved.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
    }

    [Fact]
    public async Task CreateCardio_UsesLatestWeightOnOrBeforeLogDate_NotLaterOnes()
    {
        var logDate = VietnamToday.AddDays(-5);
        await AddWeightAsync(1, logDate.AddDays(-10), 80m);
        await AddWeightAsync(1, logDate, 70m);
        await AddWeightAsync(1, logDate.AddDays(1), 50m); // sau ngày ghi: không dùng
        await AddWeightAsync(2, logDate, 100m);           // người khác: không dùng

        var result = await _sut.CreateCardioAsync(1, Cardio(Jogging, 60, logDate));

        result.BodyWeightKg.Should().Be(70m);
        result.EstimatedKcal.Should().Be(455m); // 6,5 × 70 × 1
    }

    [Fact]
    public async Task CreateCardio_WithoutWeight_SavesNullKcalWithNote()
    {
        await AddWeightAsync(1, VietnamToday, 70m); // chỉ có cân nặng sau ngày ghi

        var result = await _sut.CreateCardioAsync(1, Cardio(Jogging, 30, VietnamToday.AddDays(-1)));

        result.EstimatedKcal.Should().BeNull();
        result.BodyWeightKg.Should().BeNull();
        result.Met.Should().Be(7.5m);
        result.KcalNote.Should().Be(ExerciseLogService.NoBodyWeightNote);
        (await _db.ExerciseLogs.SingleAsync()).EstimatedKcal.Should().BeNull();
    }

    [Fact]
    public async Task CreateCardio_KcalIsSnapshot_NotRecalculatedWhenWeightChanges()
    {
        await AddWeightAsync(1, VietnamToday, 60m);
        await _sut.CreateCardioAsync(1, Cardio(Jogging, 30));

        var metric = await _db.UserBodyMetrics.SingleAsync();
        metric.WeightKg = 90m;
        await _db.SaveChangesAsync();

        var daily = await _sut.GetDailyAsync(1, null);
        daily.Items.Single().EstimatedKcal.Should().Be(195m);
        daily.Items.Single().BodyWeightKg.Should().Be(60m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(601)]
    public async Task CreateCardio_DurationOutOfRange_Throws(int minutes)
    {
        var act = () => _sut.CreateCardioAsync(1, Cardio(Jogging, minutes));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*1 đến 600*");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(600)]
    public async Task CreateCardio_DurationAtBounds_IsAccepted(int minutes)
    {
        var result = await _sut.CreateCardioAsync(1, Cardio(Jogging, minutes));
        result.DurationMinutes.Should().Be(minutes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("99999")]
    public async Task CreateCardio_MissingOrUnknownCode_Throws(string? code)
    {
        var act = () => _sut.CreateCardioAsync(1, Cardio(code));
        await act.Should().ThrowAsync<ArgumentException>();
        (await _db.ExerciseLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateCardio_StrengthCode_Throws()
    {
        var act = () => _sut.CreateCardioAsync(1, Cardio(WeightTraining));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Cardio*");
    }

    [Fact]
    public async Task CreateCardio_FutureDate_Throws()
    {
        var act = () => _sut.CreateCardioAsync(1, Cardio(date: VietnamToday.AddDays(1)));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
    }

    [Fact]
    public async Task CreateCardio_DateBefore2020_Throws()
    {
        var act = () => _sut.CreateCardioAsync(1, Cardio(date: new DateOnly(2019, 12, 31)));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── Strength ─────────────────────────────────────────────────────

    [Fact]
    public async Task CreateStrength_WithoutActivity_SavesSetsAndNullKcal()
    {
        await AddWeightAsync(1, VietnamToday, 70m);

        var result = await _sut.CreateStrengthAsync(1, Strength("  Đẩy ngực  ", new List<ExerciseSetRequestDto>
        {
            new() { Reps = 12, WeightKg = 40m },
            new() { Reps = 10, WeightKg = 45.5m },
            new() { Reps = 8, WeightKg = 0m }
        }));

        result.ExerciseType.Should().Be(ExerciseTypes.Strength);
        result.ExerciseName.Should().Be("Đẩy ngực");
        result.CompendiumCode.Should().BeNull();
        result.DurationMinutes.Should().BeNull();
        result.Met.Should().BeNull();
        result.BodyWeightKg.Should().BeNull();
        result.EstimatedKcal.Should().BeNull();
        result.KcalNote.Should().Be(ExerciseLogService.StrengthWithoutActivityNote);
        result.Sets.Select(s => (s.SetNumber, s.Reps, s.WeightKg)).Should().Equal(
            (1, 12, 40m), (2, 10, 45.5m), (3, 8, 0m));

        (await _db.ExerciseSets.CountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task CreateStrength_WithStrengthActivityAndMinutes_EstimatesKcal()
    {
        await AddWeightAsync(1, VietnamToday, 70m);

        var result = await _sut.CreateStrengthAsync(1, Strength(code: WeightTraining, minutes: 45));

        // (3,5 − 1) × 70 × 45/60 = 131,25
        result.EstimatedKcal.Should().Be(131.25m);
        result.Met.Should().Be(3.5m);
        result.CompendiumCode.Should().Be(WeightTraining);
        result.DurationMinutes.Should().Be(45);
        result.KcalNote.Should().BeNull();
    }

    [Fact]
    public async Task CreateStrength_WithActivityButNoWeight_NullKcalWithWeightNote()
    {
        var result = await _sut.CreateStrengthAsync(1, Strength(code: Calisthenics, minutes: 20));

        result.EstimatedKcal.Should().BeNull();
        result.Met.Should().Be(3.8m);
        result.KcalNote.Should().Be(ExerciseLogService.NoBodyWeightNote);
    }

    [Fact]
    public async Task CreateStrength_AerobicCode_Throws()
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(code: Jogging, minutes: 20));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*sức mạnh*");
    }

    [Theory]
    [InlineData(WeightTraining, null)]
    [InlineData(null, 30)]
    public async Task CreateStrength_CodeAndMinutesMustComeTogether(string? code, int? minutes)
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(code: code, minutes: minutes));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(601)]
    public async Task CreateStrength_DurationOutOfRange_Throws(int minutes)
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(code: WeightTraining, minutes: minutes));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateStrength_EmptyName_Throws(string? name)
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(name));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task CreateStrength_NameLength_150Accepted_151Rejected()
    {
        var ok = await _sut.CreateStrengthAsync(1, Strength(new string('a', 150)));
        ok.ExerciseName.Should().HaveLength(150);

        var act = () => _sut.CreateStrengthAsync(1, Strength(new string('a', 151)));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*150*");
    }

    [Fact]
    public async Task CreateStrength_SetCount_ZeroAnd21Rejected_20Accepted()
    {
        var none = () => _sut.CreateStrengthAsync(1, Strength(sets: new List<ExerciseSetRequestDto>()));
        await none.Should().ThrowAsync<ArgumentException>();

        var tooMany = () => _sut.CreateStrengthAsync(1, Strength(sets: Enumerable.Range(0, 21)
            .Select(_ => new ExerciseSetRequestDto { Reps = 5, WeightKg = 10m }).ToList()));
        await tooMany.Should().ThrowAsync<ArgumentException>();

        var ok = await _sut.CreateStrengthAsync(1, Strength(sets: Enumerable.Range(0, 20)
            .Select(_ => new ExerciseSetRequestDto { Reps = 5, WeightKg = 10m }).ToList()));
        ok.Sets.Should().HaveCount(20);
        ok.Sets.Last().SetNumber.Should().Be(20);
    }

    [Fact]
    public async Task CreateStrength_NullSets_Throws()
    {
        var request = Strength();
        request.Sets = null;
        var act = () => _sut.CreateStrengthAsync(1, request);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(101, 10)]
    [InlineData(10, -0.5)]
    [InlineData(10, 500.01)]
    public async Task CreateStrength_SetOutOfRange_Throws(int reps, double weightKg)
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(sets: new List<ExerciseSetRequestDto>
        {
            new() { Reps = 8, WeightKg = 20m },
            new() { Reps = reps, WeightKg = (decimal)weightKg }
        }));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Set 2*");
        (await _db.ExerciseLogs.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(100, 500)]
    public async Task CreateStrength_SetAtBounds_IsAccepted(int reps, double weightKg)
    {
        var result = await _sut.CreateStrengthAsync(1, Strength(sets: new List<ExerciseSetRequestDto>
        {
            new() { Reps = reps, WeightKg = (decimal)weightKg }
        }));
        result.Sets.Single().Reps.Should().Be(reps);
        result.Sets.Single().WeightKg.Should().Be((decimal)weightKg);
    }

    [Fact]
    public async Task CreateStrength_FutureDate_Throws()
    {
        var act = () => _sut.CreateStrengthAsync(1, Strength(date: VietnamToday.AddDays(1)));
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
    }

    // ── Xem theo ngày ───────────────────────────────────────────────

    [Fact]
    public async Task GetDaily_ReturnsOnlyOwnLogsOfThatDay_WithTotalOfNonNullKcal()
    {
        await AddWeightAsync(1, VietnamToday.AddDays(-1), 60m);
        await _sut.CreateCardioAsync(1, Cardio(Jogging, 30));                       // 195
        await _sut.CreateStrengthAsync(1, Strength("Squat"));                        // null
        await _sut.CreateStrengthAsync(1, Strength("Hít đất", code: Calisthenics, minutes: 10)); // 2,8 × 60 × 10/60 = 28
        await _sut.CreateCardioAsync(1, Cardio(Jogging, 30, VietnamToday.AddDays(-1))); // ngày khác
        await _sut.CreateCardioAsync(2, Cardio(Jogging, 30));                       // người khác

        var daily = await _sut.GetDailyAsync(1, null);

        daily.Date.Should().Be(VietnamToday);
        daily.Items.Should().HaveCount(3);
        daily.Items.Select(i => i.ExerciseName).Should().Equal("Chạy bộ nhẹ, tốc độ tự chọn", "Squat", "Hít đất");
        daily.TotalEstimatedKcal.Should().Be(223m);
        daily.Disclaimer.Should().Be(ExerciseLogService.Disclaimer);
        daily.Items[1].Sets.Should().ContainSingle();
    }

    [Fact]
    public async Task GetDaily_EmptyDay_ReturnsZeroTotal()
    {
        var daily = await _sut.GetDailyAsync(1, VietnamToday.AddDays(-2));

        daily.Items.Should().BeEmpty();
        daily.TotalEstimatedKcal.Should().Be(0m);
    }

    [Fact]
    public async Task GetDaily_FutureDate_Throws()
    {
        var act = () => _sut.GetDailyAsync(1, VietnamToday.AddDays(1));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── Ước tính ─────────────────────────────────────────────────────

    [Fact]
    public async Task Estimate_WithWeight_ReturnsKcalWithoutWriting()
    {
        await AddWeightAsync(1, VietnamToday, 60m);

        var result = await _sut.EstimateAsync(1, Jogging, 30, null);

        result.EstimatedKcal.Should().Be(195m);
        result.BodyWeightKg.Should().Be(60m);
        result.Met.Should().Be(7.5m);
        result.Date.Should().Be(VietnamToday);
        result.KcalNote.Should().BeNull();
        result.Disclaimer.Should().Be(ExerciseLogService.Disclaimer);
        (await _db.ExerciseLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Estimate_AcceptsStrengthCode()
    {
        await AddWeightAsync(1, VietnamToday, 70m);

        var result = await _sut.EstimateAsync(1, WeightTraining, 45, null);

        result.EstimatedKcal.Should().Be(131.25m);
    }

    [Fact]
    public async Task Estimate_WithoutWeight_ReturnsNullKcalWithNote()
    {
        var result = await _sut.EstimateAsync(1, Jogging, 30, null);

        result.EstimatedKcal.Should().BeNull();
        result.KcalNote.Should().Be(ExerciseLogService.NoBodyWeightNote);
    }

    [Theory]
    [InlineData(Jogging, null)]
    [InlineData(Jogging, 0)]
    [InlineData(Jogging, 601)]
    [InlineData(null, 30)]
    [InlineData("99999", 30)]
    public async Task Estimate_InvalidInput_Throws(string? code, int? minutes)
    {
        var act = () => _sut.EstimateAsync(1, code, minutes, null);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Estimate_FutureDate_Throws()
    {
        var act = () => _sut.EstimateAsync(1, Jogging, 30, VietnamToday.AddDays(1));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── Xóa ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_OwnStrengthLog_RemovesLogAndSets()
    {
        var created = await _sut.CreateStrengthAsync(1, Strength(sets: new List<ExerciseSetRequestDto>
        {
            new() { Reps = 5, WeightKg = 50m },
            new() { Reps = 5, WeightKg = 55m }
        }));

        await _sut.DeleteAsync(1, created.ExerciseLogId);

        (await _db.ExerciseLogs.CountAsync()).Should().Be(0);
        (await _db.ExerciseSets.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Delete_OtherUsersLog_ThrowsNotFound_AndKeepsIt()
    {
        var created = await _sut.CreateCardioAsync(2, Cardio());

        var act = () => _sut.DeleteAsync(1, created.ExerciseLogId);

        await act.Should().ThrowAsync<NotFoundException>();
        (await _db.ExerciseLogs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Delete_Missing_ThrowsNotFound()
    {
        var act = () => _sut.DeleteAsync(1, 12345);
        await act.Should().ThrowAsync<NotFoundException>();
    }
}
