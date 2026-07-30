namespace Perimita.API.Application.Admin;

public record VisitorsTodayDto(int Total, int Entered, int Pending);

public record AdminStatsResponse(
    int TotalResidents,
    int ResidentsAddedThisMonth,
    VisitorsTodayDto VisitorsToday,
    int DeniedToday,
    object? DuesCollected            // null until the payments module lands
);

public record AdminResidentDto(
    Guid Id,
    string Name,
    string Phone,
    string? HouseNumber,
    string Role,
    string Status                    // Active | Pending | Inactive
);

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public record CreateResidentRequest(
    string Name,
    string Phone,
    string HouseNumber,
    string Role                      // Resident | Guard | Admin
);

public record UpdateResidentRequest(
    string? HouseNumber,
    bool? IsActive
);