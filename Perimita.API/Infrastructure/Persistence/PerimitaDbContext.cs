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
    public DbSet<PanicAlert> PanicAlerts => Set<PanicAlert>();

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
            e.HasIndex(x => x.Email)
            .IsUnique()
            .HasFilter("\"Email\" IS NOT NULL");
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

        //Access Log
        modelBuilder.Entity<AccessLog>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.EntryType).HasConversion<string>();
            e.HasOne(x => x.ScannedByUser).WithMany().HasForeignKey(x => x.ScannedById);
            e.HasOne(x => x.Visitor).WithMany().HasForeignKey(x => x.VisitorId);
        });

        //Announcement
        modelBuilder.Entity<Announcement>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();
            e.HasOne(x => x.Estate).WithMany().HasForeignKey(x => x.EstateId);
            e.HasOne(x => x.PostedBy).WithMany().HasForeignKey(x => x.PostedById);
            e.HasIndex(x => new { x.EstateId, x.CreatedAt });   // the list query's exact shape
        });

        //PanicAlert

        modelBuilder.Entity<PanicAlert>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>();
            e.HasOne(x => x.Estate).WithMany().HasForeignKey(x => x.EstateId);
            e.HasOne(x => x.RaisedBy).WithMany().HasForeignKey(x => x.RaisedById);
            e.HasOne(x => x.RespondedBy).WithMany().HasForeignKey(x => x.RespondedById);
            e.HasIndex(x => new { x.EstateId, x.Status });
        });

    }
}