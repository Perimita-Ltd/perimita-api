namespace Perimita.API.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EstateId { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string? HouseNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool ProfileCompleted { get; set; } = false;
    public string? ActiveDeviceId { get; set; }
    public DateTime? DeviceRegisteredAt { get; set; }
    public string? Description { get; set; } = string.Empty;

    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public DateTime? PasswordSetAt { get; set; }

    public string? ExpoPushToken { get; set; }
    // Navigation
    public Estate Estate { get; set; } = null!;
}