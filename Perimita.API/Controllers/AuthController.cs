using Google.Api.Gax;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Perimita.API.Application.Auth;
using Perimita.API.Application.Common;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Firebase;
using Perimita.API.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Perimita.API.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly IFirebaseAuthService _firebase;
    private readonly PerimitaDbContext _db;
    private readonly IConfiguration _config;

    public AuthController(IFirebaseAuthService firebase, PerimitaDbContext db, IConfiguration config)
    {
        _firebase = firebase;
        _db = db;
        _config = config;
    }

    [HttpPost("verify")]
    public async Task<ActionResult<VerifyResponse>> Verify([FromBody] VerifyRequest request)
    {
        // 1. Verify the Firebase token
        FirebaseTokenResult firebaseUser;
        try
        {
            firebaseUser = await _firebase.VerifyIdTokenAsync(request.FirebaseToken);
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(new { error = "invalid_token" });
        }

        if (string.IsNullOrEmpty(firebaseUser.PhoneNumber))
            return Unauthorized(new { error = "no_phone_in_token" });

        // 2. Look up the user by phone (invite-only model — must be pre-registered)
        var user = await _db.Users
            .Include(u => u.Estate)
            .FirstOrDefaultAsync(u => u.Phone == firebaseUser.PhoneNumber && u.IsActive);

        if (user is null)
            return NotFound(new { error = "not_registered" });

        if (string.IsNullOrWhiteSpace(request.DeviceId))
            return BadRequest(new { error = "device_id_required" });

        // New device displaces any previous one
        var isNewDevice = user.ActiveDeviceId != request.DeviceId;
        user.ActiveDeviceId = request.DeviceId;
        if (isNewDevice) user.DeviceRegisteredAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        // 3. Issue the Perimita JWT
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim("estate_id", user.EstateId.ToString()),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim("name", user.Name),
            new Claim("device_id", request.DeviceId),
            new Claim("platform", "mobile"),
            new Claim("estate_name", user.Estate.Name)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Secret"]!));
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return Ok(new VerifyResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            user.Role.ToString(),
            user.Name,
            user.EstateId,
            user.Estate.Name,
            user.ProfileCompleted));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _db.Users
            .Include(u => u.Estate)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);


        if (user is null) return Unauthorized();

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Phone,
            user.Description,
            Role = user.Role.ToString(),
            user.EstateId,
            estateName = user.Estate.Name,
            user.HouseNumber,
            user.ProfileCompleted
        });
    }

    public record AdminLoginRequest(string Email, string Password);

    [HttpPost("admin-login")]
    [AllowAnonymous]
    public async Task<IActionResult> AdminLogin(
        [FromBody] AdminLoginRequest req,
        CancellationToken ct)
    {
        var email = req.Email?.Trim().ToLowerInvariant();

        var user = await _db.Users
            .Include(u => u.Estate)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        // One generic message for every failure path — never reveal whether the
        // email exists, the password was wrong, or the account is inactive.
        // Each distinction is an enumeration oracle.
        if (user is null
            || user.PasswordHash is null
            || !user.IsActive
            || user.Role != UserRole.Admin
            || !PasswordHasher.Verify(req.Password ?? "", user.PasswordHash))
        {
            return Unauthorized(new { error = "invalid_credentials" });
        }

        // Password login does NOT participate in device lock — a constant device id,
        // and we deliberately do not touch ActiveDeviceId / DeviceRegisteredAt here.
        // An admin signing into the dashboard must not displace their phone session.
        var accessToken = BuildJwt(user, deviceId: "web-dashboard", platform: "web");

        return Ok(new
        {
            accessToken,
            role = user.Role.ToString(),
            name = user.Name,
            estateId = user.EstateId,
            profileCompleted = user.ProfileCompleted
        });
    }

    private string BuildJwt(Domain.Entities.User user, string deviceId, string platform)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim("estate_id", user.EstateId.ToString()),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim("name", user.Name),
            new Claim("device_id", deviceId),
            new Claim("platform", platform),
            new Claim("estate_name", user.Estate.Name)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Secret"]!));
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}