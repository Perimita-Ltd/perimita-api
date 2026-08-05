// Controllers/DevController.cs — dev environment only
using FirebaseAdmin.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Perimita.API.Infrastructure.Persistence;
using Perimita.API.Application.Common;
using Microsoft.EntityFrameworkCore;



namespace Perimita.API.Controllers;

[ApiController]
[Route("dev")]
public class DevController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly PerimitaDbContext _db;
    public DevController(PerimitaDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpPost("test-token")]
    public async Task<IActionResult> TestToken([FromBody] string phone)
    {
        if (!_env.IsDevelopment()) return NotFound();

        // Get or create a Firebase user with this phone
        UserRecord user;
        try
        {
            user = await FirebaseAuth.DefaultInstance.GetUserByPhoneNumberAsync(phone);
        }
        catch (FirebaseAuthException)
        {
            user = await FirebaseAuth.DefaultInstance.CreateUserAsync(
                new UserRecordArgs { PhoneNumber = phone });
        }

        var customToken = await FirebaseAuth.DefaultInstance.CreateCustomTokenAsync(user.Uid);
        return Ok(new { customToken });
    }
    public record SetPasswordRequest(string Phone, string Email, string Password);

    [HttpPost("set-password")]
    [AllowAnonymous]
    public async Task<IActionResult> SetPassword(
        [FromBody] SetPasswordRequest req,
        [FromServices] IWebHostEnvironment env)
    {
        if (!env.IsDevelopment())
            return NotFound();   // 404 in production — endpoint effectively doesn't exist

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Phone == req.Phone);
        if (user is null) return NotFound();

        user.Email = req.Email.Trim().ToLowerInvariant();
        user.PasswordHash = PasswordHasher.Hash(req.Password);
        user.PasswordSetAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new { user.Id, user.Email });
    }
}