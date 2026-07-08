using Microsoft.EntityFrameworkCore;
using Perimita.API.Domain.Entities;

namespace Perimita.API.Infrastructure.Persistence;

public class PerimitaDbContext : DbContext
{
    public PerimitaDbContext(DbContextOptions<PerimitaDbContext> options)
        : base(options) { }

    public DbSet<Estate> Estates => Set<Estate>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Visitor> Visitors => Set<Visitor>();
    public DbSet<AccessLog> AccessLogs => Set<AccessLog>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Estate
        modelBuilder.Entity<Estate>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired();
        });

        // User — unique phone per estate
        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EstateId, x.Phone }).IsUnique();
            e.Property(x => x.Role).HasConversion<string>();
            e.HasOne(x => x.Estate)
             .WithMany(x => x.Users)
             .HasForeignKey(x => x.EstateId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // Visitor
        modelBuilder.Entity<Visitor>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.AccessCode).IsUnique();

            e.HasOne(x => x.InvitedByUser)
             .WithMany()
             .HasForeignKey(x => x.InvitedBy);   
            e.HasOne(x => x.Estate)
             .WithMany()
             .HasForeignKey(x => x.EstateId);
        });
        modelBuilder.Entity<AccessLog>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.EntryType).HasConversion<string>();
            e.HasOne(x => x.ScannedByUser).WithMany().HasForeignKey(x => x.ScannedById);
            e.HasOne(x => x.Visitor).WithMany().HasForeignKey(x => x.VisitorId);
        });
    }
}