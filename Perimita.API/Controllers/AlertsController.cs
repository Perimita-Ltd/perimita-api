using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using Perimita.API.Infrastructure.Push;

namespace Perimita.API.Controllers;

[ApiController]
[Route("alerts")]
public class AlertsController : ControllerBase
{
    private readonly PerimitaDbContext _db;
    private readonly IPushService _push;

    public AlertsController(PerimitaDbContext db, IPushService push)
    {
        _db = db;
        _push = push;
    }

    private Guid UserId => Guid.Parse(
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Guid EstateId => Guid.Parse(User.FindFirstValue("estate_id")!);

    [HttpPost("panic")]
    [Authorize(Policy = "ResidentOnly")]
    public async Task<IActionResult> Panic()
    {
        var me = await _db.Users.FirstAsync(u => u.Id == UserId);

        // Debounce: if this resident already has an active alert < 2 min old, don't duplicate
        var recentCutoff = DateTime.UtcNow.AddMinutes(-2);
        var existing = await _db.PanicAlerts.FirstOrDefaultAsync(a =>
            a.RaisedById == UserId && a.Status == AlertStatus.Active && a.RaisedAt > recentCutoff);
        if (existing is not null)
            return Ok(new { alertId = existing.Id, status = "already_active" });

        var alert = new PanicAlert { EstateId = EstateId, RaisedById = UserId };
        _db.PanicAlerts.Add(alert);
        await _db.SaveChangesAsync();

        // Fan out to every guard in the estate with a registered device
        var guardTokens = await _db.Users
            .Where(u => u.EstateId == EstateId
                     && u.Role == UserRole.Guard
                     && u.IsActive
                     && u.ExpoPushToken != null)
            .Select(u => u.ExpoPushToken!)
            .ToListAsync();

        await _push.SendAsync(
            guardTokens,
            title: "🚨 EMERGENCY",
            body: $"{me.Name} — {me.HouseNumber ?? "unit unknown"}",
            data: new
            {
                type = "panic",
                alertId = alert.Id,
                residentName = me.Name,
                houseNumber = me.HouseNumber,
                raisedAt = alert.RaisedAt
            },
            critical: true);

        return Ok(new { alertId = alert.Id, status = "sent", guardsNotified = guardTokens.Count });
    }

    [HttpPost("{id:guid}/respond")]
    [Authorize(Policy = "GuardOnly")]
    public async Task<IActionResult> Respond(Guid id)
    {
        var alert = await _db.PanicAlerts
            .Include(a => a.RaisedBy)
            .FirstOrDefaultAsync(a => a.Id == id && a.EstateId == EstateId);
        if (alert is null) return NotFound();

        if (alert.Status == AlertStatus.Active)
        {
            alert.Status = AlertStatus.Responded;
            alert.RespondedById = UserId;
            alert.RespondedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            // Tell the resident help is coming
            if (alert.RaisedBy.ExpoPushToken is not null)
            {
                var guard = await _db.Users.FirstAsync(u => u.Id == UserId);
                await _push.SendAsync(
                    new[] { alert.RaisedBy.ExpoPushToken },
                    title: "Help is on the way",
                    body: $"{guard.Name} is responding to your alert",
                    data: new { type = "panic_response", alertId = alert.Id });
            }
        }

        var responseSeconds = alert.RespondedAt.HasValue
            ? (int)(alert.RespondedAt.Value - alert.RaisedAt).TotalSeconds : 0;

        return Ok(new { alertId = alert.Id, status = alert.Status.ToString(), responseSeconds });
    }

    [HttpGet("active")]
    [Authorize(Policy = "Staff")]
    public async Task<IActionResult> Active()
    {
        var alerts = await _db.PanicAlerts
            .Where(a => a.EstateId == EstateId && a.Status == AlertStatus.Active)
            .OrderByDescending(a => a.RaisedAt)
            .Select(a => new
            {
                a.Id,
                residentName = a.RaisedBy.Name,
                houseNumber = a.RaisedBy.HouseNumber,
                a.RaisedAt
            })
            .ToListAsync();

        return Ok(alerts);
    }
}