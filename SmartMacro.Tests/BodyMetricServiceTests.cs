using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho BodyMetricService (S3-02): upsert số đo theo (user, ngày) và lấy số đo mới nhất.
/// Dùng EF Core InMemory (DB riêng mỗi test) và đồng hồ cố định 2026-12-07 giờ Việt Nam.
/// </summary>
public class BodyMetricServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    // 03:00 UTC = 10:00 giờ Việt Nam ngày 2026-12-07
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 7, 3, 0, 0, TimeSpan.Zero);

    private readonly SmartMacroDbContext _db;
    private readonly BodyMetricService _sut;

    public BodyMetricServiceTests()
    {
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase($"SmartMacro_BodyMetric_{Guid.NewGuid()}")
            .Options;

        _db = new SmartMacroDbContext(options);
        _sut = new BodyMetricService(_db, new AppClock(new FakeTimeProvider(FixedUtcNow)));
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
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

    private static BodyMetricUpsertRequestDto Request(decimal weightKg, decimal? heightCm = 175m)
        => new() { WeightKg = weightKg, HeightCm = heightCm };

    [Fact]
    public async Task Upsert_NewDate_CreatesRecord()
    {
        var result = await _sut.UpsertAsync(1, Today, Request(70m, 175m));

        result.RecordedDate.Should().Be(Today);
        result.WeightKg.Should().Be(70m);
        result.HeightCm.Should().Be(175m);

        var saved = await _db.UserBodyMetrics.SingleAsync();
        saved.UserId.Should().Be(1);
        saved.CreatedAt.Should().Be(FixedUtcNow.UtcDateTime);
        saved.BmrKcal.Should().BeNull("dự án không lưu BMR, chỉ tính khi đọc");
    }

    [Fact]
    public async Task Upsert_SameDateTwice_UpdatesTheSingleRecord_AndNullHeightClearsIt()
    {
        await _sut.UpsertAsync(1, Today, Request(70m, 175m));

        var result = await _sut.UpsertAsync(1, Today, Request(69.5m, null));

        result.WeightKg.Should().Be(69.5m);
        result.HeightCm.Should().BeNull();
        (await _db.UserBodyMetrics.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Upsert_FutureDate_ThrowsArgumentException()
    {
        var act = () => _sut.UpsertAsync(1, Today.AddDays(1), Request(70m));

        await act.Should().ThrowAsync<ArgumentException>();
        (await _db.UserBodyMetrics.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("20")]
    [InlineData("20.004")] // làm tròn 2 chữ số thành 20.00 nên vẫn bị chặn
    [InlineData("300.01")]
    [InlineData("0")]
    [InlineData("-70")]
    public async Task Upsert_WeightOutOfRange_ThrowsArgumentException(string weightKg)
    {
        var act = () => _sut.UpsertAsync(1, Today, Request(ParseDecimal(weightKg)));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("99.99")]
    [InlineData("250.01")]
    [InlineData("0")]
    public async Task Upsert_HeightOutOfRange_ThrowsArgumentException(string heightCm)
    {
        var act = () => _sut.UpsertAsync(1, Today, Request(70m, ParseDecimal(heightCm)));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("20.01", "100")]
    [InlineData("300", "250")]
    [InlineData("70", null)]
    public async Task Upsert_BoundaryValues_AreAccepted(string weightKg, string? heightCm)
    {
        var height = heightCm is null ? (decimal?)null : ParseDecimal(heightCm);

        var result = await _sut.UpsertAsync(1, Today.AddDays(-30), Request(ParseDecimal(weightKg), height));

        result.WeightKg.Should().Be(ParseDecimal(weightKg));
        result.HeightCm.Should().Be(height);
    }

    [Fact]
    public async Task GetLatest_ReturnsRecordWithMostRecentDate()
    {
        SeedMetric(1, Today.AddDays(-10), 72m, 175m);
        SeedMetric(1, Today.AddDays(-1), 71m, null);
        SeedMetric(1, Today.AddDays(-5), 71.5m, 175m);

        var result = await _sut.GetLatestAsync(1);

        result.RecordedDate.Should().Be(Today.AddDays(-1));
        result.WeightKg.Should().Be(71m);
        result.HeightCm.Should().BeNull("GET latest trả nguyên bản ghi mới nhất");
    }

    [Fact]
    public async Task GetLatest_NoRecords_ThrowsNotFoundException()
    {
        var act = () => _sut.GetLatestAsync(1);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task OtherUsersRecords_AreNeverReadOrChanged()
    {
        SeedMetric(1, Today, 70m, 175m);

        // Người dùng 2 chưa có số đo: không thấy số đo của người dùng 1
        var act = () => _sut.GetLatestAsync(2);
        await act.Should().ThrowAsync<NotFoundException>();

        // Người dùng 2 ghi cùng ngày: tạo bản ghi riêng, bản ghi của người dùng 1 giữ nguyên
        await _sut.UpsertAsync(2, Today, Request(55m, 160m));

        var user1 = await _sut.GetLatestAsync(1);
        user1.WeightKg.Should().Be(70m);
        user1.HeightCm.Should().Be(175m);

        var user2 = await _sut.GetLatestAsync(2);
        user2.WeightKg.Should().Be(55m);

        (await _db.UserBodyMetrics.CountAsync()).Should().Be(2);
    }

    private static decimal ParseDecimal(string value)
        => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
