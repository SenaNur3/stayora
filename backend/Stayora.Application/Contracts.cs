using FluentValidation;
using Stayora.Domain;

namespace Stayora.Application;

public record RegisterInput(string Name, string Email, string Password);
public record LoginInput(string Email, string Password);
public record ForgotInput(string Email);
public record ResetInput(string Email, string Token, string Password);
public record ChangePasswordInput(string CurrentPassword, string Password);
public record ProfileInput(string Name, string? Phone);
public record StaffInput(string Name, string Email, string Password, Role Role);
public record UserInput(string Name, string? Phone, bool Active, Role Role);
public record BookingInput(Guid RoomId, DateOnly CheckInDate, DateOnly CheckOutDate, string[] Guests);
public record HotelInput(string Name, string Slug, string City, string Address, string Description, string Type,
    string? Phone, string? Email, TimeOnly CheckIn, TimeOnly CheckOut, int Stars, bool Active, string[] Amenities, string[] Images);
public record RoomInput(string Name, string Bed, string Description, int Capacity, decimal Price, bool Active, string[] Amenities, string[] Images);
public record ReviewInput(int Rating, string Body);
public record AssignmentInput(Guid UserId);
public record UserView(Guid Id, string Email, string Name, string Phone, Role Role, bool Active, DateTimeOffset CreatedAt);
public record SessionView(string AccessToken, UserView User);
public record HotelCard(Guid Id, string Slug, string Name, string City, string Address, int Stars, decimal Rating,
    decimal? Price, string Type, string[] Amenities, string[] Images);
public record RoomView(Guid Id, Guid HotelId, string Name, string Bed, string Description, int Capacity, decimal Price,
    bool Active, string[] Amenities, string[] Images, bool Available);
public record BookingView(Guid Id, string Number, Guid UserId, string Customer, string Hotel, string Room,
    DateOnly CheckInDate, DateOnly CheckOutDate, int GuestCount, decimal TotalPrice, decimal Tax, string Currency,
    ReservationStatus Status, DateTimeOffset CreatedAt);
public record Page<T>(T[] Items, int Total, int Number, int Size);

public sealed class RegisterValidator : AbstractValidator<RegisterInput>
{
    public RegisterValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().Length(10, 128);
    }
}

public sealed class BookingValidator : AbstractValidator<BookingInput>
{
    public BookingValidator()
    {
        RuleFor(x => x.RoomId).NotEmpty();
        RuleFor(x => x.CheckInDate).GreaterThanOrEqualTo(_ => BookingRules.Today);
        RuleFor(x => x.CheckOutDate).GreaterThan(x => x.CheckInDate)
            .Must((x, end) => BookingRules.Nights(x.CheckInDate, end) <= 30);
        RuleFor(x => x.Guests).NotEmpty().Must(x => x.Length <= 12);
        RuleForEach(x => x.Guests).NotEmpty().MaximumLength(100);
    }
}

public static class BookingRules
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Istanbul));
    public static int Nights(DateOnly start, DateOnly end) => end.DayNumber - start.DayNumber;
    public static decimal Tax(decimal subtotal) => decimal.Round(subtotal * 0.10m, 2, MidpointRounding.AwayFromZero);
}
