using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Perimita.API.Application.Admin;
using Perimita.API.Application.Common;
using Perimita.API.Domain.Entities;
using Perimita.API.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Perimita.API.Controllers;

[ApiController]
[Route("admin")]
[Authorize(Policy = "AdminOnly")]
public class AdminController : ControllerBase
{
    private readonly PerimitaDbContext _db;
    public AdminController(PerimitaDbContext db) => _db = db;

    private Guid EstateId => Guid.Parse(User.FindFirstValue("estate_id")!);

    // ---------------------------------------------------------------
    // GET /admin/stats
    // ---------------------------------------------------------------
    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsResponse>> GetStats(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var todayStart = DateTime.SpecifyKind(now.Date, DateTimeKind.Utc);
        var todayEnd = todayStart.AddDays(1);
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var residents = _db.Users.Where(u => u.EstateId == EstateId);

        var totalResidents = await residents
            .CountAsync(u => u.IsActive && u.Role == UserRole.Resident, ct);

        var addedThisMonth = await residents
            .CountAsync(u => u.Role == UserRole.Resident && u.CreatedAt >= monthStart, ct);

        // Visitors created today, split by whether the code has actually been used
        var visitorsToday = await _db.Visitors
            .Where(v => v.EstateId == EstateId
                     && !v.IsRevoked
                     && v.CreatedAt >= todayStart && v.CreatedAt < todayEnd)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Entered = g.Count(v => v.UseCount > 0)
            })
            .FirstOrDefaultAsync(ct);

        var vTotal = visitorsToday?.Total ?? 0;
        var vEntered = visitorsToday?.Entered ?? 0;

        var deniedToday = await _db.AccessLogs
                 .CountAsync(a => a.EstateId == EstateId
                  && a.Status == AccessStatus.Denied
                  && a.EntryType == EntryType.Entry
                  && a.AccessedAt >= todayStart && a.AccessedAt < todayEnd, ct);

        return Ok(new AdminStatsResponse(
            TotalResidents: totalResidents,
            ResidentsAddedThisMonth: addedThisMonth,
            VisitorsToday: new VisitorsTodayDto(vTotal, vEntered, vTotal - vEntered),
            DeniedToday: deniedToday,
            DuesCollected: null
        ));
    }

    // ---------------------------------------------------------------
    // GET /admin/residents?search=&page=&pageSize=
    // ---------------------------------------------------------------
    [HttpGet("residents")]
    public async Task<ActionResult<PagedResponse<AdminResidentDto>>> GetResidents(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Users
            .AsNoTracking()
            .Where(u => u.EstateId == EstateId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            var pattern = $"%{s}%";
            q = q.Where(u =>
                EF.Functions.ILike(u.Name, pattern) ||
                EF.Functions.ILike(u.Phone, pattern) ||
                (u.HouseNumber != null && EF.Functions.ILike(u.HouseNumber, pattern)));
        }

        var total = await q.CountAsync(ct);

        var items = await q
            .OrderBy(u => u.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new AdminResidentDto(
                u.Id,
                u.Name,
                u.Phone,
                u.HouseNumber,
                u.Role.ToString(),
                !u.IsActive
                ? "Inactive"
                : u.DeviceRegisteredAt == null
                    ? "Pending"
                    : "Active"))
            .ToListAsync(ct);

        return Ok(new PagedResponse<AdminResidentDto>(items, page, pageSize, total));
    }

    // ---------------------------------------------------------------
    // POST /admin/residents   — the invite-only registration entry point
    // ---------------------------------------------------------------
    [HttpPost("residents")]
    public async Task<ActionResult<AdminResidentDto>> CreateResident(
        [FromBody] CreateResidentRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { error = "name_required" });

        if (string.IsNullOrWhiteSpace(req.HouseNumber))
            return BadRequest(new { error = "unit_required" });

        if (!PhoneNumber.TryNormalise(req.Phone, out var phone))
            return BadRequest(new { error = "invalid_phone" });

        if (!Enum.TryParse<UserRole>(req.Role, ignoreCase: true, out var role))
            return BadRequest(new { error = "invalid_role" });

        // Phone must be globally unique — Firebase identity is the phone number
        var exists = await _db.Users.AnyAsync(u => u.Phone == phone, ct);
        if (exists)
            return Conflict(new { error = "duplicate_phone" });

        var user = new User
        {
            Id = Guid.NewGuid(),
            EstateId = EstateId,
            Name = req.Name.Trim(),
            Phone = phone,
            HouseNumber = req.HouseNumber.Trim(),
            Role = role,
            IsActive = true,
            ProfileCompleted = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) // unique index race
        {
            return Conflict(new { error = "duplicate_phone" });
        }

        var dto = new AdminResidentDto(
            user.Id, user.Name, user.Phone, user.HouseNumber,
            user.Role.ToString(), "Pending");

        return CreatedAtAction(nameof(GetResidents), new { }, dto);
    }

    // ---------------------------------------------------------------
    // PATCH /admin/residents/{id}
    // ---------------------------------------------------------------
    [HttpPatch("residents/{id:guid}")]
    public async Task<ActionResult<AdminResidentDto>> UpdateResident(
        Guid id,
        [FromBody] UpdateResidentRequest req,
        CancellationToken ct)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.EstateId == EstateId, ct);

        if (user is null) return NotFound(new { error = "not_found" });

        if (req.HouseNumber is not null)
        {
            if (string.IsNullOrWhiteSpace(req.HouseNumber))
                return BadRequest(new { error = "unit_required" });
            user.HouseNumber = req.HouseNumber.Trim();
        }

        if (req.IsActive is bool active)
        {
            user.IsActive = active;

            // Deactivating cuts the session: clear the device lock so a
            // reactivated user re-registers cleanly on next login.
            if (!active)
            {
                user.ActiveDeviceId = null;
                user.DeviceRegisteredAt = null;
            }
        }

        await _db.SaveChangesAsync(ct);

        return Ok(new AdminResidentDto(
            user.Id, user.Name, user.Phone, user.HouseNumber,
            user.Role.ToString(),
            !user.IsActive
                ? "Inactive"
                : (user.DeviceRegisteredAt == null && !user.ProfileCompleted)
                    ? "Pending"
                    : "Active"));
    }

    public record SetPasswordRequest(string Phone, string Email, string Password);

    [HttpPost("dev/set-password")]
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