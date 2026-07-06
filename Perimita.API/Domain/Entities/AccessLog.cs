namespace Perimita.API.Domain.Entities;

public class AccessLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public Guid VisitorId { get; set; }
    public AccessStatus Status { get; set; } = AccessStatus.Pending;
    public DateTime AccessedAt { get; set; } = DateTime.Now;

    // Navigation
    public Estate Estate { get; set; } = null!;
    public Visitor Visitor { get; set; } = null!;
}
