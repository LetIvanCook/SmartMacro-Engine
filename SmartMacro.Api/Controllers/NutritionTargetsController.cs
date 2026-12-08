using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using System.Security.Claims;

namespace SmartMacro.Api.Controllers;

/// <summary>Đề xuất mục tiêu macro (F5). Chỉ gợi ý; người dùng tự lưu qua /api/daily-targets.</summary>
[ApiController]
[Route("api/nutrition-targets")]
[Authorize]
public class NutritionTargetsController : ControllerBase
{
    private readonly INutritionTargetService _nutritionTargetService;

    public NutritionTargetsController(INutritionTargetService nutritionTargetService)
    {
        _nutritionTargetService = nutritionTargetService;
    }

    private long GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdString) || !long.TryParse(userIdString, out var userId))
            throw new UnauthorizedAccessException("Người dùng chưa được xác thực đúng cách.");
        return userId;
    }

    /// <summary>
    /// Đề xuất protein/chất béo/tinh bột cho hôm nay từ mục tiêu năng lượng E.
    /// Luôn 200; status = insufficient_data khi thiếu cân nặng hoặc E.
    /// </summary>
    [HttpGet("recommendation")]
    public async Task<ActionResult<MacroRecommendationResponseDto>> GetRecommendation()
    {
        var userId = GetUserId();
        var result = await _nutritionTargetService.GetRecommendationAsync(userId);
        return Ok(result);
    }
}
