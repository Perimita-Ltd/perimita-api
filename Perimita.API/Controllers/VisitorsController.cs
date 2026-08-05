using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Application.Access;
using Perimita.API.Application.Admin;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Perimita.API.Controllers;

[ApiController]
[Route("visitors")]
[Authorize(Policy = "ResidentOnly")]
public class VisitorsController : ControllerBase
{
    private readonly PerimitaDbContext _db;
    public VisitorsController(PerimitaDbContext db) => _db = db;

    private Guid UserId => Guid.Parse(
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Guid EstateId => Guid.Parse(User.FindFirstValue("estate_id")!);

    [HttpPost]
    public async Task<ActionResult<VisitorResponse>> Create([FromBody] CreateVisitorRequest request)
    {
        var validFrom = request.ValidFrom.ToUniversalTime();
        var validUntil = request.ValidUntil.ToUniversalTime();

        if (validUntil <= validFrom)
            return BadRequest(new { error = "invalid_window" });   // end must be after start

        if (validUntil <= DateTime.UtcNow)
            return BadRequest(new { error = "expiry_in_past" });
        // Collision-safe code generation (retry on the astronomically unlikely dup)
        string code;
        var attempts = 0;
        do
        {
            code = AccessCodeGenerator.Generate();
            if (++attempts > 5) return StatusCode(500, new { error = "code_generation_failed" });
        } while (await _db.Visitors.AnyAsync(v => v.AccessCode == code));

        var visitor = new Visitor
        {
            EstateId = EstateId,
            InvitedBy = UserId,
            Name = request.Name.Trim(),
            Phone = request.Phone?.Trim(),
            AccessCode = code,
            ValidFrom = validFrom,
            ExpiresAt = validUntil,             // entity's field, DTO's validUntil
            MaxUses = request.MultipleEntries ? null : 1
        };

        _db.Visitors.Add(visitor);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = visitor.Id }, ToResponse(visitor));
    }

    [HttpGet]
    public async Task<ActionResult<VisitorPagedResponse<VisitorResponse>>> List(
    [FromQuery] string? status,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.Visitors
            .Where(v => v.InvitedBy == UserId && v.EstateId == EstateId);

        var totalCount = await query.CountAsync();

        var visitors = await query
            .OrderByDescending(v => v.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = visitors.Select(ToResponse);

        if (!string.IsNullOrEmpty(status))
            items = items.Where(r => r.Status == status.ToLowerInvariant());

        return Ok(new VisitorPagedResponse<VisitorResponse>(
            items.ToList(), page, pageSize, totalCount));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VisitorResponse>> GetById(Guid id)
    {
        var visitor = await _db.Visitors
            .FirstOrDefaultAsync(v => v.Id == id && v.InvitedBy == UserId && v.EstateId == EstateId);
        return visitor is null ? NotFound() : Ok(ToResponse(visitor));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id)
    {
        var visitor = await _db.Visitors
            .FirstOrDefaultAsync(v => v.Id == id && v.InvitedBy == UserId && v.EstateId == EstateId);
        if (visitor is null) return NotFound();

        visitor.IsRevoked = true;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static VisitorResponse ToResponse(Visitor v) => new(
      v.Id, v.Name, v.Phone, v.AccessCode, v.ValidFrom, v.ExpiresAt, v.MaxUses, v.UseCount,
      Status: v.IsRevoked ? "revoked"
      : v.MaxUses.HasValue && v.UseCount >= v.MaxUses ? "used"   
      : v.ValidFrom > DateTime.UtcNow ? "scheduled"             
      : v.ExpiresAt <= DateTime.UtcNow ? "expired"             
      : "active",
      v.CreatedAt);
}