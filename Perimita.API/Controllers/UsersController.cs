using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Application.Users;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Perimita.API.Controllers;

[ApiController]
[Route("users")]
public class UsersController : ControllerBase
{
    private readonly PerimitaDbContext _db;

    public UsersController(PerimitaDbContext db) => _db = db;

    private Guid UserId => Guid.Parse(
    User.FindFirstValue(JwtRegisteredClaimNames.Sub)
    ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPatch("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileResponse>> UpdateMe([FromBody] UpdateProfileRequest request)
    {
        var userId = Guid.Parse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
        if (user is null) return Unauthorized();

        // Apply only provided fields (PATCH semantics)
        if (!string.IsNullOrWhiteSpace(request.Name))
            user.Name = request.Name.Trim();

        // First successful profile update marks onboarding complete
        user.ProfileCompleted = true;

        await _db.SaveChangesAsync();

        return Ok(new UserProfileResponse(
            user.Id, user.Name, user.Phone, user.Description,
            user.Role.ToString(), user.EstateId,
            user.HouseNumber, user.ProfileCompleted));
    }

    [HttpPost("me/push-token")]
    [Authorize]
    public async Task<IActionResult> RegisterPushToken([FromBody] RegisterPushTokenRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == UserId && u.IsActive);
        if (user is null) return Unauthorized();

        // Expo tokens look like: ExponentPushToken[xxxxxxxxxxxx]
        if (!request.PushToken.StartsWith("ExponentPushToken["))
            return BadRequest(new { error = "invalid_push_token_format" });

        user.ExpoPushToken = request.PushToken;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}