using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public static class ReservationEndpoints
{
    public static IQueryable<Reservation> Details(StayoraDb db) =>
        db.Reservations.Include(b => b.User).Include(b => b.Hotel).Include(b => b.Room);

    public static IQueryable<Reservation> Managed(StayoraDb db, Access access, ClaimsPrincipal user) =>
        Details(db).Where(b => access.Hotels(user).Select(h => h.Id).Contains(b.HotelId));

    public static void MapReservations(this RouteGroupBuilder api)
    {
        var bookings = api.MapGroup("/reservations").RequireAuthorization().WithTags("Rezervasyonlar");
        bookings.MapPost("/", async (BookingInput input, BookingValidator validator, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            await validator.ValidateAndThrowAsync(input);
            var id = Access.Id(context.User);
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM stayora.\"Rooms\" WHERE \"Id\" = {input.RoomId} FOR UPDATE");
            var room = await db.Rooms.Include(r => r.Hotel).SingleOrDefaultAsync(r => r.Id == input.RoomId && r.Active && r.Hotel.Active)
                ?? throw ApiError.Missing();
            if (input.Guests.Length > room.Capacity) throw ApiError.Invalid("Misafir sayısı oda kapasitesini aşıyor.");
            if (await CatalogEndpoints.Occupied(db, input.CheckInDate, input.CheckOutDate).AnyAsync(b => b.RoomId == room.Id))
                throw ApiError.Conflict("Oda seçilen tarihlerde müsait değil.");
            var subtotal = room.Price * BookingRules.Nights(input.CheckInDate, input.CheckOutDate);
            var tax = BookingRules.Tax(subtotal);
            var booking = new Reservation
            {
                Number = $"ST-{Guid.NewGuid():N}"[..15].ToUpperInvariant(), UserId = id, HotelId = room.HotelId, RoomId = room.Id,
                CheckInDate = input.CheckInDate, CheckOutDate = input.CheckOutDate, GuestCount = input.Guests.Length,
                Guests = input.Guests.Select((g, index) => new ReservationGuest(index, g.Trim())).ToList(),
                TotalPrice = subtotal + tax, Tax = tax, Status = ReservationStatus.Pending, Payment = new Payment { Amount = subtotal + tax }
            };
            db.Reservations.Add(booking);
            access.Audit(context, "ReservationCreated", "Reservation", booking.Id, booking.Number);
            access.Event("ReservationCreated", id, booking.Number);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            await cache.InvalidateAsync();
            return Results.Created($"/api/v1/reservations/{booking.Id}", Access.View(await Details(db).SingleAsync(b => b.Id == booking.Id)));
        }).RequireAuthorization(p => p.RequireRole(nameof(Role.Customer)));
        bookings.MapGet("/my", async (int? page, int? size, ReservationStatus? status, ClaimsPrincipal user, StayoraDb db) =>
            await Access.PageAsync(Details(db).Where(b => b.UserId == Access.Id(user) && (status == null || b.Status == status))
                .OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id), page, size, Access.View));
        bookings.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, StayoraDb db) =>
        {
            var b = await Details(db).Include(b => b.Guests).Include(b => b.Payment).SingleOrDefaultAsync(b => b.Id == id && b.UserId == Access.Id(user)) ?? throw ApiError.Missing();
            return new { booking = Access.View(b), guests = b.Guests.OrderBy(g => g.Position).Select(g => g.Name),
                payment = b.Payment is null ? null : new { b.Payment.Status, b.Payment.Amount, b.Payment.Currency } };
        });
        bookings.MapPatch("/{id:guid}/cancel", (Guid id, HttpContext ctx, StayoraDb db, Access access, Cache cache) =>
            Transition(id, ReservationStatus.Cancelled, true, ctx, db, access, cache));

        var admin = api.MapGroup("/admin/reservations").RequireAuthorization(p => p.RequireRole(Access.Staff.Split(','))).WithTags("Rezervasyon yönetimi");
        admin.MapGet("/", async (string? search, ReservationStatus? status, int? page, int? size, ClaimsPrincipal user, Access access, StayoraDb db) =>
        {
            var query = Managed(db, access, user);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(b => b.Number.ToLower().Contains(term) || b.User.Name.ToLower().Contains(term) || b.Hotel.Name.ToLower().Contains(term));
            }
            if (status != null) query = query.Where(b => b.Status == status);
            return await Access.PageAsync(query.OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id), page, size, Access.View);
        });
        admin.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, StayoraDb db, Access access) =>
        {
            var b = await Managed(db, access, user).Include(b => b.Guests).Include(b => b.Payment).SingleOrDefaultAsync(b => b.Id == id) ?? throw ApiError.Missing();
            return new { booking = Access.View(b), guests = b.Guests.OrderBy(g => g.Position).Select(g => g.Name),
                payment = b.Payment is null ? null : new { b.Payment.Status, b.Payment.Amount, b.Payment.Currency } };
        });
        foreach (var (action, status) in new (string, ReservationStatus)[]
        {
            ("confirm", ReservationStatus.Confirmed), ("reject", ReservationStatus.Rejected),
            ("cancel", ReservationStatus.Cancelled), ("complete", ReservationStatus.Completed)
        })
            admin.MapPatch($"/{{id:guid}}/{action}", (Guid id, HttpContext ctx, StayoraDb db, Access access, Cache cache) =>
                Transition(id, status, false, ctx, db, access, cache));

        var account = api.MapGroup("/account").RequireAuthorization().WithTags("Hesap");
        account.MapGet("/favorites", async (int? page, int? size, ClaimsPrincipal user, StayoraDb db) =>
        {
            var query = db.Hotels.Where(h => h.Active && db.Favorites.Any(f => f.HotelId == h.Id && f.UserId == Access.Id(user)))
                .OrderBy(h => h.Name).ThenBy(h => h.Id).Select(h => new HotelCard(h.Id, h.Slug, h.Name, h.City, h.Address, h.Stars, h.Rating,
                    h.Rooms.Where(r => r.Active).Min(r => (decimal?)r.Price), h.Type, h.Amenities, h.Gallery.OrderBy(i => i.Position).Select(i => i.Url).ToArray()));
            return await Access.PageAsync(query, page, size, h => h);
        });
        account.MapPut("/favorites/{hotelId:guid}", async (Guid hotelId, ClaimsPrincipal user, StayoraDb db) =>
        {
            if (!await db.Hotels.AnyAsync(h => h.Id == hotelId && h.Active)) throw ApiError.Missing();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO stayora."Favorites" ("UserId","HotelId") VALUES ({Access.Id(user)},{hotelId}) ON CONFLICT DO NOTHING
                """);
            return Results.NoContent();
        });
        account.MapDelete("/favorites/{hotelId:guid}", async (Guid hotelId, ClaimsPrincipal user, StayoraDb db) =>
        {
            await db.Favorites.Where(f => f.HotelId == hotelId && f.UserId == Access.Id(user)).ExecuteDeleteAsync();
            return Results.NoContent();
        });
        account.MapGet("/notifications", async (int? page, int? size, ClaimsPrincipal user, StayoraDb db) =>
            await Access.PageAsync(db.Notifications.Where(n => n.UserId == Access.Id(user)).OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id),
                page, size, n => new { n.Id, n.Type, n.Message, n.CreatedAt, n.ReadAt }));
        account.MapPatch("/notifications/{id:guid}/read", async (Guid id, ClaimsPrincipal user, StayoraDb db) =>
        {
            var updated = await db.Notifications.Where(n => n.Id == id && n.UserId == Access.Id(user))
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.ReadAt ?? DateTimeOffset.UtcNow));
            return updated == 0 ? Results.NotFound() : Results.NoContent();
        });
    }

    private static async Task<IResult> Transition(Guid id, ReservationStatus status, bool own, HttpContext context,
        StayoraDb db, Access access, Cache cache)
    {
        var query = own ? Details(db).Where(b => b.UserId == Access.Id(context.User)) : Managed(db, access, context.User);
        await using var tx = await db.Database.BeginTransactionAsync();
        var room = await query.Where(b => b.Id == id).Select(b => (Guid?)b.RoomId).SingleOrDefaultAsync() ?? throw ApiError.Missing();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM stayora.\"Rooms\" WHERE \"Id\" = {room} FOR UPDATE");
        var b = await query.SingleOrDefaultAsync(b => b.Id == id) ?? throw ApiError.Missing();
        if (!b.CanTransitionTo(status, BookingRules.Today)) throw ApiError.Conflict("Bu rezervasyon için durum değişikliği yapılamaz.");
        if (status == ReservationStatus.Confirmed && (!b.Room.Active || !b.Hotel.Active))
            throw ApiError.Conflict("Pasif tesis veya oda için rezervasyon onaylanamaz.");
        b.Status = status;
        b.UpdatedAt = DateTimeOffset.UtcNow;
        access.Audit(context, $"Reservation{status}", "Reservation", b.Id, b.Number);
        access.Event($"Reservation{status}", b.UserId, b.Number);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await cache.InvalidateAsync();
        return Results.Ok(Access.View(b));
    }
}
