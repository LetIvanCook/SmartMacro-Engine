using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;

namespace SmartMacro.Api.Controllers;

[ApiController]
[Route("api/foods")]
[Authorize]
public class FoodsController : ControllerBase
{
    private readonly IFoodService _foodService;

    public FoodsController(IFoodService foodService)
    {
        _foodService = foodService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<FoodResponseDto>>> Search(
        [FromQuery] FoodSearchRequestDto request)
    {
        var result = await _foodService.SearchFoodsAsync(request);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<FoodResponseDto>> GetById(long id)
    {
        var food = await _foodService.GetFoodByIdAsync(id);
        return Ok(food);
    }

    [HttpPost]
    public async Task<ActionResult<FoodResponseDto>> Create(
        [FromBody] CreateFoodRequestDto request)
    {
        var food = await _foodService.CreateFoodAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = food.FoodId }, food);
    }

    // SEC-01: danh mục thực phẩm là dữ liệu dùng chung (VTN-FCT 2007, USDA, món người dùng thêm) và
    // chưa có vai trò admin hay CreatedBy để biết ai được sửa. Vì vậy PUT/DELETE luôn trả 403,
    // không gọi service, không chạm DB. GET và POST giữ nguyên.
    private const string SharedCatalogWriteForbiddenDetail =
        "Dữ liệu thực phẩm dùng chung không được sửa hoặc xóa qua API.";

    [HttpPut("{id}")]
    public ActionResult<FoodResponseDto> Update(
        long id, [FromBody] UpdateFoodRequestDto request)
    {
        return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden",
            detail: SharedCatalogWriteForbiddenDetail);
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(long id)
    {
        return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden",
            detail: SharedCatalogWriteForbiddenDetail);
    }
}
