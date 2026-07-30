namespace Perimita.API.Domain.Entities;

public class PanicAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public Guid RaisedById { get; set; }
    public DateTime RaisedAt { get; set; } = DateTime.UtcNow;
    public Guid? RespondedById { get; set; }
    public DateTime? RespondedAt { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Active;

    public Estate Estate { get; set; } = null!;
    public User RaisedBy { get; set; } = null!;
    public User? RespondedBy { get; set; }
}

public enum AlertStatus { Active, Responded, Resolved }