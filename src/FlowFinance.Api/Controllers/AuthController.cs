using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("Authentication")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuthController(FlowFinanceDbContext db, IConfiguration configuration) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await Authenticate(request.Email, request.Password, cancellationToken);
        if (user is null)
            return Unauthorized("E-mail ou senha inválidos.");

        if (user.MustChangePassword)
            return Ok(new LoginResponse(null, user.Name, user.Email, user.Role, true));

        return Ok(CreateSession(user));
    }

    [HttpPost("change-initial-password")]
    public async Task<ActionResult<LoginResponse>> ChangeInitialPassword(
        ChangeInitialPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await Authenticate(request.Email, request.CurrentPassword, cancellationToken);
        if (user is null || !user.MustChangePassword)
            return Unauthorized("A senha inicial é inválida ou já foi trocada. Entre novamente.");

        if (request.NewPassword.EnumerateRunes().Count() < 16 || string.IsNullOrWhiteSpace(request.NewPassword) ||
            !IsValidBcryptInput(request.NewPassword))
            return BadRequest("Use uma senha de pelo menos 16 caracteres e no máximo 72 bytes.");

        if (BCrypt.Net.BCrypt.Verify(request.NewPassword, user.PasswordHash))
            return BadRequest("A nova senha deve ser diferente da senha inicial.");

        var newHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        var updated = await db.Users.Where(x =>
                x.Id == user.Id && x.Active && x.MustChangePassword && x.PasswordHash == user.PasswordHash)
            .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.PasswordHash, newHash)
                .SetProperty(x => x.MustChangePassword, false), cancellationToken);

        if (updated != 1)
            return Conflict("A senha inicial já foi alterada. Entre novamente.");

        return Ok(CreateSession(user));
    }

    private async Task<AppUser?> Authenticate(string email, string password, CancellationToken cancellationToken)
    {
        if (!IsValidBcryptInput(password))
            return null;

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);
        return user is { Active: true } && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash)
            ? user : null;
    }

    private static bool IsValidBcryptInput(string value) =>
        !value.Contains('\0') && Encoding.UTF8.GetByteCount(value) <= 72;

    private LoginResponse CreateSession(AppUser user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), user.Name, user.Email, user.Role, false);
    }
}
