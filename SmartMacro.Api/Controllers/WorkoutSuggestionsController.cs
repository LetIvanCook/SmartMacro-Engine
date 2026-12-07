using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using System.Security.Claims;

namespace SmartMacro.Api.Controllers;

/// <summary>Gợi ý bài tập theo luật cho người dùng hiện tại. Ngày luôn lấy từ IAppClock.Today ở server.</summary>
[ApiController]
[Route("api/workout-suggestions")]
[Authorize]
public class WorkoutSuggestionsController : ControllerBase
{
    private readonly IWorkoutSuggestionService _workoutSuggestionService;

    public WorkoutSuggestionsController(IWorkoutSuggestionService workoutSuggestionService)
    {
        _workoutSuggestionService = workoutSuggestionService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>
    /// Gợi ý cho hôm nay. 200 kể cả khi status = not_applicable; 404 nếu chưa có số đo cơ thể nào.
    /// </summary>
    [HttpGet("today")]
    public async Task<ActionResult<WorkoutSuggestionResponseDto>> GetToday()
    {
        var userId = GetUserId();
        var result = await _workoutSuggestionService.GetTodayAsync(userId);
        return Ok(result);
    }
}
