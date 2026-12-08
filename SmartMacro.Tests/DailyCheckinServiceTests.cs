using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho DailyCheckinService (F2): bước chân và giờ ngủ, một dòng mỗi người mỗi ngày.
/// Đồng hồ cố định 2026-12-07 17:30 UTC = 2026-12-08 00:30 giờ Việt Nam.
/// </summary>
public class DailyCheckinServiceTests : IDisposable
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 17, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly VietnamToday = new(2026, 12, 8);
    private static readonly DateOnly UtcDate = new(2026, 12, 7);

    private readonly SmartMacroDbContext _db;
    private readonly FakeTimeProvider _time;
    private readonly DailyCheckinService _sut;

    public DailyCheckinServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_DailyCheckin_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        _time = new FakeTimeProvider(FixedUtcNow);
        _sut = new DailyCheckinService(_db, new AppClock(_time));
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    private static DailyCheckinUpsertRequestDto Request(int? steps, int? sleepMinutes)
        => new() { Steps = steps, SleepMinutes = sleepMinutes };

    // ── Xem ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_WithoutDate_UsesVietnamToday_AndReturnsNullsWhenNothingSaved()
    {
        var result = await _sut.GetAsync(1, null);

        result.Date.Should().Be(VietnamToday);
        result.Steps.Should().BeNull();
        result.SleepMinutes.Should().BeNull();
    }

    [Fact]
    public async Task Get_ReturnsOnlyOwnRowOfThatDate()
    {
        await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));
        await _sut.UpsertAsync(2, VietnamToday, Request(1000, 300));
        await _sut.UpsertAsync(1, UtcDate, Request(5000, 360));

        var result = await _sut.GetAsync(1, VietnamToday);

        result.Steps.Should().Be(8000);
        result.SleepMinutes.Should().Be(420);
    }

    [Fact]
    public async Task Get_FutureDate_ThrowsArgumentException()
    {
        var act = () => _sut.GetAsync(1, VietnamToday.AddDays(1));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
    }

    // ── Upsert ───────────────────────────────────────────────────────

    [Fact]
    public async Task Upsert_VietnamToday_IsAllowed_EvenThoughUtcDateIsYesterday()
    {
        var result = await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));

        result.Date.Should().Be(VietnamToday);
        result.Steps.Should().Be(8000);
        result.SleepMinutes.Should().Be(420);

        var saved = await _db.DailyCheckins.SingleAsync();
        saved.UserId.Should().Be(1);
        saved.CheckinDate.Should().Be(VietnamToday);
        saved.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
        saved.UpdatedAt.Should().Be(FixedUtcNow.UtcDateTime);
    }

    [Fact]
    public async Task Upsert_FutureDate_ThrowsArgumentException()
    {
        var act = () => _sut.UpsertAsync(1, VietnamToday.AddDays(1), Request(8000, 420));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
        (await _db.DailyCheckins.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Upsert_BeforeMinDate_ThrowsArgumentException()
    {
        var act = () => _sut.UpsertAsync(1, new DateOnly(2019, 12, 31), Request(8000, 420));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*2020-01-01*");
    }

    [Fact]
    public async Task Upsert_ExistingDate_OverwritesSameRow_AndUpdatesUpdatedAt()
    {
        await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));
        var later = FixedUtcNow.AddHours(2);
        _time.SetUtcNow(later);

        var result = await _sut.UpsertAsync(1, VietnamToday, Request(9500, 400));

        result.Steps.Should().Be(9500);
        result.SleepMinutes.Should().Be(400);
        var saved = await _db.DailyCheckins.SingleAsync();
        saved.Steps.Should().Be(9500);
        saved.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
        saved.UpdatedAt.Should().Be(later.UtcDateTime);
    }

    [Fact]
    public async Task Upsert_OneFieldNull_WritesNullForThatField()
    {
        await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));

        var result = await _sut.UpsertAsync(1, VietnamToday, Request(8000, null));

        result.Steps.Should().Be(8000);
        result.SleepMinutes.Should().BeNull();
        (await _db.DailyCheckins.SingleAsync()).SleepMinutes.Should().BeNull();
    }

    [Fact]
    public async Task Upsert_BothNull_ClearsExistingDay_AndSucceeds()
    {
        await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));

        var result = await _sut.UpsertAsync(1, VietnamToday, Request(null, null));

        result.Date.Should().Be(VietnamToday);
        result.Steps.Should().BeNull();
        result.SleepMinutes.Should().BeNull();

        var saved = await _db.DailyCheckins.SingleAsync();
        saved.Steps.Should().BeNull();
        saved.SleepMinutes.Should().BeNull();

        var read = await _sut.GetAsync(1, VietnamToday);
        read.Steps.Should().BeNull();
        read.SleepMinutes.Should().BeNull();
    }

    [Fact]
    public async Task Upsert_BothNull_WithoutExistingRow_DoesNotCreateEmptyRow()
    {
        var result = await _sut.UpsertAsync(1, VietnamToday, Request(null, null));

        result.Date.Should().Be(VietnamToday);
        result.Steps.Should().BeNull();
        result.SleepMinutes.Should().BeNull();
        (await _db.DailyCheckins.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Upsert_SameDateForTwoUsers_KeepsSeparateRows()
    {
        await _sut.UpsertAsync(1, VietnamToday, Request(8000, 420));
        await _sut.UpsertAsync(2, VietnamToday, Request(3000, 300));

        (await _db.DailyCheckins.CountAsync()).Should().Be(2);
        (await _sut.GetAsync(1, VietnamToday)).Steps.Should().Be(8000);
        (await _sut.GetAsync(2, VietnamToday)).Steps.Should().Be(3000);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100000, 1440)]
    public async Task Upsert_ValuesAtBoundary_AreAccepted(int steps, int sleepMinutes)
    {
        var result = await _sut.UpsertAsync(1, VietnamToday, Request(steps, sleepMinutes));

        result.Steps.Should().Be(steps);
        result.SleepMinutes.Should().Be(sleepMinutes);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100001)]
    public async Task Upsert_StepsOutOfRange_ThrowsArgumentException(int steps)
    {
        var act = () => _sut.UpsertAsync(1, VietnamToday, Request(steps, 420));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*bước chân*");
        (await _db.DailyCheckins.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1441)]
    public async Task Upsert_SleepOutOfRange_ThrowsArgumentException(int sleepMinutes)
    {
        var act = () => _sut.UpsertAsync(1, VietnamToday, Request(8000, sleepMinutes));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*ngủ*");
        (await _db.DailyCheckins.CountAsync()).Should().Be(0);
    }
}
