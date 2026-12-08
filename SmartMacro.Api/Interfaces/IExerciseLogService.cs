using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

/// <summary>
/// Nhật ký bài tập Cardio và Strength (F3, ADR 0006). Mọi thao tác theo userId lấy từ JWT.
/// Chỉ ghi lại và hiển thị; kcal ước tính không ảnh hưởng mục tiêu năng lượng hay gợi ý tập luyện.
/// </summary>
public interface IExerciseLogService
{
    /// <summary>Danh mục hoạt động Compendium có sẵn, theo thứ tự trong file nguồn.</summary>
    IReadOnlyList<ExerciseActivityResponseDto> GetActivities();

    /// <summary>Ước tính kcal cho một hoạt động và số phút, không ghi DB. Dữ liệu sai: ArgumentException (400).</summary>
    Task<ExerciseKcalEstimateResponseDto> EstimateAsync(long userId, string? compendiumCode, int? durationMinutes, DateOnly? date);

    /// <summary>Ghi một bài Cardio. Dữ liệu sai: ArgumentException (400).</summary>
    Task<ExerciseLogItemResponseDto> CreateCardioAsync(long userId, CreateCardioExerciseRequestDto request);

    /// <summary>Ghi một bài Strength kèm các set. Dữ liệu sai: ArgumentException (400).</summary>
    Task<ExerciseLogItemResponseDto> CreateStrengthAsync(long userId, CreateStrengthExerciseRequestDto request);

    /// <summary>Các bài đã ghi trong ngày (mặc định hôm nay, không nhận ngày tương lai).</summary>
    Task<DailyExerciseLogsResponseDto> GetDailyAsync(long userId, DateOnly? date);

    /// <summary>Xóa một bài. Của người khác hoặc không tồn tại: NotFoundException (404).</summary>
    Task DeleteAsync(long userId, long exerciseLogId);
}
