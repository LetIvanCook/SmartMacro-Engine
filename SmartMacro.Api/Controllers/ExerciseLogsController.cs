using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

/// <summary>
/// Nhật ký bài tập Cardio và Strength của người dùng hiện tại (F3, ADR 0006). Không có userId trong URL.
/// kcal ước tính chỉ để tham khảo, không ảnh hưởng gợi ý tập luyện.
/// </summary>
[ApiController]
[Route("api/exercise-logs")]
[Authorize]
public class ExerciseLogsController : ControllerBase
{
    private readonly IExerciseLogService _exerciseLogService;

    public ExerciseLogsController(IExerciseLogService exerciseLogService)
    {
        _exerciseLogService = exerciseLogService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>Danh mục hoạt động 2024 Adult Compendium có sẵn (mã, tên, MET, nhóm).</summary>
    [HttpGet("activities")]
    public ActionResult<IReadOnlyList<ExerciseActivityResponseDto>> GetActivities()
    {
        return Ok(_exerciseLogService.GetActivities());
    }

    /// <summary>Ước tính kcal cho một hoạt động và số phút (1–600), không ghi DB. Mặc định ngày hôm nay.</summary>
    [HttpGet("estimate")]
    public async Task<ActionResult<ExerciseKcalEstimateResponseDto>> Estimate(
        [FromQuery] string? compendiumCode, [FromQuery] int? durationMinutes, [FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _exerciseLogService.EstimateAsync(userId, compendiumCode, durationMinutes, date);
        return Ok(result);
    }

    /// <summary>Các bài đã ghi trong ngày (mặc định hôm nay, không nhận ngày tương lai).</summary>
    [HttpGet]
    public async Task<ActionResult<DailyExerciseLogsResponseDto>> GetDaily([FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _exerciseLogService.GetDailyAsync(userId, date);
        return Ok(result);
    }

    /// <summary>Ghi một bài Cardio (hoạt động aerobic trong danh mục, 1–600 phút).</summary>
    [HttpPost("cardio")]
    public async Task<ActionResult<ExerciseLogItemResponseDto>> CreateCardio([FromBody] CreateCardioExerciseRequestDto request)
    {
        var userId = GetUserId();
        var result = await _exerciseLogService.CreateCardioAsync(userId, request);
        return CreatedAtAction(nameof(GetDaily), new { date = result.LogDate.ToString("yyyy-MM-dd") }, result);
    }

    /// <summary>Ghi một bài Strength kèm 1–20 set.</summary>
    [HttpPost("strength")]
    public async Task<ActionResult<ExerciseLogItemResponseDto>> CreateStrength([FromBody] CreateStrengthExerciseRequestDto request)
    {
        var userId = GetUserId();
        var result = await _exerciseLogService.CreateStrengthAsync(userId, request);
        return CreatedAtAction(nameof(GetDaily), new { date = result.LogDate.ToString("yyyy-MM-dd") }, result);
    }

    /// <summary>Xóa một bài (kèm các set). Của người khác hoặc không tồn tại: 404.</summary>
    [HttpDelete("{exerciseLogId:long}")]
    public async Task<IActionResult> Delete(long exerciseLogId)
    {
        var userId = GetUserId();
        await _exerciseLogService.DeleteAsync(userId, exerciseLogId);
        return NoContent();
    }
}
