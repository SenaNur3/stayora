using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public static class AdminEndpoints
{
    public static void MapAdmin(this RouteGroupBuilder api)
    {
        var staff = api.MapGroup("/admin").RequireAuthorization(p => p.RequireRole(Access.Staff.Split(','))).WithTags("Yönetim");
        staff.MapGet("/dashboard", async (ClaimsPrincipal user, Access access, StayoraDb db, Cache cache) =>
            await cache.GetAsync($"dashboard:{(Access.Manager(user) ? Access.Id(user).ToString() : "global")}", () => StatsAsync(user, access, db), 45));
        staff.MapGet("/reports", async (ClaimsPrincipal user, Access access, StayoraDb db) => await StatsAsync(user, access, db));
        staff.MapGet("/hotels", async (int? page, int? size, string? search, ClaimsPrincipal user, Access access, StayoraDb db) =>
        {
            var query = access.Hotels(user);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.ToLowerInvariant().Trim();
                query = query.Where(h => h.Name.ToLower().Contains(term) || h.City.ToLower().Contains(term));
            }
            return await Access.PageAsync(query.OrderBy(h => h.Name).ThenBy(h => h.Id).Select(h => new
            {
                h.Id, h.Name, h.Slug, h.City, h.Address, h.Description, h.Type, h.Phone, h.Email, h.CheckIn, h.CheckOut,
                h.Stars, h.Active, h.Amenities, Images = h.Gallery.OrderBy(i => i.Position).Select(i => i.Url).ToArray(), ManagerId = db.HotelManagers.Where(m => m.HotelId == h.Id).Select(m => (Guid?)m.UserId).FirstOrDefault()
            }), page, size, h => h);
        });
        staff.MapGet("/rooms", async (Guid? hotelId, int? page, int? size, ClaimsPrincipal user, Access access, StayoraDb db) =>
            await Access.PageAsync(CatalogEndpoints.RoomMedia(CatalogEndpoints.ScopedRooms(db, access, user)).Where(r => hotelId == null || r.HotelId == hotelId)
                .OrderBy(r => r.Name).ThenBy(r => r.Id), page, size, r => Access.View(r)));
        staff.MapGet("/reviews", async (int? page, int? size, ClaimsPrincipal user, Access access, StayoraDb db) =>
            await Access.PageAsync(db.Reviews.Where(r => access.Hotels(user).Select(h => h.Id).Contains(r.HotelId))
                .OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
                .Select(r => new { r.Id, r.HotelId, Author = r.User.Name, r.Body, r.Rating, r.Visible, r.CreatedAt }), page, size, r => r));
        staff.MapPatch("/reviews/{id:guid}/visibility", async (Guid id, bool visible, HttpContext ctx, Access access, StayoraDb db, Cache cache) =>
        {
            var review = await db.Reviews.SingleOrDefaultAsync(r => r.Id == id && access.Hotels(ctx.User).Select(h => h.Id).Contains(r.HotelId))
                ?? throw ApiError.Missing();
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM stayora.\"Hotels\" WHERE \"Id\" = {review.HotelId} FOR UPDATE");
            review.Visible = visible;
            db.Entry(review).Property(r => r.Visible).IsModified = true;
            access.Audit(ctx, "ReviewVisibilityChanged", "Review", id, visible.ToString());
            await db.SaveChangesAsync();
            await CatalogEndpoints.UpdateRatingAsync(db, review.HotelId);
            await tx.CommitAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        });

        var admins = staff.MapGroup("").RequireAuthorization(p => p.RequireRole(Access.Admins.Split(',')));
        admins.MapGet("/users", async (string? search, Role? role, bool? active, DateOnly? from, DateOnly? to, int? page, int? size, StayoraDb db) =>
        {
            var query = db.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(u => u.Email.Contains(term) || u.Name.ToLower().Contains(term));
            }
            if (role != null) query = query.Where(u => u.Role == role);
            if (active != null) query = query.Where(u => u.Active == active);
            if (from is { } start) query = query.Where(u => u.CreatedAt >= Midnight(start));
            if (to is { } end && end < DateOnly.MaxValue) query = query.Where(u => u.CreatedAt < Midnight(end.AddDays(1)));
            return await Access.PageAsync(query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
                .Select(u => new { User = new UserView(u.Id, u.Email, u.Name, u.Phone, u.Role, u.Active, u.CreatedAt),
                    Reservations = db.Reservations.Count(b => b.UserId == u.Id) }), page, size, u => u);
        });
        admins.MapGet("/users/{id:guid}", async (Guid id, int? page, StayoraDb db) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id) ?? throw ApiError.Missing();
            var bookings = ReservationEndpoints.Details(db).Where(b => b.UserId == id);
            return new
            {
                user = Access.View(user),
                bookings = await Access.PageAsync(bookings.OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id), page, 20, Access.View),
                totalSpend = await bookings.Where(b => b.Status == ReservationStatus.Completed).SumAsync(b => b.TotalPrice)
            };
        });
        admins.MapPut("/users/{id:guid}", async (Guid id, UserInput input, HttpContext context, StayoraDb db, IdentityService identity, Access access, Cache cache) =>
        {
            IdentityEndpoints.ValidateProfile(input.Name, input.Phone);
            await using var tx = await db.Database.BeginTransactionAsync();
            await identity.LockUser(id);
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id) ?? throw ApiError.Missing();
            var super = context.User.IsInRole(Access.Super);
            if ((!super && (user.Role != Role.Customer || input.Role != Role.Customer)) ||
                (user.Role == Role.SuperAdmin && (input.Role != user.Role || !input.Active)) ||
                (user.Role != Role.SuperAdmin && input.Role == Role.SuperAdmin))
                throw ApiError.Denied();
            if (user.Active != input.Active || user.Role != input.Role) await identity.RevokeUser(id);
            if (user.Role == Role.HotelManager && input.Role != Role.HotelManager)
                await db.HotelManagers.Where(m => m.UserId == id).ExecuteDeleteAsync();
            (user.Name, user.Phone, user.Active, user.Role) = (input.Name.Trim(), input.Phone?.Trim() ?? "", input.Active, input.Role);
            access.Audit(context, "UserUpdated", "User", id);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            await cache.InvalidateAsync();
            return Access.View(user);
        });
        admins.MapPost("/staff", async (StaffInput input, RegisterValidator validator, HttpContext ctx, StayoraDb db, IdentityService identity, Access access, Cache cache) =>
        {
            if (input.Role is not (Role.Admin or Role.HotelManager)) throw ApiError.Invalid("Admin veya HotelManager rolünü seçin.");
            await validator.ValidateAndThrowAsync(new(input.Name, input.Email, input.Password));
            var user = new User { Name = input.Name.Trim(), Email = IdentityService.Normalize(input.Email), Role = input.Role };
            identity.SetPassword(user, input.Password);
            db.Users.Add(user);
            access.Audit(ctx, "StaffCreated", "User", user.Id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.Created($"/api/v1/admin/users/{user.Id}", Access.View(user));
        }).RequireAuthorization(p => p.RequireRole(Access.Super));
        admins.MapGet("/audit-logs", async (int? page, int? size, StayoraDb db) =>
            await Access.PageAsync(db.AuditLogs.OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
                .Select(a => new { a.Id, a.UserId, Actor = db.Users.Where(u => u.Id == a.UserId).Select(u => u.Name).FirstOrDefault(),
                    a.Action, a.Entity, a.EntityId, a.Ip, a.Detail, a.CreatedAt }), page, size, log => log));
        admins.MapGet("/notifications", async (int? page, int? size, StayoraDb db) =>
            await Access.PageAsync(db.Notifications.OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id).Select(n => new
                { n.Id, n.UserId, User = db.Users.Where(u => u.Id == n.UserId).Select(u => u.Name).FirstOrDefault(),
                    n.Type, n.Message, n.CreatedAt, n.ReadAt, DeliveryStatus = "Delivered" }), page, size, n => n));
    }

    private static DateTimeOffset Midnight(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    public record Chart(string Label, int Count, decimal Total);
    public record Dashboard(int? Users, int Hotels, int Rooms, int Reservations, int Pending, int Confirmed, int Cancelled, decimal Total,
        Chart[] Monthly, Chart[] Statuses, Chart[] TopHotels, Chart[] Cities, AuditLog[] Activity);

    private static async Task<Dashboard> StatsAsync(ClaimsPrincipal user, Access access, StayoraDb db)
    {
        var hotels = access.Hotels(user);
        var ids = hotels.Select(h => h.Id);
        var bookings = db.Reservations.Where(b => ids.Contains(b.HotelId));
        var states = await bookings.GroupBy(b => b.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(b => b.TotalPrice) }).ToListAsync();
        var today = BookingRules.Today;
        var start = new DateTimeOffset(today.Year, today.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-11);
        var monthly = await bookings.Where(b => b.CreatedAt >= start).GroupBy(b => new { b.CreatedAt.Year, b.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count(),
                Total = g.Sum(b => b.Status == ReservationStatus.Confirmed || b.Status == ReservationStatus.Completed ? b.TotalPrice : 0) }).ToListAsync();
        var top = await bookings.GroupBy(b => new { b.HotelId, b.Hotel.Name }).Select(g => new { Label = g.Key.Name, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Label).Take(5).ToArrayAsync();
        var cities = await bookings.GroupBy(b => b.Hotel.City).Select(g => new { Label = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Label).Take(8).ToArrayAsync();
        var logs = db.AuditLogs.AsQueryable();
        if (Access.Manager(user))
        {
            var hotelKeys = ids.Select(id => id.ToString());
            var bookingKeys = bookings.Select(b => b.Id.ToString());
            var roomKeys = db.Rooms.Where(r => ids.Contains(r.HotelId)).Select(r => r.Id.ToString());
            logs = logs.Where(l => (l.Entity == "Hotel" && hotelKeys.Contains(l.EntityId)) ||
                (l.Entity == "Reservation" && bookingKeys.Contains(l.EntityId)) || (l.Entity == "Room" && roomKeys.Contains(l.EntityId)));
        }
        int Count(ReservationStatus status) => states.SingleOrDefault(x => x.Status == status)?.Count ?? 0;
        return new(Access.Manager(user) ? null : await db.Users.CountAsync(), await hotels.CountAsync(), await db.Rooms.CountAsync(r => ids.Contains(r.HotelId)),
            states.Sum(s => s.Count), Count(ReservationStatus.Pending), Count(ReservationStatus.Confirmed), Count(ReservationStatus.Cancelled),
            states.Where(s => s.Status is ReservationStatus.Confirmed or ReservationStatus.Completed).Sum(s => s.Total),
            Enumerable.Range(0, 12).Select(i =>
            {
                var month = start.AddMonths(i);
                var row = monthly.SingleOrDefault(m => m.Year == month.Year && m.Month == month.Month);
                return new Chart(month.ToString("yyyy-MM"), row?.Count ?? 0, row?.Total ?? 0);
            }).ToArray(),
            Enum.GetValues<ReservationStatus>().Select(s => new Chart(s.ToString(), Count(s), 0)).ToArray(),
            top.Select(r => new Chart(r.Label, r.Count, 0)).ToArray(),
            cities.Select(r => new Chart(r.Label, r.Count, 0)).ToArray(),
            await logs.OrderByDescending(l => l.CreatedAt).ThenBy(l => l.Id).Take(10).ToArrayAsync());
    }
}
