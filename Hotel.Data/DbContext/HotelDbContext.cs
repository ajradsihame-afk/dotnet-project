using Hotel.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Data;

public class HotelDbContext : DbContext
{
    public HotelDbContext(DbContextOptions<HotelDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<RoomImage> RoomImages => Set<RoomImage>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(150).IsRequired();
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<Client>(e =>
        {
            e.HasOne(c => c.User).WithOne(u => u.Client)
             .HasForeignKey<Client>(c => c.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Room>(e =>
        {
            e.HasIndex(r => r.Number).IsUnique();
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<RoomType>().Property(r => r.PricePerNight).HasPrecision(10, 2);

        b.Entity<Reservation>(e =>
        {
            e.HasIndex(r => r.Reference).IsUnique();
            e.Property(r => r.TotalAmount).HasPrecision(10, 2);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(r => r.Client).WithMany(c => c.Reservations)
             .HasForeignKey(r => r.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Room).WithMany(r => r.Reservations)
             .HasForeignKey(r => r.RoomId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(10, 2);
            e.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
        });

    }
}