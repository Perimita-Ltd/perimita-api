using System.ComponentModel.DataAnnotations;

namespace Perimita.API.Application.Announcements;

public record CreateAnnouncementRequest(
    [Required, StringLength(150, MinimumLength = 3)] string Title,
    [Required, StringLength(4000, MinimumLength = 3)] string Body,
    bool IsUrgent,
    DateTime? ExpiresAt
);

public record AnnouncementResponse(
    Guid Id,
    string Title,
    string Body,
    bool IsUrgent,
    string PostedByName,
    DateTime CreatedAt,
    DateTime? ExpiresAt
);