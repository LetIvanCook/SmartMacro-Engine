using FluentAssertions;
using SmartMacro.Api.Services;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

public class AppClockTests
{
    private static AppClock At(string utc, string? tz = null) =>
        new(new FakeTimeProvider(DateTimeOffset.Parse(utc)), tz);

    [Fact]
    public void Today_JustBeforeVietnamMidnight_IsStillSameDay()
    {
        // 16:59:59Z = 23:59:59 giờ Việt Nam
        At("2026-12-05T16:59:59Z").Today.Should().Be(new DateOnly(2026, 12, 5));
    }

    [Fact]
    public void Today_AtVietnamMidnight_IsNextDay()
    {
        // 17:00:00Z = 00:00:00 ngày kế tiếp giờ Việt Nam
        At("2026-12-05T17:00:00Z").Today.Should().Be(new DateOnly(2026, 12, 6));
    }

    [Fact]
    public void Now_IsUtcPlusSeven_AndUtcNowIsUnchanged()
    {
        var clock = At("2026-12-05T17:00:00Z");
        clock.Now.Should().Be(new DateTime(2026, 12, 6, 0, 0, 0));
        clock.UtcNow.Should().Be(new DateTime(2026, 12, 5, 17, 0, 0, DateTimeKind.Utc));
        clock.UtcNow.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void TimeZoneId_CanBeOverridden()
    {
        // 17:00Z là 12:00 cùng ngày ở UTC-5 (New York mùa đông)
        At("2026-12-05T17:00:00Z", "America/New_York").Today.Should().Be(new DateOnly(2026, 12, 5));
    }

    [Fact]
    public void InvalidTimeZoneId_ThrowsClearError()
    {
        var act = () => At("2026-12-05T17:00:00Z", "Not/AZone");
        act.Should().Throw<InvalidOperationException>().WithMessage("*App:TimeZoneId*");
    }
}
