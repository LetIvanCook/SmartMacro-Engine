using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Interfaces;

public interface IWorkoutSuggestionService
{
    /// <summary>
    /// Gợi ý bài tập cho ngày IAppClock.Today của userId (luật R0–R7).
    /// Throws NotFoundException nếu người dùng không tồn tại hoặc chưa có bản ghi số đo nào.
    /// Có số đo nhưng thiếu dữ liệu khác thì trả 200 với status not_applicable.
    /// </summary>
    Task<WorkoutSuggestionResponseDto> GetTodayAsync(long userId);
}
