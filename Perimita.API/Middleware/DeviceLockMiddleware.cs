using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Infrastructure.Persistence;

namespace Perimita.API.Middleware;

public class DeviceLockMiddleware
{
    private readonly RequestDelegate _next;
    public DeviceLockMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, PerimitaDbContext db)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            // Web sessions are not device-locked — bail before touching the DB.
            var platform = context.User.FindFirst("platform")?.Value;
            if (platform == "web")
            {
                await _next(context);
                return;
            }

            var deviceClaim = context.User.FindFirstValue("device_id");
            var userId = Guid.Parse(
                context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var activeDevice = await db.Users
                .Where(u => u.Id == userId)
                .Select(u => u.ActiveDeviceId)
                .FirstOrDefaultAsync();

            if (deviceClaim is null || activeDevice != deviceClaim)
            {
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { error = "device_displaced" });
                return;
            }
        }

        await _next(context);
    }
}