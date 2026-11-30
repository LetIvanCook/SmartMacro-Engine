using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

[ApiController]
[Route("api/meal-logs")]
[Authorize]
public class MealLogsController : ControllerBase
{
    private readonly IMealLogService _mealLogService;

    public MealLogsController(IMealLogService mealLogService)
    {
        _mealLogService = mealLogService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>Lấy danh sách các bữa ăn và món ăn trong ngày (mặc định hôm nay).</summary>
    [HttpGet]
    public async Task<ActionResult<DailyMealLogsResponseDto>> GetDailyMealLogs([FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _mealLogService.GetDailyMealLogsAsync(userId, date);
        return Ok(result);
    }

    /// <summary>Lấy tổng hợp macro đã ăn trong ngày so với mục tiêu DailyTargets.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<DailyMacroSummaryResponseDto>> GetDailySummary([FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _mealLogService.GetDailySummaryAsync(userId, date);
        return Ok(result);
    }

    /// <summary>Thêm một món ăn vào bữa và lưu snapshot macro.</summary>
    [HttpPost]
    public async Task<ActionResult<MealLogItemResponseDto>> CreateMealLog([FromBody] CreateMealLogRequestDto request)
    {
        var userId = GetUserId();
        var result = await _mealLogService.CreateMealLogAsync(userId, request);
        return CreatedAtAction(nameof(GetDailyMealLogs), new { date = result.LogDate.ToString("yyyy-MM-dd") }, result);
    }

    /// <summary>Cập nhật khối lượng, bữa ăn hoặc ghi chú của một dòng nhật ký.</summary>
    [HttpPut("{logId:long}")]
    public async Task<ActionResult<MealLogItemResponseDto>> UpdateMealLog(long logId, [FromBody] UpdateMealLogRequestDto request)
    {
        var userId = GetUserId();
        var result = await _mealLogService.UpdateMealLogAsync(userId, logId, request);
        return Ok(result);
    }

    /// <summary>Xóa một món ăn khỏi nhật ký bữa ăn.</summary>
    [HttpDelete("{logId:long}")]
    public async Task<IActionResult> DeleteMealLog(long logId)
    {
        var userId = GetUserId();
        await _mealLogService.DeleteMealLogAsync(userId, logId);
        return NoContent();
    }

    /// <summary>Xóa toàn bộ món ăn của một bữa trong ngày cụ thể.</summary>
    [HttpDelete("slot")]
    public async Task<IActionResult> DeleteMealSlot([FromQuery] DateOnly date, [FromQuery] string mealSlot)
    {
        var userId = GetUserId();
        await _mealLogService.DeleteMealSlotAsync(userId, date, mealSlot);
        return NoContent();
    }
}
