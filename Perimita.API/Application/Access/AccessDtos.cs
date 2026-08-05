using System.ComponentModel.DataAnnotations;

namespace Perimita.API.Application.Access;

public record CreateVisitorRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    string? Phone,
    ValidityOption Validity,        // Today | TwentyFourHours | Custom
    DateTime ValidFrom,             // window start (arrival time)
    DateTime ValidUntil,            // window end (expiry time)
    bool MultipleEntries
);

public enum ValidityOption { Today, TwentyFourHours, Custom }

public record VisitorResponse(
    Guid Id,
    string Name,
    string? Phone,
    string AccessCode,
    DateTime ValidFrom,
    DateTime ValidUntil,
    int? MaxUses,
    int UseCount,
    string Status,                  // active | used | expired | revoked
    DateTime CreatedAt
);

public record ScanRequest([Required] string Code);

public record ScanResponse(
    string Result,                  // granted | denied
    string? DenyReason,             // invalid_code | expired | already_used | revoked | not_yet_valid
    string? VisitorName,
    string? InvitedByName,
    string? HouseNumber,
    DateTime ScannedAt
);

public record AccessLogResponse(
    Guid Id,
    string? VisitorName,
    string? InvitedByName,      
    string? ScannedByName,
    string? AccessCode,         
    DateTime AccessedAt,
    string Status,
    string EntryType,         
    string? DenyReason
);
public record MyRecentVisitorResponse(
    Guid Id,
    string VisitorName,
    string EntryType,      // "Entry" | "Exit"
    DateTime AccessedAt
);
public record VisitorPagedResponse<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasMore => Page < TotalPages;
};