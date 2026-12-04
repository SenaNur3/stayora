using Microsoft.EntityFrameworkCore;
using Stayora.Domain;

namespace Stayora.Infrastructure;

public sealed class StayoraDb(DbContextOptions<StayoraDb> options) : DbContext(options)
{
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<HotelManager> HotelManagers => Set<HotelManager>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("stayora");
        model.Entity<BlogPost>().HasIndex(p => p.Slug).IsUnique();
        model.Entity<BlogPost>().HasIndex(p => p.PublishedAt);
        model.Entity<BlogPost>().Property(p => p.Slug).HasMaxLength(120);
        model.Entity<BlogPost>().Property(p => p.Title).HasMaxLength(120);
        model.Entity<BlogPost>().Property(p => p.Excerpt).HasMaxLength(200);
        model.Entity<BlogPost>().Property(p => p.SeoTitle).HasMaxLength(65);
        model.Entity<BlogPost>().Property(p => p.SeoDescription).HasMaxLength(160);
        model.Entity<User>().HasIndex(x => x.Email).IsUnique();
        model.Entity<User>().Property(x => x.Role).HasConversion<string>().HasMaxLength(20);

        model.Entity<RoleDefinition>().ToTable("Roles").HasKey(x => x.Name);
        model.Entity<RoleDefinition>().Property(x => x.Name).HasConversion<string>().HasMaxLength(20);
        model.Entity<RoleDefinition>().HasData(Enum.GetValues<Role>().Select(role => new RoleDefinition(role)));
        model.Entity<User>().SplitToTable("UserRoles", table =>
        {
            table.Property(x => x.Id).HasColumnName("UserId");
            table.Property(x => x.Role);
        });
        model.Entity<HotelImage>().ToTable("HotelImages").HasKey(x => new { x.HotelId, x.Position });
        model.Entity<RoomImage>().ToTable("RoomImages").HasKey(x => new { x.RoomId, x.Position });
        model.Entity<Hotel>().HasMany(x => x.Gallery).WithOne().HasForeignKey(x => x.HotelId);
        model.Entity<Room>().HasMany(x => x.Gallery).WithOne().HasForeignKey(x => x.RoomId);
        model.Entity<Amenity>().ToTable("Amenities").HasKey(x => x.Name);
        model.Entity<Amenity>().HasData(new[] { "Wi-Fi", "Havuz", "Spa", "Kahvaltı", "Ücretsiz iptal", "Otopark", "Deniz manzarası" }.Select(a => new Amenity(a)));
        model.Entity<RoomAmenity>().ToTable("RoomAmenities").HasKey(x => new { x.RoomId, x.AmenityName });
        model.Entity<RoomAmenity>().HasOne<Amenity>().WithMany().HasForeignKey(x => x.AmenityName);
        model.Entity<Room>().HasMany(x => x.Facilities).WithOne().HasForeignKey(x => x.RoomId);
        model.Entity<ReservationGuest>().ToTable("ReservationGuests").HasKey(x => new { x.ReservationId, x.Position });
        model.Entity<Reservation>().HasMany(x => x.Guests).WithOne().HasForeignKey(x => x.ReservationId);
        model.Entity<Payment>().ToTable("Payments", t => t.HasCheckConstraint("simulated_amount", "\"Amount\" >= 0 AND \"Status\" = 'Simulated'"))
            .HasKey(x => x.ReservationId);
        model.Entity<Payment>().Property(x => x.Amount).HasPrecision(14, 2);
        model.Entity<Reservation>().HasOne(x => x.Payment).WithOne().HasForeignKey<Payment>(x => x.ReservationId);
        model.Entity<Hotel>().HasIndex(x => x.Slug).IsUnique();
        model.Entity<Hotel>().HasIndex(x => new { x.City, x.Active });
        model.Entity<Hotel>().Property(x => x.Rating).HasPrecision(3, 1);
        model.Entity<Room>().Property(x => x.Price).HasPrecision(12, 2);
        model.Entity<Room>().HasAlternateKey(x => new { x.Id, x.HotelId });
        model.Entity<HotelManager>().HasKey(x => new { x.HotelId, x.UserId });
        model.Entity<Favorite>().HasKey(x => new { x.UserId, x.HotelId });
        model.Entity<Review>().HasIndex(x => new { x.UserId, x.HotelId }).IsUnique();
        model.Entity<Review>().HasOne<Hotel>().WithMany().HasForeignKey(x => x.HotelId);
        model.Entity<Reservation>().HasIndex(x => x.Number).IsUnique();
        model.Entity<Reservation>().HasIndex(x => new { x.RoomId, x.CheckInDate, x.CheckOutDate });
        model.Entity<Reservation>().HasIndex(x => new { x.UserId, x.CreatedAt });
        model.Entity<Reservation>().HasOne(x => x.Room).WithMany()
            .HasForeignKey(x => new { x.RoomId, x.HotelId }).HasPrincipalKey(x => new { x.Id, x.HotelId });
        model.Entity<Reservation>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        model.Entity<Reservation>().Property(x => x.TotalPrice).HasPrecision(14, 2);
        model.Entity<Reservation>().Property(x => x.Tax).HasPrecision(14, 2);
        model.Entity<OutboxMessage>().HasIndex(x => new { x.PublishedAt, x.CreatedAt });
        model.Entity<Notification>().HasIndex(x => new { x.UserId, x.CreatedAt });
        model.Entity<Notification>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<RefreshToken>().HasKey(x => x.Hash);
        model.Entity<RefreshToken>().HasIndex(x => x.FamilyId);
        model.Entity<PasswordResetToken>().HasKey(x => x.Hash);

        model.Entity<HotelManager>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<HotelManager>().HasOne<Hotel>().WithMany().HasForeignKey(x => x.HotelId);
        model.Entity<Favorite>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<Favorite>().HasOne<Hotel>().WithMany().HasForeignKey(x => x.HotelId);
        model.Entity<RefreshToken>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<PasswordResetToken>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);

        model.Entity<Hotel>().ToTable(t => t.HasCheckConstraint("hotel_stars", "\"Stars\" BETWEEN 1 AND 5"));
        model.Entity<Room>().ToTable(t => t.HasCheckConstraint("room_values", "\"Price\" > 0 AND \"Capacity\" BETWEEN 1 AND 12"));
        model.Entity<Reservation>().ToTable(t => t.HasCheckConstraint("reservation_dates", "\"CheckOutDate\" > \"CheckInDate\" AND \"GuestCount\" > 0 AND \"TotalPrice\" >= 0"));
        model.Entity<Review>().ToTable(t => t.HasCheckConstraint("review_rating", "\"Rating\" BETWEEN 1 AND 5"));
    }
}
