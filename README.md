# Stayora

Stayora, Türkiye’de konaklama arayan misafirleri otel envanteriyle buluşturan bir rezervasyon ve tesis yönetim uygulamasıdır. Misafirler uygun odaları bulur, rezervasyon talebi oluşturur ve durumunu takip eder. Tesis personeli rezervasyonları işler, oda ve tesis bilgilerini düzenler ve geçmiş işlemleri inceler. Demo tesisleri kurgusaldır. Ödeme kaydı bir simülasyondur. Kart verisi alınmaz ve tahsilat yapılmaz.

## Hızlı başlangıç

Docker Desktop veya Docker Engine ile Docker Compose v2 gerekir.

```bash
cp .env.example .env
docker compose up --build --wait
```

- Müşteri uygulaması [localhost:3000](http://localhost:3000)
- Yönetim paneli [localhost:3001/admin/](http://localhost:3001/admin/)
- Swagger UI [localhost:8080/swagger](http://localhost:8080/swagger)
- RabbitMQ yönetimi [localhost:15672](http://localhost:15672) · `stayora` / `stayora-local`
- Şifre sıfırlama e-postaları [localhost:8025](http://localhost:8025)
- API sağlığı [liveness](http://localhost:8080/health/live) · [PostgreSQL](http://localhost:8080/health/ready) · [Redis](http://localhost:8080/health/redis) · [RabbitMQ](http://localhost:8080/health/rabbitmq)

Yerel Compose, PostgreSQL’i ve RabbitMQ’yu kalıcı volume üzerinde çalıştırır. `docker compose down` ile servisler durur. Şema ve demo kayıtları ilk açılışta hazırlanır. Lokal testi bitirdiğinizde verileri de silmek istiyorsanız `docker compose down -v` çalıştırın.

### Demo hesapları

- SuperAdmin · `admin@stayora.demo` / `Admin123!`
- Admin · `manager@stayora.demo` veya `operations@stayora.demo` / `Admin123!`
- HotelManager · `hotelmanager@stayora.demo` veya `hotelmanager2@stayora.demo` / `Hotel123!`
- Customer · `customer@stayora.demo` veya `customer02@stayora.demo`–`customer20@stayora.demo` / `Customer123!`

Seed, yedi destinasyonda 15 tesis, 45 oda, 20 müşteri, bir SuperAdmin, iki Admin, iki HotelManager, beş duruma da dağılan 30 rezervasyon, 15 yorum ve 15 favori oluşturur. Demo kullanıcı şifreleri hash’lenir ve seed yalnızca `Development` ortamında `DEMO_SEED=true` ile devreye girer.

**Mülakat akışı.** Müşteri hesabıyla bir tesiste gelecekteki tarihleri seçip rezervasyon oluşturun. Yönetim panelinde personel hesabıyla talebi onaylayın, ardından müşteri panelinde **Bildirimler** bölümünü açın. Tesis yöneticisi hesabıyla atanan tesis listesini karşılaştırın. Müşteri ve yönetim oturumları ayrı refresh cookie’leri kullanır.

## Mimari

```mermaid
flowchart LR
  Web["Nuxt 4 · Müşteri sitesi"] --> API["ASP.NET Core 10 · REST /api/v1"]
  Admin["Nuxt 4 · Yönetim paneli"] --> API
  API --> Pg[("Supabase PostgreSQL / yerel PostgreSQL")]
  API --> Redis[("Redis")]
  API --> Storage["Supabase Storage"]
  API --> SMTP["SMTP / Mailpit"]
  Pg -->|Outbox| Worker[".NET 10 Worker"]
  Worker -->|Publisher confirm| MQ["RabbitMQ quorum queue"]
  MQ -->|Teslimat ve ACK| Worker
  MQ -->|Teslimat sınırı| DLQ["Dead-letter queue"]
  Worker -->|Uygulama içi bildirim| Pg
```

- `apps/web` ve `apps/admin` bağımsız Nuxt 4 uygulamalarıdır. İkisi de Nuxt `app/` yapısını, Vue Composition API, TypeScript, Pinia ve Tailwind CSS kullanır. `shared/` API istemcisini, sözleşmeleri ve ortak biçimlendirmeyi içerir.
- `backend/Stayora.Domain` kalıcı modelleri ve rezervasyon durum kurallarını, `Stayora.Application` istek/yanıt sözleşmelerini, fiyat hesaplamasını ve FluentValidation kurallarını içerir.
- `Stayora.Infrastructure` EF Core ve Npgsql eşlemelerini, migration’ları, Redis cache’i ve RabbitMQ topolojisini içerir. `Stayora.API` erişim ve HTTP politikalarını uygulayan endpoint’leri barındırır. `Stayora.Worker` outbox yayını ile bildirim tüketimini çalıştırır.
- `Stayora.Tests` .NET birim testlerini, `scripts/integration.mjs` çalışır servisler üzerinden HTTP entegrasyon senaryolarını içerir.

### Rezervasyon ve tutarlılık

Her oda kaydı tek bir rezervasyon birimini temsil eder. Giriş günü dahil, çıkış günü hariç tutulur. Bekleyen ve onaylanan rezervasyonlar müsaitliği kapatır. Aynı oda üzerinde oluşturma ve durum değişikliği PostgreSQL transaction’ında oda satırını kilitler. Ayrıca PostgreSQL GiST exclusion constraint, çakışan bekleyen veya onaylanan iki rezervasyonun eşzamanlı yazılmasını engeller. İptal veya ret odayı yeniden satışa açar. Onaylanan konaklama girişten önce iptal edilebilir, çıkış tarihinde veya sonrasında tamamlanabilir. Gece sayısı, %10 demo vergisi ve TRY toplamı sunucuda hesaplanır ve rezervasyonda saklanır.

### Cache ve mesajlaşma

- Redis popüler otelleri, detayları, destinasyonları, filtrelenmiş aramaları ve dashboard’u 45–180 saniye süreyle tutar. Tesis, oda, rezervasyon, atama ve kullanıcı değişiklikleri ilgili ortak cache sürümünü değiştirir. Önceki sürümdeki anahtarlar TTL ile silinir. Redis erişilemiyorsa okumalar PostgreSQL’e düşer. Tesis yöneticisinin dashboard’u kendi kullanıcı kimliğiyle önbelleğe alınır.
- Uygulama, iş kaydı ve outbox olayını aynı transaction’da yazar. Worker, `FOR UPDATE SKIP LOCKED` ile iş seçer ve RabbitMQ publisher confirm sonrasında outbox kaydını yayımlanmış işaretler. Yeniden teslimler bildirim tablosundaki event kimliğiyle tekilleştirilir. Başarısız geçici teslimatlar tekrar denenir. Geçersiz olaylar ve teslimat sınırını aşanlar dead-letter kuyruğuna gider. Uygulama içi bildirime ek olarak şifre sıfırlama SMTP üzerinden gönderilir.
- API ve worker olayları Serilog ile konsola yapılandırılmış olarak yazar. API yanıtlarında `X-Correlation-ID` bulunur. Yönetim panelindeki Sistem Logları, denetim olaylarını ve beklenmeyen hatalarda hata türüyle korelasyon kimliğini gösterir. Ayrıntılı hata izleri servis loglarından incelenir.

## Supabase kurulumu

1. Supabase’te bir proje oluşturun. Connection String menüsünden **Direct connection** veya IPv4 gerekiyorsa **Session pooler** kullanın. EF Core bağlantısı biçimine dönüştürün. Bulut bağlantısında doğrulanan TLS için sistem tarafından güvenilen CA’yı kullanın veya Supabase CA’sını API ve worker container’larında erişilebilir kılın.
2. Storage’da `hotel-media` adlı public bucket oluşturun. Bucket üzerinde JPEG, PNG, WebP MIME tiplerini ve 5 MB üst sınırı tanımlayın. Görsel erişimi public URL üzerinden sağlanır. Yazma yalnızca API üzerindeki personel yetkisiyle gerçekleşir.
3. `.env` dosyasına `DATABASE_CONNECTION`, `SUPABASE_URL` ve `SUPABASE_SERVICE_ROLE_KEY` ekleyin. API dışındaki servisler Storage anahtarını almaz. `stayora` şemasını Supabase Data API’nin açık şemalarına eklemeyin.

```dotenv
DATABASE_CONNECTION=Host=<session-or-direct-host>;Port=5432;Database=postgres;Username=<supabase-user>;Password=<password>;SSL Mode=VerifyFull
SUPABASE_URL=https://<project-ref>.supabase.co
SUPABASE_SERVICE_ROLE_KEY=<service_role-jwt>
SUPABASE_BUCKET=hotel-media
```

```bash
docker compose -f docker-compose.yml -f compose.supabase.yml up --build --wait
```

Session pooler sertifikasını doğrulamak için Supabase panelindeki **Database → Settings → SSL Configuration** bölümünden CA sertifikasını indirin. Bu kurulumda sertifikayı proje kökünde `.env.supabase-ca.crt` adıyla tutun, bağlantı dizesine `Root Certificate=/run/stayora/supabase-ca.crt` ekleyin ve şu komutla başlatın. [Supabase SSL kılavuzu](https://supabase.com/docs/guides/platform/ssl-enforcement)

```bash
docker compose --env-file .env.supabase \
  -f docker-compose.yml -f compose.supabase.yml -f compose.supabase-tls.yml up -d --wait
```

Supabase override’ı yerel PostgreSQL’i devre dışı bırakır. Demo amaçlı denemeyi ayrı bir Supabase projesinde yapın. Yerel PostgreSQL ile demo görselleri HTTPS bağlantılarından servis edilir. Storage yapılandırıldığında yönetim panelinde dosya yükleyebilirsiniz. Komut satırından aynı API ile yüklemek için aşağıdaki yardımcıyı kullanın. Çıktıdaki URL’yi bir otel veya oda formuna ekleyin.

```bash
./scripts/upload-demo-image.sh http://localhost:8080/api/v1 admin@stayora.demo ./otel.jpg
node scripts/verify-images.mjs
```

Bağlantı biçimleri ve bucket erişim modeli için [Supabase PostgreSQL bağlantıları](https://supabase.com/docs/guides/database/connecting-to-postgres) ve [Supabase Storage bucket erişimi](https://supabase.com/docs/guides/storage/buckets/fundamentals) belgelerine bakın.

### Ortam değişkenleri ve migration

- `DATABASE_CONNECTION` API ile worker’ın PostgreSQL bağlantısıdır. Boşsa Compose yerel PostgreSQL bağlantısını oluşturur. `POSTGRES_PASSWORD` yalnızca yerel veritabanının parolasıdır.
- `REDIS_CONNECTION` StackExchange.Redis bağlantısıdır. `RABBITMQ_URL` broker’ın AMQP adresidir. Broker kullanıcı bilgilerini değiştirirseniz URL’yi aynı değerlerle güncelleyin.
- `JWT_KEY` en az 32 baytlık imza anahtarıdır. Üretimde benzersiz, yüksek entropili bir değer ve `SECURE_COOKIES=true` gerekir.
- `WEB_ORIGINS` virgülle ayrılan müşteri ve yönetim origin’leridir. İlk origin şifre sıfırlama bağlantısına yazılır. `NUXT_PUBLIC_API_BASE` iki web uygulamasının tarayıcıdan ulaştığı API adresidir. Üretimde frontendlere ve API’ye aynı site altında HTTPS adresleri verin.
- `SMTP_HOST`, `SMTP_PORT`, `SMTP_TLS`, `SMTP_FROM`, `SMTP_USERNAME`, `SMTP_PASSWORD` e-posta çıkışı içindir. Yerelde Mailpit gelen kutusunu kullanın.
- `ASPNETCORE_ENVIRONMENT=Production`, `DEMO_SEED=false` ayarlarıyla üretim kullanıcısı oluşturmak için ilk başlatmada `BOOTSTRAP_EMAIL` ve `BOOTSTRAP_PASSWORD` sağlayın. İlk SuperAdmin oluşturulduktan sonra bootstrap değişkenlerini kaldırın.
- `DATABASE_MIGRATE=true` API açılırken EF Core migration uygular. Üretimde migration’ı tek dağıtım adımıyla uygulayıp çoğaltılan API örneklerinde `DATABASE_MIGRATE=false` kullanın. Migration rolü `btree_gist` eklentisini oluşturabilmelidir veya eklenti önceden kurulmuş olmalıdır.

Docker dışından migration uygulamak için .NET 10 SDK ve `dotnet-ef` 10 gerekir. Aynı bağlantı ile birden fazla işlem yapıyorsanız önce EF betiğini inceleyebilirsiniz.

```bash
dotnet tool install --global dotnet-ef --version 10.0.7
dotnet ef migrations script --idempotent \
  --project backend/Stayora.Infrastructure --startup-project backend/Stayora.API
dotnet ef database update --connection "$DATABASE_CONNECTION" \
  --project backend/Stayora.Infrastructure --startup-project backend/Stayora.API
```

### Güvenlik

ASP.NET Core Identity’nin PBKDF2 tabanlı şifre hash’i, on dakikalık JWT ve ayrı HttpOnly refresh cookie’leri kullanılır. JWT yalnızca istemci belleğinde tutulur ve yetkili API isteklerine Bearer olarak eklenir. Refresh token’lar veritabanında hash olarak tutulur, her yenilemede değiştirilir ve önceki token tekrar kullanılırsa oturum ailesi iptal edilir. Çıkış, şifre değişikliği veya hesap yetkisinin değişmesi oturumları geçersiz kılar. Cookie kullanan kimlik endpoint’leri SameSite ve Origin kontrolüyle korunur. Üretim HTTPS ayarında cookie’ler Secure olur.

API kayıt sahipliğini ve yönetici tesis atamalarını sorguda uygular. SuperAdmin personel ve roller üzerinde yetkilidir. Admin müşteri ve tesis operasyonlarını yürütür. HotelManager yalnızca atandığı tesisleri yönetir. Müşteri yalnızca kendi rezervasyon, profil, favori ve bildirim verisini okur. Parametreli veritabanı sorguları, metni escape eden Vue şablonları, istek sınırları ve dosya biçimi/boyutu kontrolleri kullanılır. Yerel Docker portları yalnızca loopback’e açılır. Üretim kimlik bilgileri ve anahtarları git’e eklenmez.

## API kullanımı ve testler

Başarı yanıtları tipli JSON veya `204 No Content`, doğrulama ve iş kuralı hataları Problem Details biçimindedir. Liste endpoint’leri `page` ve `size` parametreleriyle çalışır. Rezervasyon çakışması `409`, doğrulama hatası `400`, kimlik veya rol hatası `401`/`403` döndürür. Yönetim ve hesap kaynakları Bearer JWT ister.

```bash
API=http://localhost:8080/api/v1
curl -fsS "$API/hotels?city=Bodrum&guests=2&sort=price-asc&page=1"
curl -fsS "$API/auth/login" -H 'Content-Type: application/json' \
  --data '{"email":"customer@stayora.demo","password":"Customer123!"}'
curl -fsS "$API/reservations/my" -H "Authorization: Bearer $STAYORA_ACCESS_TOKEN"
curl -fsS "$API/admin/reservations" -H "Authorization: Bearer $STAYORA_ADMIN_TOKEN"
```

```bash
dotnet test backend/Stayora.slnx
npm ci
npm run typecheck
npm run build
STAYORA_REDIS_CLI='docker compose exec -T redis redis-cli' STAYORA_MAILPIT=http://localhost:8025 node scripts/integration.mjs
```

Entegrasyon testi seed etkin bir yerel sistem gerektirir ve örnek test kayıtları oluşturur. İsteğe bağlı `STAYORA_API` değişkeni farklı bir API adresi seçer. `STAYORA_REDIS_CLI` verilirse test, otel detayındaki cache isabetini Redis sayaçlarından doğrular. Worker yayınları ve ölü mektuplar RabbitMQ yönetim panelindeki `stayora.events` ve `stayora.events.dead` kuyruklarında izlenebilir.

## Blog ve SEO

Misafirler seyahat rehberlerini [blogda](http://localhost:3000/blog) okuyabilir. Admin ve SuperAdmin, [Blog yazıları](http://localhost:3001/admin/blog) ekranından taslak oluşturabilir, yazı ve SEO alanlarını düzenleyebilir, yayımlayabilir veya yayından kaldırabilir. Bağlantı adı oluşturulduktan sonra sabit kalır. Demo seed üç rehber ekler ve mevcut içerikleri korur.

Blog içeriği sunucuda render edilir. Yayımlanan yazılar canonical adres, sosyal paylaşım metadatası, BlogPosting yapılandırılmış verisi ve [site haritası](http://localhost:3000/sitemap.xml) ile sunulur. Canlı yayında `NUXT_PUBLIC_SITE_URL` değerini müşteriye açık HTTPS adresi olarak ayarlayın. [Google Search Central](https://developers.google.com/search/docs/appearance/structured-data/article)
# stayora
# stayora
