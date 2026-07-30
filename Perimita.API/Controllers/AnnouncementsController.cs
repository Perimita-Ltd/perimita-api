using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Application.Announcements;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using Perimita.API.Infrastructure.Push;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Perimita.API.Controllers;

[ApiController]
[Route("announcements")]
public class AnnouncementsController : ControllerBase
{
    private readonly PerimitaDbContext _db;
    private readonly IPushService _push;

    public AnnouncementsController(PerimitaDbContext db, IPushService push)
    {
        _db = db;
        _push = push;
    }

    private Guid UserId => Guid.Parse(
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Guid EstateId => Guid.Parse(User.FindFirstValue("estate_id")!);

    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<AnnouncementResponse>> Create([FromBody] CreateAnnouncementRequest request)
    {
        if (request.ExpiresAt is not null && request.ExpiresAt <= DateTime.UtcNow)
            return BadRequest(new { error = "expiry_in_past" });

        var announcement = new Announcement
        {
            EstateId = EstateId,
            PostedById = UserId,
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            IsUrgent = request.IsUrgent,
            ExpiresAt = request.ExpiresAt?.ToUniversalTime()
        };
        // Urgent announcements push to all residents
        if (announcement.IsUrgent)
        {
            var residentTokens = await _db.Users
                .Where(u => u.EstateId == EstateId && u.IsActive && u.ExpoPushToken != null)
                .Select(u => u.ExpoPushToken!)
                .ToListAsync();

            await _push.SendAsync(residentTokens,
                title: "📢 " + announcement.Title,
                body: announcement.Body.Length > 120
                    ? announcement.Body[..120] + "…" : announcement.Body,
                data: new { type = "announcement", announcementId = announcement.Id });
        }

        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();

        var poster = await _db.Users.Where(u => u.Id == UserId).Select(u => u.Name).FirstAsync();

        return CreatedAtAction(nameof(GetById), new { id = announcement.Id },
            ToResponse(announcement, poster));
    }

    [HttpGet]
    [Authorize]   
    public async Task<ActionResult<List<AnnouncementResponse>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        pageSize = Math.Clamp(pageSize, 1, 50);
        var now = DateTime.UtcNow;

        var items = await _db.Announcements
            .Where(a => a.EstateId == EstateId && (a.ExpiresAt == null || a.ExpiresAt > now))
            .OrderByDescending(a => a.IsUrgent)      
            .ThenByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AnnouncementResponse(
                a.Id, a.Title, a.Body, a.IsUrgent,
                a.PostedBy.Name, a.CreatedAt, a.ExpiresAt))
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<AnnouncementResponse>> GetById(Guid id)
    {
        var a = await _db.Announcements
            .Where(x => x.Id == id && x.EstateId == EstateId)
            .Select(x => new AnnouncementResponse(
                x.Id, x.Title, x.Body, x.IsUrgent,
                x.PostedBy.Name, x.CreatedAt, x.ExpiresAt))
            .FirstOrDefaultAsync();

        return a is null ? NotFound() : Ok(a);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var a = await _db.Announcements
            .FirstOrDefaultAsync(x => x.Id == id && x.EstateId == EstateId);
        if (a is null) return NotFound();

        _db.Announcements.Remove(a);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static AnnouncementResponse ToResponse(Announcement a, string posterName) =>
        new(a.Id, a.Title, a.Body, a.IsUrgent, posterName, a.CreatedAt, a.ExpiresAt);
}