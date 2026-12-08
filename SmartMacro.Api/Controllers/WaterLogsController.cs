using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

/// <summary>Nhật ký uống nước nhập tay của người dùng hiện tại (F2). Không có userId trong URL.</summary>
[ApiController]
[Route("api/water-logs")]
[Authorize]
public class WaterLogsController : ControllerBase
{
    private readonly IWaterLogService _waterLogService;

    public WaterLogsController(IWaterLogService waterLogService)
    {
        _waterLogService = waterLogService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>Các lần uống nước và tổng ml trong ngày (mặc định hôm nay, không nhận ngày tương lai).</summary>
    [HttpGet]
    public async Task<ActionResult<DailyWaterLogsResponseDto>> GetDaily([FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _waterLogService.GetDailyAsync(userId, date);
        return Ok(result);
    }

    /// <summary>Thêm một lần uống nước (1–5000 ml).</summary>
    [HttpPost]
    public async Task<ActionResult<WaterLogItemResponseDto>> Create([FromBody] CreateWaterLogRequestDto request)
    {
        var userId = GetUserId();
        var result = await _waterLogService.CreateAsync(userId, request);
        return CreatedAtAction(nameof(GetDaily), new { date = result.LogDate.ToString("yyyy-MM-dd") }, result);
    }

    /// <summary>Xóa một lần uống nước. Của người khác hoặc không tồn tại: 404.</summary>
    [HttpDelete("{waterLogId:long}")]
    public async Task<IActionResult> Delete(long waterLogId)
    {
        var userId = GetUserId();
        await _waterLogService.DeleteAsync(userId, waterLogId);
        return NoContent();
    }
}
