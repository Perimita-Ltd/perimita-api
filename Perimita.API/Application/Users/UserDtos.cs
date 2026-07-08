using System.ComponentModel.DataAnnotations;

namespace Perimita.API.Application.Users;

public record UpdateProfileRequest(
    [StringLength(100, MinimumLength = 2)] string? Name
);

public record UserProfileResponse(
    Guid Id,
    string Name,
    string Phone,
    string Role,
    Guid EstateId,
    string? HouseNumber,
    bool ProfileCompleted
);