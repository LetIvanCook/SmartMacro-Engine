using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

public interface IProgressService
{
    /// <summary>
    /// Tiến trình theo ngày của userId cho <paramref name="metric"/> (calories | macros | weight)
    /// trong <paramref name="days"/> ngày (7 | 30 | 90) kết thúc ở IAppClock.Today.
    /// Throws ArgumentException nếu metric hoặc days không hợp lệ.
    /// </summary>
    Task<ProgressResponseDto> GetProgressAsync(long userId, string? metric, int? days);
}
