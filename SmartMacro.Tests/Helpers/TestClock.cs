using SmartMacro.Api.Services;

namespace SmartMacro.Tests.Helpers;

/// <summary>
/// Đồng hồ thật theo giờ Việt Nam cho test không cần cố định thời điểm.
/// Dùng chung với service để "hôm nay" trong test luôn khớp "hôm nay" của service, bất kể múi giờ máy chạy test.
/// </summary>
public static class TestClock
{
    public static AppClock System { get; } = new(TimeProvider.System);

    public static DateOnly Today => System.Today;
}
