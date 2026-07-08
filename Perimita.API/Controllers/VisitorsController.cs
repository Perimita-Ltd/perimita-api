using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Application.Access;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;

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
        var expiresAt = request.Validity switch
        {
            ValidityOption.Today => DateTime.UtcNow.Date.AddDays(1).AddSeconds(-1), // 23:59:59 UTC today
            ValidityOption.TwentyFourHours => DateTime.UtcNow.AddHours(24),
            ValidityOption.Custom => request.CustomExpiresAt
                ?? throw new BadHttpRequestException("customExpiresAt required for Custom validity"),
            _ => throw new BadHttpRequestException("Invalid validity option")
        };

        if (expiresAt <= DateTime.UtcNow)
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
            ExpiresAt = expiresAt,
            MaxUses = request.MultipleEntries ? null : 1
        };

        _db.Visitors.Add(visitor);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = visitor.Id }, ToResponse(visitor));
    }

    [HttpGet]
    public async Task<ActionResult<List<VisitorResponse>>> List([FromQuery] string? status)
    {
        var visitors = await _db.Visitors
            .Where(v => v.InvitedBy == UserId && v.EstateId == EstateId)
            .OrderByDescending(v => v.CreatedAt)
            .Take(100)
            .ToListAsync();

        var result = visitors.Select(ToResponse);
        if (!string.IsNullOrEmpty(status))
            result = result.Where(r => r.Status == status.ToLowerInvariant());

        return Ok(result.ToList());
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
        v.Id, v.Name, v.Phone, v.AccessCode, v.ExpiresAt, v.MaxUses, v.UseCount,
        Status: v.IsRevoked ? "revoked"
              : v.ExpiresAt <= DateTime.UtcNow ? "expired"
              : v.MaxUses.HasValue && v.UseCount >= v.MaxUses ? "used"
              : "active",
        v.CreatedAt);
}