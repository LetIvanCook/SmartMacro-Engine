using AutoMapper;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Models;
using SmartMacro.Api.Profiles;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test biên múi giờ cho hành vi thật của service (không chỉ AppClock).
/// 16:59:59Z = 23:59:59 ngày 2026-12-05 giờ Việt Nam; 17:00:00Z = 00:00:00 ngày 2026-12-06.
/// </summary>
public class VietnamClockBoundaryTests : IDisposable
{
    private const string BeforeMidnightVn = "2026-12-05T16:59:59Z";
    private const string AfterMidnightVn = "2026-12-05T17:00:00Z";
    private static readonly DateOnly Dec5 = new(2026, 12, 5);
    private static readonly DateOnly Dec6 = new(2026, 12, 6);
    private static readonly DateOnly Dec7 = new(2026, 12, 7);

    private readonly SmartMacroDbContext _db;

    public VietnamClockBoundaryTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_VnClock_{Guid.NewGuid()}")
            .Options;
        _db = new SmartMacroDbContext(options);
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    private static AppClock ClockAt(string utc) => new(new FakeTimeProvider(DateTimeOffset.Parse(utc)));

    private async Task SeedFoodAsync()
    {
        _db.Foods.Add(new Food
        {
            FoodId = 10, FoodName = "Ức gà", KcalPer100g = 165m, ProteinGPer100g = 31m,
            CarbsGPer100g = 0m, FatGPer100g = 3.6m, Source = "test"
        });
        await _db.SaveChangesAsync();
    }

    // ── MealLogService ──────────────────────────────────────────────

    [Theory]
    [InlineData(BeforeMidnightVn, "2026-12-05")]
    [InlineData(AfterMidnightVn, "2026-12-06")]
    public async Task MealLog_Create_WithoutDate_UsesVietnamDate(string utc, string expectedDate)
    {
        await SeedFoodAsync();
        var sut = new MealLogService(_db, ClockAt(utc));

        var created = await sut.CreateMealLogAsync(1, new CreateMealLogRequestDto
        {
            MealSlot = "lunch", FoodId = 10, ConsumedGrams = 100m
        });

        var saved = await _db.MealLogs.SingleAsync(m => m.LogId == created.LogId);
        saved.LogDate.Should().Be(DateOnly.Parse(expectedDate));
    }

    [Theory]
    [InlineData(BeforeMidnightVn, "2026-12-05")]
    [InlineData(AfterMidnightVn, "2026-12-06")]
    public async Task MealLog_GetDaily_WithoutDate_UsesVietnamDate(string utc, string expectedDate)
    {
        var sut = new MealLogService(_db, ClockAt(utc));

        var result = await sut.GetDailyMealLogsAsync(1, null);

        result.Date.Should().Be(DateOnly.Parse(expectedDate));
    }

    [Fact]
    public async Task MealLog_ValidateLogDate_Dec7_RejectedBeforeMidnight_AcceptedAfter()
    {
        await SeedFoodAsync();
        var request = new CreateMealLogRequestDto { Date = Dec7, MealSlot = "lunch", FoodId = 10, ConsumedGrams = 100m };

        // Trước 00:00 VN: hôm nay = 12-05, tối đa cho phép = 12-06 → 12-07 bị từ chối.
        var before = new MealLogService(_db, ClockAt(BeforeMidnightVn));
        var act = async () => await before.CreateMealLogAsync(1, request);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tối đa 2026-12-06*");

        // Sau 00:00 VN: hôm nay = 12-06, tối đa cho phép = 12-07 → 12-07 hợp lệ.
        var after = new MealLogService(_db, ClockAt(AfterMidnightVn));
        var created = await after.CreateMealLogAsync(1, request);
        (await _db.MealLogs.SingleAsync(m => m.LogId == created.LogId)).LogDate.Should().Be(Dec7);
    }

    [Fact]
    public async Task MealLog_CreatedAt_IsUtc()
    {
        await SeedFoodAsync();
        var sut = new MealLogService(_db, ClockAt(AfterMidnightVn));

        var created = await sut.CreateMealLogAsync(1, new CreateMealLogRequestDto
        {
            MealSlot = "lunch", FoodId = 10, ConsumedGrams = 100m
        });

        (await _db.MealLogs.SingleAsync(m => m.LogId == created.LogId)).CreatedAt
            .Should().Be(new DateTime(2026, 12, 5, 17, 0, 0, DateTimeKind.Utc));
    }

    // ── DailyTargetService ──────────────────────────────────────────

    [Theory]
    [InlineData(BeforeMidnightVn, "2026-12-05")]
    [InlineData(AfterMidnightVn, "2026-12-06")]
    public async Task DailyTarget_GetToday_ReturnsTargetOfVietnamDate(string utc, string expectedDate)
    {
        _db.DailyTargets.Add(new DailyTarget { UserId = 1, TargetDate = Dec5, TargetKcal = 2000m, TargetProteinG = 100m, TargetCarbsG = 200m, TargetFatG = 60m });
        _db.DailyTargets.Add(new DailyTarget { UserId = 1, TargetDate = Dec6, TargetKcal = 2100m, TargetProteinG = 110m, TargetCarbsG = 210m, TargetFatG = 65m });
        await _db.SaveChangesAsync();
        var sut = new DailyTargetService(_db, ClockAt(utc));

        var today = await sut.GetTodayTargetAsync(1);

        today.TargetDate.Should().Be(DateOnly.Parse(expectedDate));
    }

    [Theory]
    [InlineData(BeforeMidnightVn, "2026-12-05")]
    [InlineData(AfterMidnightVn, "2026-12-06")]
    public async Task DailyTarget_Create_WithoutDate_UsesVietnamDate(string utc, string expectedDate)
    {
        var sut = new DailyTargetService(_db, ClockAt(utc));

        var created = await sut.CreateTargetAsync(1, new CreateDailyTargetRequestDto
        {
            TargetKcal = 2000m, TargetProteinG = 100m, TargetCarbsG = 200m, TargetFatG = 60m
        });

        created.TargetDate.Should().Be(DateOnly.Parse(expectedDate));
    }

    // ── InventoryService (so hạn dùng) ──────────────────────────────

    private InventoryService InventoryAt(string utc)
    {
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<SmartMacroMappingProfile>(),
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance).CreateMapper();
        return new InventoryService(_db, mapper, ClockAt(utc));
    }

    [Fact]
    public async Task Inventory_ExpiryDec5_AcceptedBeforeVietnamMidnight()
    {
        await SeedFoodAsync();

        var item = await InventoryAt(BeforeMidnightVn).AddItemAsync(1,
            new CreateInventoryItemRequestDto { FoodId = 10, QuantityGrams = 100m, ExpiryDate = Dec5 });

        item.ExpiryDate.Should().Be(Dec5);
    }

    [Fact]
    public async Task Inventory_ExpiryDec5_RejectedAfterVietnamMidnight()
    {
        await SeedFoodAsync();

        var act = async () => await InventoryAt(AfterMidnightVn).AddItemAsync(1,
            new CreateInventoryItemRequestDto { FoodId = 10, QuantityGrams = 100m, ExpiryDate = Dec5 });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*quá khứ*");
    }
}
