using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using FairPrice.Api.Models;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(FairPriceDbContext db, TokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null || new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, dto.Password)
            == PasswordVerificationResult.Failed)
            return Unauthorized(new { error = "Invalid email or password." });

        return new AuthResponseDto(tokens.Create(user), user.Id, user.FullName, user.Role);
    }
}
