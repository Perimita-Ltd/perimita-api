namespace Perimita.API.Domain.Entities;

public class Announcement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public Guid PostedById { get; set; }
    public string Title { get; set; } = null!;
    public string Body { get; set; } = null!;
    public bool IsUrgent { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }   // optional auto-hide date

    // Navigation
    public Estate Estate { get; set; } = null!;
    public User PostedBy { get; set; } = null!;
}