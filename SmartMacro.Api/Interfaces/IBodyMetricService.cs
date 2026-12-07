using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

public interface IBodyMetricService
{
    /// <summary>
    /// Bản ghi số đo có ngày mới nhất (tính đến IAppClock.Today) của userId.
    /// Throws NotFoundException nếu người dùng chưa có bản ghi nào.
    /// </summary>
    Task<BodyMetricResponseDto> GetLatestAsync(long userId);

    /// <summary>
    /// Tạo hoặc cập nhật số đo của userId cho ngày <paramref name="date"/> (khóa duy nhất (user_id, recorded_date)).
    /// Throws ArgumentException nếu date &gt; hôm nay, cân nặng ngoài (20, 300] hoặc chiều cao ngoài [100, 250].
    /// </summary>
    Task<BodyMetricResponseDto> UpsertAsync(long userId, DateOnly date, BodyMetricUpsertRequestDto request);
}
