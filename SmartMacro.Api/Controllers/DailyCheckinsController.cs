using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

/// <summary>Bước chân và giờ ngủ nhập tay của người dùng hiện tại (F2). Không có userId trong URL.</summary>
[ApiController]
[Route("api/daily-checkins")]
[Authorize]
public class DailyCheckinsController : ControllerBase
{
    private readonly IDailyCheckinService _dailyCheckinService;

    public DailyCheckinsController(IDailyCheckinService dailyCheckinService)
    {
        _dailyCheckinService = dailyCheckinService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>Bước chân và giờ ngủ của một ngày (mặc định hôm nay, không nhận ngày tương lai).</summary>
    [HttpGet]
    public async Task<ActionResult<DailyCheckinResponseDto>> Get([FromQuery] DateOnly? date)
    {
        var userId = GetUserId();
        var result = await _dailyCheckinService.GetAsync(userId, date);
        return Ok(result);
    }

    /// <summary>Tạo hoặc ghi đè bước chân và giờ ngủ của một ngày (YYYY-MM-DD, không ở tương lai).</summary>
    [HttpPut("{date}")]
    public async Task<ActionResult<DailyCheckinResponseDto>> Upsert(DateOnly date, [FromBody] DailyCheckinUpsertRequestDto request)
    {
        var userId = GetUserId();
        var result = await _dailyCheckinService.UpsertAsync(userId, date, request);
        return Ok(result);
    }
}
