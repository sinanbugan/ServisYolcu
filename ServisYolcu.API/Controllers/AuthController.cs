using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServisYolcu.Core.Enums;
using ServisYolcu.Infrastructure.Data;
using ServisYolcu.Core.DTOs.Auth;
using ServisYolcu.Core.Interfaces;

namespace ServisYolcu.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<TokenResponseDto>> Register([FromBody] RegisterDto dto, [FromServices] AppDbContext db)
    {
        if (!Enum.IsDefined(dto.Role)) return BadRequest();
        var admin = User.IsInRole("Admin");
        var platformAdmin = admin && User.FindFirstValue("CompanyId") == "0";
        if (dto.Role == UserRole.Admin && !platformAdmin)
            return admin ? Forbid() : Unauthorized();

        if (admin && dto.Role != UserRole.Admin)
        {
            var companyId = int.Parse(User.FindFirstValue("CompanyId")!);
            if (!platformAdmin || string.IsNullOrWhiteSpace(dto.CompanyCode))
            {
                dto.CompanyCode = await db.Companies.Where(c => c.Id == companyId)
                    .Select(c => c.CompanyCode).SingleAsync();
            }
        }

        if (!platformAdmin && await db.Companies.AnyAsync(c => c.Id == 0 && c.CompanyCode == dto.CompanyCode))
            return BadRequest(new { error = "Geçersiz şirket kodu." });

        var result = await _authService.RegisterAsync(dto);
        return Ok(result);
    }

    [HttpPost("login")]
    public async Task<ActionResult<TokenResponseDto>> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);
        return Ok(result);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<TokenResponseDto>> Refresh([FromBody] RefreshTokenDto dto)
    {
        var result = await _authService.RefreshTokenAsync(dto.RefreshToken);
        return Ok(result);
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke([FromBody] RefreshTokenDto dto)
    {
        await _authService.RevokeTokenAsync(dto.RefreshToken);
        return NoContent();
    }
}
