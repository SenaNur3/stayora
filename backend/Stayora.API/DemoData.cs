using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public static class DemoData
{
    public static async Task BootstrapAsync(StayoraDb db, IdentityService identity, string email, string? password)
    {
        email = IdentityService.Normalize(email);
        if (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email || email.Length > 254)
            throw new InvalidOperationException("Bootstrap email is invalid.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(8610302)");
        if (await db.Users.AnyAsync(u => u.Role == Role.SuperAdmin)) return;
        IdentityService.RequirePassword(password);
        var user = new User { Email = email, Name = "Stayora Yönetici", Role = Role.SuperAdmin };
        identity.SetPassword(user, password!);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public static async Task SeedAsync(StayoraDb db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(8610302)");
        if (await db.Users.AnyAsync(u => u.Email == "admin@stayora.demo")) return;
        var hasher = new PasswordHasher<User>();
        User Create(string name, string email, string password, Role role)
        {
            var user = new User { Name = name, Email = $"{email}@stayora.demo", Role = role, CreatedAt = DateTimeOffset.UtcNow.AddDays(-45) };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
            db.AuditLogs.Add(new(Guid.NewGuid(), null, "UserRegistered", "User", user.Id.ToString(), null, "Demo", user.CreatedAt));
            return user;
        }
        Create("Deniz Arslan", "admin", "Admin123!", Role.SuperAdmin);
        Create("Ece Kaya", "manager", "Admin123!", Role.Admin);
        Create("Bora Demir", "operations", "Admin123!", Role.Admin);
        var manager = Create("Selin Eren", "hotelmanager", "Hotel123!", Role.HotelManager);
        var manager2 = Create("Kerem Aydın", "hotelmanager2", "Hotel123!", Role.HotelManager);
        string[] people = ["Zeynep Aksoy", "Emir Yılmaz", "Duru Aydın", "Can Özer", "Ada Koç", "Mert Akın", "Elif Işık", "Ali Keskin", "Gizem Aslan", "Eren Yıldız",
            "Derya Kurt", "Aslı Şahin", "Burak Güneş", "İpek Öz", "Deniz Çelik", "Ahmet Tunç", "Ayşe Kılıç", "Melis Yalın", "Nil Uslu", "Efe Altın"];
        var customers = people.Select((name, i) => Create(name, i == 0 ? "customer" : $"customer{i + 1:00}", "Customer123!", Role.Customer)).ToArray();

        (string Name, string Slug, string City, string District, string Type, string Setting)[] lodgings =
        [
            ("Mavi Koy Retreat", "mavi-koy-retreat", "Bodrum", "Göltürkbükü", "Resort", "Ege kıyısında gün batımına açılan teraslar"),
            ("Casa Limon", "casa-limon", "Bodrum", "Yalıkavak", "Butik otel", "limon ağaçlarıyla çevrili avlu ve taş mimari"),
            ("Vela Marina Hotel", "vela-marina", "Bodrum", "Turgutreis", "Otel", "marina manzarası ve sahil yürüyüşleri"),
            ("Lara Palms Resort", "lara-palms", "Antalya", "Lara", "Resort", "Akdeniz kıyısına bakan geniş bahçeler"),
            ("Porta Kaleiçi", "porta-kaleici", "Antalya", "Kaleiçi", "Butik otel", "tarihi sokakların ortasında bir avlu"),
            ("Aster Boğaz", "aster-bogaz", "İstanbul", "Beşiktaş", "Otel", "Boğaz kıyısında şehirden uzaklaşma hissi"),
            ("Maison Galata", "maison-galata", "İstanbul", "Beyoğlu", "Butik otel", "Galata’nın galerilerine yakın tarihi bir yapı"),
            ("Moda Terrace", "moda-terrace", "İstanbul", "Kadıköy", "Otel", "Moda sahiline yürüyüş mesafesinde bir teras"),
            ("Sarnıç Cave Suites", "sarnic-cave", "Kapadokya", "Göreme", "Butik otel", "vadiye bakan taş teraslar"),
            ("Uçhisar Horizon", "uchisar-horizon", "Kapadokya", "Uçhisar", "Butik otel", "gün doğumuna bakan kaya odalar"),
            ("Alaçatı Avlu", "alacati-avlu", "İzmir", "Çeşme", "Butik otel", "Alaçatı’nın taş sokaklarında küçük bir bahçe"),
            ("Kordon Atelier", "kordon-atelier", "İzmir", "Alsancak", "Otel", "kıyı boyunca yürüyüşlere açılan şehir manzarası"),
            ("Likya Bay Suites", "likya-bay", "Fethiye", "Ölüdeniz", "Resort", "çam ormanı ve turkuaz kıyı arasında bir konum"),
            ("Mendos Pine Lodge", "mendos-pine", "Fethiye", "Kayaköy", "Butik otel", "zeytinliklerin içinden geçen yürüyüş yolları"),
            ("Uludağ Sedir", "uludag-sedir", "Bursa", "Uludağ", "Otel", "dağ havası ve sedir ormanları")
        ];
        string[] hotelPhotos = ["1571896349842-33c89424de2d", "1566073771259-6a8506099945", "1542314831-068cd1dbfeeb", "1540541338287-41700207dee6",
            "1561501900-3701fa6a0864", "1564501049412-61c2a3083791", "1455587734955-081b22074882", "1611892440504-42a792e24d32"];
        string[] roomPhotos = ["1578683010236-d716f9a3f461", "1611892440504-42a792e24d32", "1618773928121-c32242e63f39"];
        static string Image(string id) => $"https://images.unsplash.com/photo-{id}?auto=format&fit=crop&w=1400&q=82";
        var rooms = new List<Room>();
        var hotels = new List<Hotel>();
        for (var i = 0; i < lodgings.Length; i++)
        {
            var data = lodgings[i];
            var hotel = new Hotel
            {
                Name = data.Name, Slug = data.Slug, City = data.City, Address = $"{data.District}, {data.City}", Type = data.Type,
                Description = $"{data.Name}, {data.Setting} ile öne çıkıyor. Bölgeyi keşfettiğiniz bir günün ardından odanızda dinlenebilir veya ortak alanlarda vakit geçirebilirsiniz.",
                Stars = 4 + (i % 3 == 0 ? 1 : 0), Rating = 4.4m + i % 6 * 0.1m,
                Amenities = i % 2 == 0 ? ["Wi-Fi", "Havuz", "Kahvaltı", "Ücretsiz iptal", "Spa"] : ["Wi-Fi", "Kahvaltı", "Otopark"],
                Gallery = [new(0, Image(hotelPhotos[i % hotelPhotos.Length])), new(1, Image(hotelPhotos[(i + 3) % hotelPhotos.Length])), new(2, Image(roomPhotos[i % 3]))]
            };
            hotels.Add(hotel);
            db.Hotels.Add(hotel);
            db.HotelManagers.Add(new(hotel.Id, i % 2 == 0 ? manager.Id : manager2.Id));
            for (var j = 0; j < 3; j++)
            {
                var room = new Room
                {
                    HotelId = hotel.Id, Name = new[] { "Deluxe Oda", "Teraslı Süit", "Aile Süiti" }[j],
                    Bed = j == 2 ? "Çift kişilik ve iki tek kişilik yatak" : "King size yatak",
                    Description = j == 1 ? "Özel teras, oturma alanı ve geniş banyo." : "Doğal dokular, çalışma köşesi ve konforlu yatak.",
                    Capacity = j == 2 ? 4 : 2, Price = 2250 + i % 7 * 410 + j * 1350,
                    Gallery = [new(0, Image(roomPhotos[j]))], Facilities = [new("Wi-Fi"), new("Kahvaltı")]
                };
                rooms.Add(room);
                db.Rooms.Add(room);
            }
        }
        var today = BookingRules.Today;
        for (var i = 0; i < hotels.Count; i++)
        {
            var hotel = hotels[i];
            var owner = customers[i % customers.Length];
            var status = i % 5;
            for (var j = 0; j < 2; j++)
            {
                var room = rooms[i * 3 + j];
                var state = j == 0 ? ReservationStatus.Completed : (ReservationStatus)status;
                var start = state == ReservationStatus.Completed ? today.AddDays(-20 - i * 14) : today.AddDays(3 + i);
                var tax = BookingRules.Tax(room.Price * 2);
                var booking = new Reservation
                {
                    UserId = owner.Id, HotelId = hotel.Id, RoomId = room.Id, Number = $"ST-DEMO-{i * 2 + j + 1:000}", Guests = [new(0, owner.Name)], Payment = new() { Amount = room.Price * 2 + tax },
                    GuestCount = 1, CheckInDate = start, CheckOutDate = start.AddDays(2), TotalPrice = room.Price * 2 + tax, Tax = tax, Status = state,
                    CreatedAt = DateTimeOffset.UtcNow.AddDays(-i * 19 - j - 5)
                };
                db.Reservations.Add(booking);
                db.AuditLogs.Add(new(Guid.NewGuid(), owner.Id, $"Reservation{state}", "Reservation", booking.Id.ToString(), null, booking.Number, booking.CreatedAt));
            }
            db.Reviews.Add(new(Guid.NewGuid(), hotel.Id, owner.Id, i % 4 == 0 ? 4 : 5,
                i % 2 == 0 ? "Oda ferah ve temizdi. Kahvaltı ve ekibin ilgisinden çok memnun kaldık." :
                "Konum çok rahattı. Çevreyi yürüyerek keşfedip akşam terasta dinlendik.", DateTimeOffset.UtcNow.AddDays(-i - 2)));
            db.Favorites.Add(new(customers[0].Id, hotel.Id));
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public static async Task ExtendCatalogAsync(StayoraDb db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(8610304)");
        (string Name, string Slug, string City, string District, string Description, string Photo)[] hotels =
        [
            ("Lodos Alaçatı", "lodos-alacati", "İzmir", "Alaçatı", "Taş sokaklara açılan avluda sakin bir konaklama.", "1566073771259-6a8506099945"),
            ("Defne Bahçe", "defne-bahce", "Antalya", "Kaş", "Akşam yürüyüşleri için merkeze yakın, küçük bahçeli bir tesis.", "1455587734955-081b22074882"),
            ("Kıyı Yalıkavak", "kiyi-yalikavak", "Bodrum", "Yalıkavak", "Marina çevresini keşfetmek isteyenler için sahile yakın odalar.", "1571896349842-33c89424de2d"),
            ("Peribacası Avlu", "peribacasi-avlu", "Kapadokya", "Ortahisar", "Taş avlu çevresinde düzenlenmiş odalar ve kasaba yürüyüşleri.", "1564501049412-61c2a3083791"),
            ("Yeldeğirmeni Konak", "yeldegirmeni-konak", "İstanbul", "Kadıköy", "Kadıköy’ün kafelerine ve vapur iskelesine yakın bir şehir oteli.", "1542314831-068cd1dbfeeb"),
            ("Kelebek Vadisi Evi", "kelebek-vadisi-evi", "Fethiye", "Faralya", "Doğa yürüyüşleri ve açık hava kahvaltıları için sakin bir konum.", "1540541338287-41700207dee6"),
            ("Çınar Termal Konak", "cinar-termal-konak", "Bursa", "Çekirge", "Tarihi semti keşfetmek için merkezi bir konaklama.", "1561501900-3701fa6a0864"),
            ("Sığacık Avlu", "sigacik-avlu", "İzmir", "Sığacık", "Kaleiçi sokaklarına ve limana yakın küçük bir konak.", "1566073771259-6a8506099945")
        ];
        var slugs = hotels.Select(h => h.Slug).ToArray();
        var existing = await db.Hotels.Where(h => slugs.Contains(h.Slug)).Select(h => h.Slug).ToListAsync();
        static string Image(string id) => $"https://images.unsplash.com/photo-{id}?auto=format&fit=crop&w=1400&q=82";
        for (var i = 0; i < hotels.Length; i++)
        {
            var item = hotels[i];
            if (existing.Contains(item.Slug)) continue;
            var hotel = new Hotel
            {
                Name = item.Name, Slug = item.Slug, City = item.City, Address = $"{item.District}, {item.City}",
                Type = "Butik otel", Description = item.Description, Stars = 4,
                Amenities = ["Wi-Fi", "Kahvaltı"], Gallery = [new(0, Image(item.Photo))]
            };
            db.Hotels.Add(hotel);
            db.Rooms.AddRange(
                new Room
                {
                    HotelId = hotel.Id, Name = "Çift Kişilik Oda", Bed = "Çift kişilik yatak", Capacity = 2,
                    Description = "İki misafir için özel banyolu oda.", Price = 2350 + i * 170,
                    Gallery = [new(0, Image("1578683010236-d716f9a3f461"))], Facilities = [new("Wi-Fi")]
                },
                new Room
                {
                    HotelId = hotel.Id, Name = "Aile Odası", Bed = "Bir çift ve iki tek kişilik yatak", Capacity = 4,
                    Description = "Aileler için oturma alanı bulunan oda.", Price = 3450 + i * 170,
                    Gallery = [new(0, Image("1618773928121-c32242e63f39"))], Facilities = [new("Wi-Fi"), new("Kahvaltı")]
                });
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

}
