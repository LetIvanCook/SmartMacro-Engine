using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho WaterLogService (F2): thêm, xem theo ngày, xóa lần uống nước.
/// Đồng hồ cố định 2026-12-07 17:30 UTC = 2026-12-08 00:30 giờ Việt Nam, để kiểm "hôm nay" theo giờ Việt Nam
/// khác với ngày UTC.
/// </summary>
public class WaterLogServiceTests : IDisposable
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 17, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly VietnamToday = new(2026, 12, 8);
    private static readonly DateOnly UtcDate = new(2026, 12, 7);

    private readonly SmartMacroDbContext _db;
    private readonly WaterLogService _sut;

    public WaterLogServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_WaterLog_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        _sut = new WaterLogService(_db, new AppClock(new FakeTimeProvider(FixedUtcNow)));
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
    }

    private static CreateWaterLogRequestDto Request(int amountMl, DateOnly? logDate = null)
        => new() { AmountMl = amountMl, LogDate = logDate };

    // ── Thêm ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithoutDate_UsesVietnamToday_NotUtcDate()
    {
        var result = await _sut.CreateAsync(1, Request(250));

        result.LogDate.Should().Be(VietnamToday);
        result.LogDate.Should().NotBe(UtcDate);
        result.AmountMl.Should().Be(250);
        result.WaterLogId.Should().BePositive();

        var saved = await _db.WaterLogs.SingleAsync();
        saved.UserId.Should().Be(1);
        saved.LogDate.Should().Be(VietnamToday);
        saved.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtAsUtc()
    {
        var result = await _sut.CreateAsync(1, Request(250));

        result.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        result.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
    }

    [Fact]
    public async Task Create_ExplicitPastDate_IsSaved()
    {
        var past = new DateOnly(2026, 12, 1);

        var result = await _sut.CreateAsync(1, Request(500, past));

        result.LogDate.Should().Be(past);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5000)]
    public async Task Create_AmountAtBoundary_IsAccepted(int amountMl)
    {
        var result = await _sut.CreateAsync(1, Request(amountMl));

        result.AmountMl.Should().Be(amountMl);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(5001)]
    public async Task Create_AmountOutOfRange_ThrowsArgumentException(int amountMl)
    {
        var act = () => _sut.CreateAsync(1, Request(amountMl));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*1 đến 5000 ml*");
        (await _db.WaterLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_FutureDate_ThrowsArgumentException()
    {
        var act = () => _sut.CreateAsync(1, Request(250, VietnamToday.AddDays(1)));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
        (await _db.WaterLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Create_BeforeMinDate_ThrowsArgumentException()
    {
        var act = () => _sut.CreateAsync(1, Request(250, new DateOnly(2019, 12, 31)));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*2020-01-01*");
    }

    // ── Xem theo ngày ────────────────────────────────────────────────

    [Fact]
    public async Task GetDaily_ReturnsOnlyOwnItemsOfThatDate_WithTotal_InCreationOrder()
    {
        _db.WaterLogs.AddRange(
            new WaterLog { UserId = 1, LogDate = VietnamToday, AmountMl = 500, CreatedAt = new DateTime(2026, 12, 7, 18, 0, 0) },
            new WaterLog { UserId = 1, LogDate = VietnamToday, AmountMl = 250, CreatedAt = new DateTime(2026, 12, 7, 17, 0, 0) },
            new WaterLog { UserId = 1, LogDate = UtcDate, AmountMl = 1000, CreatedAt = new DateTime(2026, 12, 7, 1, 0, 0) },
            new WaterLog { UserId = 2, LogDate = VietnamToday, AmountMl = 700, CreatedAt = new DateTime(2026, 12, 7, 17, 0, 0) });
        await _db.SaveChangesAsync();

        var result = await _sut.GetDailyAsync(1, null);

        result.Date.Should().Be(VietnamToday);
        result.TotalMl.Should().Be(750);
        result.Items.Select(i => i.AmountMl).Should().Equal(250, 500);
    }

    [Fact]
    public async Task GetDaily_NoItems_ReturnsZeroTotalAndEmptyList()
    {
        var result = await _sut.GetDailyAsync(1, new DateOnly(2026, 12, 1));

        result.Date.Should().Be(new DateOnly(2026, 12, 1));
        result.TotalMl.Should().Be(0);
        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task GetDaily_FutureDate_ThrowsArgumentException()
    {
        var act = () => _sut.GetDailyAsync(1, VietnamToday.AddDays(1));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*tương lai*");
    }

    // ── Xóa ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_OwnItem_RemovesIt()
    {
        var created = await _sut.CreateAsync(1, Request(250));

        await _sut.DeleteAsync(1, created.WaterLogId);

        (await _db.WaterLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Delete_OtherUsersItem_ThrowsNotFound_AndKeepsIt()
    {
        var created = await _sut.CreateAsync(2, Request(250));

        var act = () => _sut.DeleteAsync(1, created.WaterLogId);

        await act.Should().ThrowAsync<NotFoundException>();
        (await _db.WaterLogs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Delete_MissingItem_ThrowsNotFound()
    {
        var act = () => _sut.DeleteAsync(1, 999);

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
