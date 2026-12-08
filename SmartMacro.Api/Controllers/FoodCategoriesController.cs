using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

[ApiController]
[Route("api/food-categories")]
[Authorize]
public class FoodCategoriesController : ControllerBase
{
    private readonly IFoodCategoryService _foodCategoryService;

    public FoodCategoriesController(IFoodCategoryService foodCategoryService)
    {
        _foodCategoryService = foodCategoryService;
    }

    [HttpGet]
    public async Task<ActionResult<List<FoodCategoryResponseDto>>> GetAll()
    {
        var categories = await _foodCategoryService.GetAllCategoriesAsync();
        return Ok(categories);
    }

    [HttpPost]
    public async Task<ActionResult<FoodCategoryResponseDto>> Create(
        [FromBody] CreateFoodCategoryRequestDto request)
    {
        var category = await _foodCategoryService.CreateCategoryAsync(request);
        return CreatedAtAction(nameof(GetAll), null, category);
    }

    // SEC-01: danh mục dùng chung, chưa có vai trò admin. PUT/DELETE luôn trả 403,
    // không gọi service, không chạm DB. GET và POST giữ nguyên.
    private const string SharedCategoryWriteForbiddenDetail =
        "Danh mục thực phẩm dùng chung không được sửa hoặc xóa qua API.";

    [HttpPut("{id}")]
    public ActionResult<FoodCategoryResponseDto> Update(short id, [FromBody] UpdateFoodCategoryRequestDto request)
    {
        return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden",
            detail: SharedCategoryWriteForbiddenDetail);
    }

    [HttpDelete("{id}")]
    public ActionResult Delete(short id)
    {
        return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden",
            detail: SharedCategoryWriteForbiddenDetail);
    }
}
