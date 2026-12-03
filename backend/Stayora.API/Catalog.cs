using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public sealed class SearchQuery
{
    public string? City { get; init; }
    public string? Type { get; init; }
    public string? Amenities { get; init; }
    public decimal? Min { get; init; }
    public decimal? Max { get; init; }
    public decimal? Rating { get; init; }
    public int? Stars { get; init; }
    public int? Guests { get; init; }
    public DateOnly? Start { get; init; }
    public DateOnly? End { get; init; }
    public string? Sort { get; init; }
    public int? Page { get; init; }
    public int? Size { get; init; }

    public void Validate()
    {
        if ((Start is null) != (End is null) || Start >= End || Start < BookingRules.Today ||
            (Start is { } from && End is { } to && BookingRules.Nights(from, to) > 30))
            throw ApiError.Invalid("Geçerli bir tarih aralığı seçin. Konaklama en fazla 30 gece olabilir.");
        if (Guests is < 1 or > 12 || Min < 0 || Max < 0 || Min > Max || Stars is < 1 or > 5 || Rating is < 0 or > 5 ||
            City?.Length > 80 || Type?.Length > 80 || Amenities?.Length > 500)
            throw ApiError.Invalid("Arama filtrelerini kontrol edin.");
    }
}

public static class CatalogEndpoints
{
    private static readonly string[] Facilities = ["Wi-Fi", "Havuz", "Spa", "Kahvaltı", "Ücretsiz iptal", "Otopark", "Deniz manzarası"];

