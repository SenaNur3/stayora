using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public sealed class ApiError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
    public static ApiError Missing() => new(404, "Kayıt bulunamadı.");
    public static ApiError Denied() => new(403, "Bu işlem için yetkiniz yok.");
    public static ApiError Invalid(string message) => new(400, message);
    public static ApiError Conflict(string message) => new(409, message);
}

public sealed class Access(StayoraDb db)
{
    public const string Staff = "SuperAdmin,Admin,HotelManager";
    public const string Admins = "SuperAdmin,Admin";
    public const string Super = "SuperAdmin";
    public static Guid Id(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sub")!);
    public static bool Manager(ClaimsPrincipal user) => user.IsInRole(nameof(Role.HotelManager));
    public IQueryable<Hotel> Hotels(ClaimsPrincipal user) => Manager(user)
        ? db.Hotels.Where(h => db.HotelManagers.Any(m => m.HotelId == h.Id && m.UserId == Id(user)))
        : db.Hotels;
    public async Task EnsureHotelAsync(ClaimsPrincipal user, Guid hotelId)
    {
        if (!await Hotels(user).AnyAsync(h => h.Id == hotelId)) throw ApiError.Missing();
    }

    public void Audit(HttpContext context, string action, string entity, object id, string detail = "")
    {
        var actor = Guid.TryParse(context.User.FindFirstValue("sub"), out var userId) ? userId : (Guid?)null;
        db.AuditLogs.Add(new(Guid.NewGuid(), actor, action, entity, id.ToString()!, context.Connection.RemoteIpAddress?.ToString(),
            detail, DateTimeOffset.UtcNow));
    }

    public void Event(string type, Guid? userId, string reference) =>
        db.Outbox.Add(new(Guid.NewGuid(), type, userId, reference, DateTimeOffset.UtcNow));

    public static UserView View(User user) => new(user.Id, user.Email, user.Name, user.Phone, user.Role, user.Active, user.CreatedAt);
    public static BookingView View(Reservation b) => new(b.Id, b.Number, b.UserId, b.User.Name, b.Hotel.Name, b.Room.Name,
        b.CheckInDate, b.CheckOutDate, b.GuestCount, b.TotalPrice, b.Tax, b.Currency, b.Status, b.CreatedAt);
    public static RoomView View(Room r, bool available = true) =>
        new(r.Id, r.HotelId, r.Name, r.Bed, r.Description, r.Capacity, r.Price, r.Active, r.Facilities.Select(a => a.AmenityName).Order().ToArray(),
            r.Gallery.OrderBy(i => i.Position).Select(i => i.Url).ToArray(), available);

    public static async Task<Page<T>> PageAsync<TEntity, T>(IQueryable<TEntity> query, int? page, int? size, Func<TEntity, T> map)
    {
        var number = Math.Clamp(page ?? 1, 1, 10000);
        var length = Math.Clamp(size ?? 12, 1, 100);
        var total = await query.CountAsync();
        var items = await query.Skip((number - 1) * length).Take(length).ToListAsync();
        return new(items.Select(map).ToArray(), total, number, length);
    }
}
