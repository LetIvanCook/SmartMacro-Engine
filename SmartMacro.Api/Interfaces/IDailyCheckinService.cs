using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

/// <summary>Bước chân và giờ ngủ nhập tay (F2), một dòng mỗi người mỗi ngày.</summary>
public interface IDailyCheckinService
{
    /// <summary>Dữ liệu của một ngày (mặc định hôm nay). Chưa nhập thì trả null ở cả hai trường.</summary>
    Task<DailyCheckinResponseDto> GetAsync(long userId, DateOnly? date);

    /// <summary>Tạo hoặc ghi đè dữ liệu của một ngày. Ném ArgumentException nếu giá trị hoặc ngày không hợp lệ.</summary>
    Task<DailyCheckinResponseDto> UpsertAsync(long userId, DateOnly date, DailyCheckinUpsertRequestDto request);
}
