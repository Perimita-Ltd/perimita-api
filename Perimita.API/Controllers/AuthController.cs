using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Perimita.API.Application.Auth;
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
            user.ProfileCompleted));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
        if (user is null) return Unauthorized();

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Phone,
            user.Description,
            Role = user.Role.ToString(),
            user.EstateId,
            user.HouseNumber,
            user.ProfileCompleted
        });
    }
}