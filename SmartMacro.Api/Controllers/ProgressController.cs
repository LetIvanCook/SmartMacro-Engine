using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

/// <summary>Tiến trình theo ngày của người dùng hiện tại (F1, F1b). Không có userId trong URL.</summary>
[ApiController]
[Route("api/progress")]
[Authorize]
public class ProgressController : ControllerBase
{
    private readonly IProgressService _progressService;

    public ProgressController(IProgressService progressService)
    {
        _progressService = progressService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>
    /// Mỗi ngày một điểm trong <paramref name="days"/> ngày gần nhất (giờ Việt Nam).
    /// metric = calories | macros | weight | water | steps | sleep; days = 7 | 30 | 90. Tham số sai trả 400.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ProgressResponseDto>> GetProgress([FromQuery] string? metric, [FromQuery] int? days)
    {
        var userId = GetUserId();
        var result = await _progressService.GetProgressAsync(userId, metric, days);
        return Ok(result);
    }
}
