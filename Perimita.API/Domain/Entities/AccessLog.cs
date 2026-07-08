namespace Perimita.API.Domain.Entities;   

public class AccessLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public Guid? VisitorId { get; set; }
    public Guid ScannedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public AccessStatus Status { get; set; } = AccessStatus.Pending;
    public DateTime AccessedAt { get; set; } = DateTime.UtcNow;  
    public EntryType EntryType { get; set; }
    public string? DenyReason { get; set; }

    // Navigation
    public Estate Estate { get; set; } = null!;
    public Visitor? Visitor { get; set; }        // nullable — matches Guid? VisitorId
    public User? ScannedByUser { get; set; }
}