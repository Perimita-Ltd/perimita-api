using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Perimita.API.Application.Access;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Perimita.API.Controllers;

[ApiController]
[Route("access")]
public class AccessController : ControllerBase
{
    private readonly PerimitaDbContext _db;
    public AccessController(PerimitaDbContext db) => _db = db;

    private Guid UserId => Guid.Parse(
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Guid EstateId => Guid.Parse(User.FindFirstValue("estate_id")!);

    [HttpPost("scan")]
    [Authorize(Policy = "GuardOnly")]
    public async Task<ActionResult<ScanResponse>> Scan([FromBody] ScanRequest request)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;

        var visitor = await _db.Visitors
            .Include(v => v.InvitedByUser)
            .FirstOrDefaultAsync(v => v.AccessCode == code && v.EstateId == EstateId);

        // Determine outcome
        string? denyReason = visitor switch
        {
            null => "invalid_code",
            { IsRevoked: true } => "revoked",
            var v when v.ValidFrom > now => "not_yet_valid",          // NEW — window not started
            var v when v.ExpiresAt <= now => "expired",
            var v when v.MaxUses.HasValue && v.UseCount >= v.MaxUses => "already_used",
            _ => null
        };

        // Atomic claim for limited-use codes — prevents double-grant race
        if (denyReason is null && visitor!.MaxUses.HasValue)
        {
            var claimed = await _db.Visitors
                .Where(v => v.Id == visitor.Id && v.UseCount < v.MaxUses)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.UseCount, v => v.UseCount + 1));

            if (claimed == 0) denyReason = "already_used"; // lost the race
        }
        else if (denyReason is null)
        {
            visitor!.UseCount++;
            await _db.SaveChangesAsync();
        }

        // Always log the attempt — grants AND denials
        _db.AccessLogs.Add(new AccessLog
        {
            EstateId = EstateId,
            VisitorId = visitor?.Id,
            ScannedById = UserId,
            AccessedAt = now,
            EntryType = EntryType.Entry,
            Status = denyReason is null ? AccessStatus.Granted : AccessStatus.Denied,
            DenyReason = denyReason
        });
        await _db.SaveChangesAsync();

        return Ok(new ScanResponse(
            Result: denyReason is null ? "granted" : "denied",
            DenyReason: denyReason,
            VisitorName: visitor?.Name,
            InvitedByName: visitor?.InvitedByUser?.Name,
            HouseNumber: visitor?.InvitedByUser?.HouseNumber,
            ScannedAt: now));
    }

    [HttpGet("logs")]
    [Authorize(Policy = "Staff")]
    public async Task<ActionResult<List<AccessLogResponse>>> Logs([FromQuery] DateOnly? date)
    {
        // var day = (date ?? DateTime.UtcNow).Date;
        var day = DateTime.SpecifyKind(
        (date ?? DateOnly.FromDateTime(DateTime.UtcNow)).ToDateTime(TimeOnly.MinValue),
        DateTimeKind.Utc);

        var logs = await _db.AccessLogs
            .Where(l => l.EstateId == EstateId && l.AccessedAt >= day && l.AccessedAt < day.AddDays(1))
            .OrderByDescending(l => l.AccessedAt)
            .Select(l => new AccessLogResponse(
                l.Id,
                l.Visitor != null ? l.Visitor.Name : null,
                l.Visitor != null ? l.Visitor.InvitedByUser.Name : null,
                l.ScannedByUser != null ? l.ScannedByUser.Name : null,
                l.Visitor != null ? l.Visitor.AccessCode : null,
                l.AccessedAt,
                l.Status.ToString(),
                l.EntryType.ToString(),
                l.DenyReason))
            .Take(200)
            .ToListAsync();

        return Ok(logs);
    }

    [HttpGet("my-recent")]
    [Authorize(Policy = "ResidentOnly")]
    public async Task<ActionResult<List<MyRecentVisitorResponse>>> MyRecent([FromQuery] int limit = 5)
    {
        limit = Math.Clamp(limit, 1, 20);

        var items = await _db.AccessLogs
            .Where(l => l.EstateId == EstateId
                     && l.VisitorId != null
                     && l.Visitor!.InvitedBy == UserId
                     && l.Status == AccessStatus.Granted)
            .OrderByDescending(l => l.AccessedAt)
            .Take(limit)
            .Select(l => new MyRecentVisitorResponse(
                l.Id,
                l.Visitor!.Name,
                l.EntryType.ToString(),
                l.AccessedAt))
            .ToListAsync();

        return Ok(items);
    }
}