using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using System.Security.Claims;

namespace SmartMacro.Api.Controllers;

/// <summary>Số đo cơ thể (cân nặng, chiều cao) của người dùng hiện tại. Không có userId trong URL.</summary>
[ApiController]
[Route("api/body-metrics")]
[Authorize]
public class BodyMetricsController : ControllerBase
{
    private readonly IBodyMetricService _bodyMetricService;

    public BodyMetricsController(IBodyMetricService bodyMetricService)
    {
        _bodyMetricService = bodyMetricService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>Số đo mới nhất. 404 nếu chưa có bản ghi nào.</summary>
    [HttpGet("latest")]
    public async Task<ActionResult<BodyMetricResponseDto>> GetLatest()
    {
        var userId = GetUserId();
        var result = await _bodyMetricService.GetLatestAsync(userId);
        return Ok(result);
    }

    /// <summary>Tạo hoặc cập nhật số đo của một ngày (YYYY-MM-DD, không ở tương lai).</summary>
    [HttpPut("{date}")]
    public async Task<ActionResult<BodyMetricResponseDto>> Upsert(DateOnly date, [FromBody] BodyMetricUpsertRequestDto request)
    {
        var userId = GetUserId();
        var result = await _bodyMetricService.UpsertAsync(userId, date, request);
        return Ok(result);
    }
}