    public static void MapCatalog(this RouteGroupBuilder api)
    {
        var hotels = api.MapGroup("/hotels").WithTags("Tesisler");
        hotels.MapGet("/", async ([AsParameters] SearchQuery query, StayoraDb db, Cache cache) =>
        {
            query.Validate();
            return await cache.GetAsync($"search:{JsonSerializer.Serialize(query)}", () => SearchAsync(db, query));
        });
        hotels.MapGet("/popular", async (StayoraDb db, Cache cache) =>
            await cache.GetAsync("popular", () => SearchAsync(db, new() { Sort = "popular", Size = 6 }), 120));
        hotels.MapGet("/destinations", async (StayoraDb db, Cache cache) =>
            await cache.GetAsync("destinations", async () =>
                await db.Hotels.Where(h => h.Active).GroupBy(h => h.City)
                    .Select(g => new { City = g.Key, Count = g.Count() })
                    .OrderByDescending(d => d.Count).ThenBy(d => d.City)
                    .Select(d => new Destination(d.City, d.Count, db.Hotels.Where(h => h.Active && h.City == d.City)
                        .OrderByDescending(h => h.Rating).ThenBy(h => h.Id).Take(1)
                        .SelectMany(h => h.Gallery).OrderBy(i => i.Position).Select(i => i.Url).ToArray())).ToArrayAsync(), 180));
        hotels.MapGet("/{id:guid}", async (Guid id, StayoraDb db, Cache cache) =>
            (await cache.GetAsync($"hotel:{id}", () => DetailAsync(db.Hotels.Where(h => h.Id == id), db))) ?? throw ApiError.Missing());
        hotels.MapGet("/slug/{slug}", async (string slug, StayoraDb db, Cache cache) =>
        {
            if (slug.Length > 120) throw ApiError.Missing();
            return (await cache.GetAsync($"hotel:slug:{slug}", () => DetailAsync(db.Hotels.Where(h => h.Slug == slug), db))) ?? throw ApiError.Missing();
        });
        hotels.MapGet("/{id:guid}/rooms", async (Guid id, DateOnly? start, DateOnly? end, int? guests, StayoraDb db) =>
        {
            new SearchQuery { Start = start, End = end, Guests = guests }.Validate();
            if (!await db.Hotels.AnyAsync(h => h.Id == id && h.Active)) throw ApiError.Missing();
            var rooms = await RoomMedia(db.Rooms).Where(r => r.HotelId == id && r.Active).OrderBy(r => r.Price).ToListAsync();
            var unavailable = await Occupied(db, start, end).Where(b => b.HotelId == id).Select(b => b.RoomId).Distinct().ToListAsync();
            return rooms.Select(r => Access.View(r, !unavailable.Contains(r.Id) && r.Capacity >= (guests ?? 1)));
        });
        api.MapGet("/rooms/{id:guid}", async (Guid id, StayoraDb db) =>
        {
            var room = await RoomMedia(db.Rooms).Include(r => r.Hotel).SingleOrDefaultAsync(r => r.Id == id && r.Active && r.Hotel.Active) ?? throw ApiError.Missing();
            return new { room = Access.View(room), hotel = room.Hotel.Name, room.Hotel.Slug, room.Hotel.City };
        }).WithTags("Tesisler");

        var staff = hotels.MapGroup("").RequireAuthorization(p => p.RequireRole(Access.Staff.Split(',')));
        staff.MapPost("/", async (HotelInput input, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            var h = new Hotel { Name = "", City = "", Slug = "", Description = "", Address = "" };
            Apply(h, input);
            db.Hotels.Add(h);
            access.Audit(context, "HotelCreated", "Hotel", h.Id);
            access.Event("HotelCreated", null, h.Name);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.Created($"/api/v1/hotels/{h.Id}", Card(h));
        }).RequireAuthorization(p => p.RequireRole(Access.Admins.Split(',')));
        staff.MapPut("/{id:guid}", async (Guid id, HotelInput input, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            var h = await access.Hotels(context.User).Include(h => h.Gallery).SingleOrDefaultAsync(h => h.Id == id) ?? throw ApiError.Missing();
            Apply(h, input);
            access.Audit(context, "HotelUpdated", "Hotel", h.Id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        });
        staff.MapDelete("/{id:guid}", async (Guid id, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            var h = await access.Hotels(context.User).Include(h => h.Gallery).SingleOrDefaultAsync(h => h.Id == id) ?? throw ApiError.Missing();
            h.Active = false;
            access.Audit(context, "HotelDeactivated", "Hotel", id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        });
        staff.MapPut("/{id:guid}/manager", async (Guid id, AssignmentInput input, HttpContext context, StayoraDb db, Access access, Cache cache, IdentityService identity) =>
        {
            await access.EnsureHotelAsync(context.User, id);
            await using var tx = await db.Database.BeginTransactionAsync();
            await identity.LockUser(input.UserId);
            if (!await db.Users.AnyAsync(u => u.Id == input.UserId && u.Active && u.Role == Role.HotelManager))
                throw ApiError.Invalid("Etkin bir tesis yöneticisi seçin.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM stayora.\"Hotels\" WHERE \"Id\" = {id} FOR UPDATE");
            await db.HotelManagers.Where(x => x.HotelId == id).ExecuteDeleteAsync();
            db.HotelManagers.Add(new(id, input.UserId));
            access.Audit(context, "ManagerAssigned", "Hotel", id, input.UserId.ToString());
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(Access.Admins.Split(',')));
        staff.MapPost("/{id:guid}/rooms", async (Guid id, RoomInput input, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            await access.EnsureHotelAsync(context.User, id);
            var room = new Room { HotelId = id, Name = "" };
            Apply(room, input);
            db.Rooms.Add(room);
            access.Audit(context, "RoomCreated", "Room", room.Id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.Created($"/api/v1/rooms/{room.Id}", Access.View(room));
        });

        var rooms = api.MapGroup("/rooms").WithTags("Odalar").RequireAuthorization(p => p.RequireRole(Access.Staff.Split(',')));
        rooms.MapPut("/{id:guid}", async (Guid id, RoomInput input, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            var r = await RoomMedia(ScopedRooms(db, access, context.User)).SingleOrDefaultAsync(r => r.Id == id) ?? throw ApiError.Missing();
            Apply(r, input);
            access.Audit(context, "RoomUpdated", "Room", id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        });
        rooms.MapDelete("/{id:guid}", async (Guid id, HttpContext context, StayoraDb db, Access access, Cache cache) =>
        {
            var r = await RoomMedia(ScopedRooms(db, access, context.User)).SingleOrDefaultAsync(r => r.Id == id) ?? throw ApiError.Missing();
            r.Active = false;
            access.Audit(context, "RoomDeactivated", "Room", id);
            await db.SaveChangesAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        });
        rooms.MapGet("/{id:guid}/calendar", async (Guid id, ClaimsPrincipal user, StayoraDb db, Access access) =>
        {
            if (!await ScopedRooms(db, access, user).AnyAsync(r => r.Id == id)) throw ApiError.Missing();
            return await db.Reservations.Where(b => b.RoomId == id && b.CheckOutDate >= BookingRules.Today &&
                    (b.Status == ReservationStatus.Pending || b.Status == ReservationStatus.Confirmed))
                .OrderBy(b => b.CheckInDate).Take(100)
                .Select(b => new { b.CheckInDate, b.CheckOutDate, b.Status }).ToArrayAsync();
        });

        api.MapPost("/admin/images", UploadAsync).WithTags("Tesisler")
            .RequireAuthorization(p => p.RequireRole(Access.Staff.Split(','))).DisableAntiforgery();

        api.MapPost("/hotels/{id:guid}/reviews", async (Guid id, ReviewInput input, ClaimsPrincipal user, StayoraDb db, Cache cache) =>
        {
            if (input.Rating is < 1 or > 5 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 1500)
                throw ApiError.Invalid("Yorum ve 1–5 arasında puan girin.");
            var userId = Access.Id(user);
            if (!await db.Reservations.AnyAsync(b => b.HotelId == id && b.UserId == userId && b.Status == ReservationStatus.Completed))
                throw ApiError.Denied();
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM stayora.\"Hotels\" WHERE \"Id\" = {id} FOR UPDATE");
            db.Reviews.Add(new(Guid.NewGuid(), id, userId, input.Rating, input.Body.Trim(), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            await UpdateRatingAsync(db, id);
            await tx.CommitAsync();
            await cache.InvalidateAsync();
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(nameof(Role.Customer))).WithTags("Tesisler");
    }

    public static IQueryable<Room> ScopedRooms(StayoraDb db, Access access, ClaimsPrincipal user) =>
        db.Rooms.Where(r => access.Hotels(user).Select(h => h.Id).Contains(r.HotelId));

    public static IQueryable<Reservation> Occupied(StayoraDb db, DateOnly? start, DateOnly? end) =>
        db.Reservations.Where(b => start != null && end != null && b.CheckInDate < end && start < b.CheckOutDate &&
            (b.Status == ReservationStatus.Pending || b.Status == ReservationStatus.Confirmed));

    private static async Task<Page<HotelCard>> SearchAsync(StayoraDb db, SearchQuery options)
    {
        var occupied = Occupied(db, options.Start, options.End).Select(b => b.RoomId);
        var rooms = db.Rooms.Where(r => r.Active && r.Capacity >= (options.Guests ?? 1) &&
            (options.Min == null || r.Price >= options.Min) && (options.Max == null || r.Price <= options.Max) && !occupied.Contains(r.Id));
        var source = db.Hotels.AsNoTracking().Where(h => h.Active &&
            (options.City == null || h.City.ToLower() == options.City.ToLower()) && (options.Type == null || h.Type == options.Type) &&
            (options.Stars == null || h.Stars == options.Stars) && (options.Rating == null || h.Rating >= options.Rating));
        foreach (var amenity in (options.Amenities ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct())
            source = source.Where(h => h.Amenities.Contains(amenity));
        var query = source.Where(h => rooms.Any(r => r.HotelId == h.Id)).Select(h => new
        {
            h.Id, h.Slug, h.Name, h.City, h.Address, h.Stars, h.Rating, h.Type, h.Amenities,
            Images = h.Gallery.OrderBy(i => i.Position).Select(i => i.Url).ToArray(),
            Price = rooms.Where(r => r.HotelId == h.Id).Min(r => (decimal?)r.Price),
            Popularity = db.Reservations.Count(b => b.HotelId == h.Id && (b.Status == ReservationStatus.Confirmed || b.Status == ReservationStatus.Completed))
        });
        var ordered = options.Sort switch
        {
            "price-asc" => query.OrderBy(h => h.Price),
            "price-desc" => query.OrderByDescending(h => h.Price),
            "popular" => query.OrderByDescending(h => h.Popularity).ThenByDescending(h => h.Rating),
            "rating" => query.OrderByDescending(h => h.Rating),
            _ => query.OrderByDescending(h => h.Stars).ThenByDescending(h => h.Rating)
        };
        return await Access.PageAsync(ordered.ThenBy(h => h.Name).ThenBy(h => h.Id), options.Page, options.Size,
            h => new HotelCard(h.Id, h.Slug, h.Name, h.City, h.Address, h.Stars, h.Rating, h.Price, h.Type, h.Amenities, h.Images));
    }

    public record Destination(string City, int Count, string[] Images);
    public record ReviewView(Guid Id, string Name, int Rating, string Body, DateTimeOffset CreatedAt);
    public record HotelDetail(HotelCard Hotel, string Description, string Phone, string Email, TimeOnly CheckIn, TimeOnly CheckOut, ReviewView[] Reviews);
    private static async Task<HotelDetail?> DetailAsync(IQueryable<Hotel> query, StayoraDb db)
    {
        var hotel = await query.AsNoTracking().Include(h => h.Rooms.Where(r => r.Active)).Include(h => h.Gallery).AsSplitQuery().SingleOrDefaultAsync(h => h.Active);
        if (hotel is null) return null;
        var reviews = await db.Reviews.Where(r => r.HotelId == hotel.Id && r.Visible).OrderByDescending(r => r.CreatedAt)
            .Take(20).Select(r => new ReviewView(r.Id, r.User.Name, r.Rating, r.Body, r.CreatedAt)).ToArrayAsync();
        return new(Card(hotel), hotel.Description, hotel.Phone, hotel.Email, hotel.CheckIn, hotel.CheckOut, reviews);
    }

    private static HotelCard Card(Hotel h) => new(h.Id, h.Slug, h.Name, h.City, h.Address, h.Stars, h.Rating,
        h.Rooms.Where(r => r.Active).Select(r => (decimal?)r.Price).Min(), h.Type, h.Amenities, h.Gallery.OrderBy(i => i.Position).Select(i => i.Url).ToArray());

    public static async Task UpdateRatingAsync(StayoraDb db, Guid hotelId)
    {
        var average = await db.Reviews.Where(r => r.HotelId == hotelId && r.Visible).AverageAsync(r => (decimal?)r.Rating) ?? 0;
        await db.Hotels.Where(h => h.Id == hotelId).ExecuteUpdateAsync(s => s.SetProperty(h => h.Rating, decimal.Round(average, 1)));
    }

    private static void CheckText(string? value, int limit)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit) throw ApiError.Invalid("Zorunlu alanları ve karakter sınırlarını kontrol edin.");
    }

    private static void CheckMedia(string[]? amenities, string[]? images)
    {
        if (amenities is null || amenities.Length > 12 || amenities.Any(a => !Facilities.Contains(a)) ||
            images is null || images.Length > 12 || images.Any(x =>
                x is null || x.Length > 1024 || !Uri.TryCreate(x, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback))))
            throw ApiError.Invalid("Olanakları ve görsel adreslerini kontrol edin.");
    }

    private static void Apply(Hotel h, HotelInput i)
    {
        CheckText(i.Name, 120); CheckText(i.City, 80); CheckText(i.Address, 240);
        CheckText(i.Description, 4000); CheckText(i.Type, 80);
        if (i.Stars is < 1 or > 5 || i.Slug is not { Length: > 0 and <= 120 } ||
            !Regex.IsMatch(i.Slug, "^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.NonBacktracking) || i.Phone?.Length > 40 || i.Email?.Length > 254)
            throw ApiError.Invalid("Yıldız, bağlantı adı veya iletişim bilgisi geçersiz.");
        CheckMedia(i.Amenities, i.Images);
        (h.Name, h.Slug, h.City, h.Address, h.Description, h.Type, h.Phone, h.Email, h.CheckIn, h.CheckOut, h.Stars, h.Active, h.Amenities) =
            (i.Name.Trim(), i.Slug, i.City.Trim(), i.Address.Trim(), i.Description.Trim(), i.Type.Trim(), i.Phone?.Trim() ?? "", i.Email?.Trim() ?? "",
             i.CheckIn, i.CheckOut, i.Stars, i.Active, i.Amenities.Distinct().ToArray());
        SetPhotos(h.Gallery, i.Images, (position, url) => new HotelImage(position, url));
    }

    private static void Apply(Room r, RoomInput i)
    {
        CheckText(i.Name, 120); CheckText(i.Bed, 100); CheckText(i.Description, 3000);
        if (i.Capacity is < 1 or > 12 || i.Price is <= 0 or > 1000000 || decimal.Round(i.Price, 2) != i.Price)
            throw ApiError.Invalid("Oda kapasitesi veya gecelik fiyat geçersiz.");
        CheckMedia(i.Amenities, i.Images);
        (r.Name, r.Bed, r.Description, r.Capacity, r.Price, r.Active) =
            (i.Name.Trim(), i.Bed.Trim(), i.Description.Trim(), i.Capacity, i.Price, i.Active);
        r.Facilities.RemoveAll(a => !i.Amenities.Contains(a.AmenityName));
        r.Facilities.AddRange(i.Amenities.Distinct().Where(name => r.Facilities.All(a => a.AmenityName != name))
            .Select(name => new RoomAmenity(name)).ToArray());
        SetPhotos(r.Gallery, i.Images, (position, url) => new RoomImage(position, url));
    }

    public static IQueryable<Room> RoomMedia(IQueryable<Room> query) =>
        query.Include(r => r.Gallery).Include(r => r.Facilities).AsSplitQuery();

    private static void SetPhotos<T>(List<T> existing, string[] urls, Func<int, string, T> create) where T : IPhoto
    {
        var desired = urls.Distinct().ToArray();
        existing.RemoveAll(image => image.Position >= desired.Length);
        for (var i = 0; i < desired.Length; i++)
        {
            var match = existing.Find(image => image.Position == i);
            if (match is null) existing.Add(create(i, desired[i]));
            else match.Url = desired[i];
        }
    }

    private static async Task<IResult> UploadAsync(IFormFile file, IConfiguration config, IHttpClientFactory clients, CancellationToken ct)
    {
        const int maximum = 5 * 1024 * 1024;
        if (file.Length < 12 || file.Length > maximum) throw ApiError.Invalid("Görsel boyutu en fazla 5 MB olabilir.");
        await using var stream = file.OpenReadStream();
        var magic = new byte[12];
        await stream.ReadExactlyAsync(magic, ct);
        var kind = magic switch
        {
            [0xff, 0xd8, 0xff, ..] => ("jpg", "image/jpeg"),
            [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, ..] => ("png", "image/png"),
            [82, 73, 70, 70, _, _, _, _, 87, 69, 66, 80] => ("webp", "image/webp"),
            _ => throw ApiError.Invalid("JPEG, PNG veya WebP yükleyin.")
        };
        stream.Position = 0;
        var root = config["Supabase:Url"]?.TrimEnd('/');
        var secret = config["Supabase:ServiceRoleKey"];
        var bucket = Uri.EscapeDataString(config["Supabase:Bucket"] ?? "hotel-media");
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(secret))
            throw new ApiError(503, "Görsel yükleme için Supabase Storage yapılandırılmalıdır.");
        var path = $"{bucket}/{Guid.NewGuid():N}.{kind.Item1}";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{root}/storage/v1/object/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        request.Headers.Add("apikey", secret);
        request.Content = new StreamContent(stream);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(kind.Item2);
        using var result = await clients.CreateClient().SendAsync(request, ct);
        if (!result.IsSuccessStatusCode) throw new ApiError(502, "Görsel depolama hizmetine yüklenemedi.");
        return Results.Ok(new { url = $"{root}/storage/v1/object/public/{path}" });
    }
}
