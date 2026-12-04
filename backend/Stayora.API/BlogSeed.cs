using Microsoft.EntityFrameworkCore;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

internal static class BlogSeed
{
    public static async Task AddAsync(StayoraDb db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(8610303)");
        var now = DateTimeOffset.UtcNow;
        BlogPost[] examples =
        [
            new()
            {
                Slug = "bodrumda-nerede-kalinir",
                Title = "Bodrum’da nerede kalınır?",
                Excerpt = "Göltürkbükü, Yalıkavak ve Turgutreis arasında seçiminizi ulaşım, sahil ve konaklama beklentinize göre yapın.",
                SeoTitle = "Bodrum’da Nerede Kalınır? Bölge Rehberi",
                SeoDescription = "Bodrum’da kalacağınız bölgeyi seçin. Göltürkbükü, Yalıkavak ve Turgutreis’i sahil, ulaşım ve konaklama açısından karşılaştırın.",
                PublishedAt = now.AddDays(-1), UpdatedAt = now.AddDays(-1),
                Body = """
                Bodrum’da otel seçerken önce tatilde en çok vakit geçireceğiniz yerleri belirleyin. Her gün farklı bir koya gitmek istiyorsanız ulaşım ve otopark, tesiste kalmayı düşünüyorsanız sahile erişim ve kahvaltı koşulları daha önemli olabilir.

                ## Göltürkbükü ve Yalıkavak
                Göltürkbükü’nde sahile yakınlık ve otelin kendi kıyı alanı olup olmadığına bakın. Yalıkavak’ta akşam yürüyüşüne çıkmayı planlıyorsanız otelin marina çevresine yürüme mesafesini haritadan ölçün. Aynı mahalledeki iki tesisin kıyıya erişimi farklı olabilir.

                ## Turgutreis ve batı sahili
                Turgutreis, sahil yürüyüşü ve gün batımı odaklı bir konaklama için değerlendirilebilir. Merkezi gezmek istiyorsanız ulaşım süresini ve dönüş planınızı önceden kontrol edin. Çocukla seyahatte odanın kapasitesi kadar yatak düzenine de bakın.

                ## Rezervasyondan önce
                Tarih ve kişi sayısını girip müsait odaları karşılaştırın. Gecelik ücretin yanında toplam tutarı, kahvaltı kapsamını ve iptal koşullarını inceleyin.
                """
            },
            new()
            {
                Slug = "kapadokya-konaklama-rehberi",
                Title = "Kapadokya konaklama rehberi",
                Excerpt = "Göreme ve Uçhisar’da konaklama seçerken rota, oda tipi ve tesisin fiziksel erişimini birlikte değerlendirin.",
                SeoTitle = "Kapadokya Konaklama Rehberi | Göreme ve Uçhisar",
                SeoDescription = "Göreme ve Uçhisar arasında karar verin. Kapadokya’da mağara oda, ulaşım ve vadi manzarası için nelere bakmanız gerektiğini öğrenin.",
                PublishedAt = now.AddDays(-2), UpdatedAt = now.AddDays(-2),
                Body = """
                Kapadokya’da konaklama planına, ziyaret etmek istediğiniz vadileri ve açık hava duraklarını belirleyerek başlayın. Tesisin manzarası kadar gününüzü nereden başlatacağınız da önemli.

                ## Göreme ve Uçhisar
                Göreme’de yürüyerek ulaşmak istediğiniz noktaları haritada işaretleyin. Uçhisar’da manzaralı bir konaklama arıyorsanız oda fotoğraflarını ve terasın ortak mı özel mi olduğunu kontrol edin. Çevreyi araçsız gezecekseniz dönüş ulaşımını önceden planlayın.

                ## Mağara oda seçimi
                Taş ve mağara odalarda pencere, havalandırma ve ısıtma koşulları odaya göre değişebilir. Merdiven kullanımında zorlanıyorsanız oda ile giriş arasındaki güzergâhı tesise sorun.

                ## Sabah planı
                Gün doğumunu izlemeyi planlıyorsanız terasa erişim saatine ve erken çıkışta kahvaltı düzenine bakın. Hava koşullarına bağlı etkinliklerde alternatif bir rota hazırlayın.
                """
            },
            new()
            {
                Slug = "aileyle-otel-secerken-nelere-bakilmali",
                Title = "Aileyle otel seçerken nelere bakılmalı?",
                Excerpt = "Aile odası, yatak düzeni, yemek seçenekleri ve iptal koşulları için kısa bir rezervasyon kontrol listesi.",
                SeoTitle = "Aileyle Otel Seçimi | Rezervasyon Kontrol Listesi",
                SeoDescription = "Çocukla konaklama için oda kapasitesi, yatak düzeni, yemek, havuz ve esnek iptal koşullarını kontrol edin.",
                PublishedAt = now.AddDays(-3), UpdatedAt = now.AddDays(-3),
                Body = """
                Aileyle tatilde otelin genel puanının yanında, rezervasyonunuza dahil olan oda ve hizmetlerin ayrıntılarını okuyun. Aynı tesisin farklı oda tipleri farklı yatak düzenleri sunabilir.

                ## Oda ve uyku düzeni
                Misafir sayısını doğru girin, ardından sabit yataklarla açılır yatakları ayırt edin. Bebek yatağı gerekiyorsa tesisin bunu sağlayıp sağlamadığını ve önceden talep gerekip gerekmediğini öğrenin.

                ## Yemek ve ortak alanlar
                Kahvaltı saatlerini ve çocuk menüsü seçeneklerini kontrol edin. Beslenme ihtiyacınız varsa ayrıntıları tesisle görüşün. Havuzu kullanmayı planlıyorsanız çocuk bölümünün derinliği ve kullanım kuralları hakkında bilgi alın.

                ## Toplam fiyat ve iptal
                Tarihleri girdikten sonra vergi dahil toplam tutarı karşılaştırın. İptal hakkı varsa son tarihi kontrol edin ve rezervasyon onayını saklayın.
                """
            }
        ];
        var existing = await db.BlogPosts.Select(p => p.Slug).ToListAsync();
        db.BlogPosts.AddRange(examples.Where(p => !existing.Contains(p.Slug)));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
