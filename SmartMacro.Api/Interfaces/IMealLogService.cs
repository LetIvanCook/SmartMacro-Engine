using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

/// <summary>
/// Hợp đồng nghiệp vụ cho nhật ký bữa ăn (Meal Log) và tổng hợp macro theo ngày.
/// </summary>
public interface IMealLogService
{
    /// <summary>Lấy danh sách bữa ăn theo ngày của người dùng, gom theo 4 bữa chuẩn.</summary>
    Task<DailyMealLogsResponseDto> GetDailyMealLogsAsync(long userId, DateOnly? date);

    /// <summary>Lấy tổng hợp macro đã ăn trong ngày so với mục tiêu DailyTargets.</summary>
    Task<DailyMacroSummaryResponseDto> GetDailySummaryAsync(long userId, DateOnly? date);

    /// <summary>Thêm một món ăn vào bữa và lưu snapshot macro tại thời điểm ghi.</summary>
    Task<MealLogItemResponseDto> CreateMealLogAsync(long userId, CreateMealLogRequestDto request);

    /// <summary>Cập nhật khối lượng/bữa/ghi chú của một món ăn và tính lại snapshot macro.</summary>
    Task<MealLogItemResponseDto> UpdateMealLogAsync(long userId, long logId, UpdateMealLogRequestDto request);

    /// <summary>Xóa một món ăn khỏi nhật ký bữa ăn (chỉ chủ sở hữu mới xóa được).</summary>
    Task DeleteMealLogAsync(long userId, long logId);

    /// <summary>Xóa toàn bộ món ăn thuộc một bữa trong ngày cụ thể.</summary>
    Task DeleteMealSlotAsync(long userId, DateOnly date, string mealSlot);
}
