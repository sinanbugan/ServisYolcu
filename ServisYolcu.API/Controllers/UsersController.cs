using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServisYolcu.Core.DTOs.User;
using ServisYolcu.Core.Enums;
using ServisYolcu.Core.Interfaces;

namespace ServisYolcu.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    private int CompanyId => int.Parse(User.FindFirstValue("CompanyId")!);

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<UserDto>>> GetAll([FromQuery] int? companyId)
    {
        if (CompanyId != 0 && companyId.HasValue && companyId.Value != CompanyId) return NotFound();
        var users = await _userService.GetAllUsersAsync(companyId ?? CompanyId);
        return Ok(users);
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetMe()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _userService.GetUserByIdAsync(userId);
        if (user is null) return NotFound();
        return Ok(user);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> GetById(int id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user is null || (CompanyId != 0 && user.CompanyId != CompanyId)) return NotFound();
        return Ok(user);
    }

    [HttpPut("{id}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> UpdateRole(int id, [FromBody] UpdateRoleDto dto)
    {
        if (!Enum.IsDefined(dto.Role)) return BadRequest();
        var target = await _userService.GetUserByIdAsync(id);
        if (target is null || (CompanyId != 0 && target.CompanyId != CompanyId)) return NotFound();
        if (CompanyId != 0 && (target.Role == UserRole.Admin || dto.Role == UserRole.Admin)) return Forbid();

        var user = await _userService.UpdateUserRoleAsync(id, dto.Role);
        return Ok(user);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var target = await _userService.GetUserByIdAsync(id);
        if (target is null || (CompanyId != 0 && target.CompanyId != CompanyId)) return NotFound();
        if (CompanyId != 0 && target.Role == UserRole.Admin) return Forbid();

        await _userService.DeactivateUserAsync(id);
        return NoContent();
    }
}

public record UpdateRoleDto(UserRole Role);
