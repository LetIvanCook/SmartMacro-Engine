using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Services;

/// <summary>
/// Cài đặt <see cref="IAppClock"/> dựa trên <see cref="TimeProvider"/> (để test được bằng fake)
/// và <see cref="TimeZoneInfo"/>. Đây là nơi DUY NHẤT trong Services được phép đọc đồng hồ hệ thống.
/// </summary>
public sealed class AppClock : IAppClock
{
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";

    // Id Windows tương ứng, dùng khi môi trường không nhận id IANA (ví dụ Windows thiếu ICU).
    private const string WindowsFallbackTimeZoneId = "SE Asia Standard Time";

    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public AppClock(TimeProvider timeProvider, string? timeZoneId = null)
    {
        _timeProvider = timeProvider;
        _timeZone = ResolveTimeZone(string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId);
    }

    public DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public DateTime Now => TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone).DateTime;

    public DateOnly Today => DateOnly.FromDateTime(Now);

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException) when (id == DefaultTimeZoneId)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(WindowsFallbackTimeZoneId);
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new InvalidOperationException($"Cấu hình App:TimeZoneId không hợp lệ: '{id}'.", ex);
        }
    }
}
