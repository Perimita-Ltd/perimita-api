// Controllers/DevController.cs — dev environment only
using FirebaseAdmin.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Perimita.API.Controllers;

[ApiController]
[Route("dev")]
public class DevController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    public DevController(IWebHostEnvironment env) => _env = env;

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
}