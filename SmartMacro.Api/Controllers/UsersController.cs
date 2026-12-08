using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IMapper _mapper;

    public UsersController(IUserService userService, IMapper mapper)
    {
        _userService = userService;
        _mapper = mapper;
    }

    /// <summary>
    /// User id của người gọi, lấy từ claim <see cref="ClaimTypes.NameIdentifier"/> (claim "sub" của JWT).
    /// </summary>
    private bool TryGetCurrentUserId(out long userId)
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(userIdString, out userId);
    }

    // Chỉ chủ tài khoản được đọc/sửa/xóa. Id của người khác trả 404 giống hệt id không tồn tại,
    // để không dò được tài khoản nào có thật. Kiểm tra trước khi gọi service, nên không chạm DB.

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetUser(long id)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
            return Unauthorized();
        if (id != currentUserId)
            return NotFound();

        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var userDto = _mapper.Map<UserDto>(user);

        return Ok(userDto);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUser(long id, [FromBody] UpdateUserRequestDto request)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
            return Unauthorized();
        if (id != currentUserId)
            return NotFound();

        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        _mapper.Map(request, user);

        await _userService.UpdateUserAsync(user);

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(long id)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
            return Unauthorized();
        if (id != currentUserId)
            return NotFound();

        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        await _userService.DeleteUserAsync(id);

        return NoContent();
    }
}
