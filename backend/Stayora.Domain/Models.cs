namespace Stayora.Domain;

public enum Role { SuperAdmin, Admin, HotelManager, Customer }
public enum ReservationStatus { Pending, Confirmed, Rejected, Cancelled, Completed }

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Email { get; set; }
    public required string Name { get; set; }
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public Role Role { get; set; } = Role.Customer;
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Hotel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public required string City { get; set; }
    public required string Address { get; set; }
    public required string Description { get; set; }
    public string Type { get; set; } = "Otel";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public TimeOnly CheckIn { get; set; } = new(14, 0);
    public TimeOnly CheckOut { get; set; } = new(12, 0);
    public int Stars { get; set; }
    public decimal Rating { get; set; }
    public bool Active { get; set; } = true;
    public string[] Amenities { get; set; } = [];
    public List<HotelImage> Gallery { get; set; } = [];
    public ICollection<Room> Rooms { get; set; } = [];
}

public sealed class Room
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;
    public required string Name { get; set; }
    public string Bed { get; set; } = "";
    public string Description { get; set; } = "";
    public int Capacity { get; set; }
    public decimal Price { get; set; }
    public bool Active { get; set; } = true;
    public List<RoomAmenity> Facilities { get; set; } = [];
    public List<RoomImage> Gallery { get; set; } = [];
}

public sealed class Reservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Number { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid HotelId { get; set; }
    public Hotel Hotel { get; set; } = null!;
    public Guid RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public DateOnly CheckInDate { get; set; }
    public DateOnly CheckOutDate { get; set; }
    public int GuestCount { get; set; }
    public List<ReservationGuest> Guests { get; set; } = [];
    public Payment? Payment { get; set; }
    public decimal TotalPrice { get; set; }
    public decimal Tax { get; set; }
    public string Currency { get; set; } = "TRY";
    public ReservationStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool CanTransitionTo(ReservationStatus next, DateOnly today) => (Status, next) switch
    {
        (ReservationStatus.Pending, ReservationStatus.Confirmed) => CheckOutDate > today,
        (ReservationStatus.Pending, ReservationStatus.Rejected or ReservationStatus.Cancelled) => true,
        (ReservationStatus.Confirmed, ReservationStatus.Cancelled) => today < CheckInDate,
        (ReservationStatus.Confirmed, ReservationStatus.Completed) => today >= CheckOutDate,
        _ => false
    };
}

public sealed record HotelManager(Guid HotelId, Guid UserId);
public sealed record Favorite(Guid UserId, Guid HotelId);
public sealed record Review(Guid Id, Guid HotelId, Guid UserId, int Rating, string Body, DateTimeOffset CreatedAt)
{
    public bool Visible { get; set; } = true;
    public User User { get; set; } = null!;
}
public sealed record AuditLog(Guid Id, Guid? UserId, string Action, string Entity, string EntityId, string? Ip, string Detail, DateTimeOffset CreatedAt);
public sealed record OutboxMessage(Guid Id, string Type, Guid? UserId, string Reference, DateTimeOffset CreatedAt)
{
    public DateTimeOffset? PublishedAt { get; set; }
}
public sealed record Notification(Guid Id, Guid? UserId, string Type, string Message, DateTimeOffset CreatedAt)
{
    public DateTimeOffset? ReadAt { get; set; }
}
public sealed record RefreshToken(string Hash, Guid UserId, Guid FamilyId, DateTimeOffset ExpiresAt)
{
    public DateTimeOffset? RevokedAt { get; set; }
}
public sealed record PasswordResetToken(string Hash, Guid UserId, DateTimeOffset ExpiresAt)
{
    public DateTimeOffset? UsedAt { get; set; }
}

public interface IPhoto
{
    int Position { get; }
    string Url { get; set; }
}
public sealed class HotelImage(int position, string url) : IPhoto
{
    public Guid HotelId { get; set; }
    public int Position { get; set; } = position;
    public string Url { get; set; } = url;
}
public sealed class RoomImage(int position, string url) : IPhoto
{
    public Guid RoomId { get; set; }
    public int Position { get; set; } = position;
    public string Url { get; set; } = url;
}
public sealed record Amenity(string Name);
public sealed record RoomAmenity(string AmenityName)
{
    public Guid RoomId { get; set; }
}
public sealed record ReservationGuest(int Position, string Name)
{
    public Guid ReservationId { get; set; }
}
public sealed class Payment
{
    public Guid ReservationId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TRY";
    public string Status { get; set; } = "Simulated";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record RoleDefinition(Role Name);
