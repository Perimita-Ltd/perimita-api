namespace Perimita.API.Domain.Entities;

public class Visitor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public Guid InvitedBy { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string AccessCode { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public int? MaxUses { get; set; } = 1;
    public int UseCount { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsRevoked { get; set; } = false;

    // Navigation
    public Estate Estate { get; set; } = null!;
    public User InvitedByUser { get; set; } = null!;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow;
}