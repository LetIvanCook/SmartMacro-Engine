using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

/// <summary>Nhật ký uống nước nhập tay (F2). Mọi thao tác lọc theo userId lấy từ JWT.</summary>
public interface IWaterLogService
{
    /// <summary>Thêm một lần uống. Ném ArgumentException nếu lượng nước hoặc ngày không hợp lệ.</summary>
    Task<WaterLogItemResponseDto> CreateAsync(long userId, CreateWaterLogRequestDto request);

    /// <summary>Các lần uống và tổng ml của một ngày (mặc định hôm nay). Ngày tương lai: ArgumentException.</summary>
    Task<DailyWaterLogsResponseDto> GetDailyAsync(long userId, DateOnly? date);

    /// <summary>Xóa một lần uống. Không tồn tại hoặc của người khác: NotFoundException.</summary>
    Task DeleteAsync(long userId, long waterLogId);
}
