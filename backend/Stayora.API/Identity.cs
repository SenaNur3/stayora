using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public sealed class IdentityService(StayoraDb db, SymmetricSecurityKey key, IConfiguration config)
{
    private readonly PasswordHasher<User> hasher = new();
    internal static string Cookie(HttpContext context) => context.Request.Headers["X-Stayora-Client"] == "admin" ? "stayora_admin_refresh" : "stayora_refresh";
    public static string Normalize(string? email) => (email ?? "").Trim().ToLowerInvariant();
    public static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    public static void RequirePassword(string? password)
    {
        if (password is not { Length: >= 10 and <= 128 }) throw ApiError.Invalid("Şifre 10–128 karakter olmalıdır.");
    }
    public void SetPassword(User user, string password)
    {
        RequirePassword(password);
        user.PasswordHash = hasher.HashPassword(user, password);
    }
    public bool Verify(User user, string? password) =>
        password is { Length: > 0 and <= 128 } && hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

    private CookieOptions CookieOptions() => new()
    {
        HttpOnly = true, Secure = config.GetValue("Web:SecureCookies", true), SameSite = SameSiteMode.Lax,
        Path = "/api/v1/auth", MaxAge = TimeSpan.FromDays(14), IsEssential = true
    };
    public void Clear(HttpContext context) => context.Response.Cookies.Delete(Cookie(context), CookieOptions());

    public (SessionView Session, string Refresh) CreateSession(User user, Guid? familyId = null)
    {
        var refresh = NewSecret();
        var family = familyId ?? Guid.NewGuid();
        db.RefreshTokens.Add(new(Hash(refresh), user.Id, family, DateTimeOffset.UtcNow.AddDays(14)));
        var jwt = new JwtSecurityToken("stayora", "stayora-api",
            [new("sub", user.Id.ToString()), new("role", user.Role.ToString()), new("sid", family.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new(key, SecurityAlgorithms.HmacSha256));
        return (new(new JwtSecurityTokenHandler().WriteToken(jwt), Access.View(user)), refresh);
    }

    public void WriteCookie(HttpContext context, string refresh) => context.Response.Cookies.Append(Cookie(context), refresh, CookieOptions());
    public Task<int> RevokeUser(Guid id) => db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null)
        .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow));
    public async Task LockUser(Guid id) => await db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT 1 FROM stayora.\"Users\" WHERE \"Id\" = {id} FOR UPDATE");
}

public static class IdentityEndpoints
{
    public static void MapIdentity(this RouteGroupBuilder api, string[] origins, bool demo)
    {
        var auth = api.MapGroup("/auth").WithTags("Kimlik").AddEndpointFilter(async (invocation, next) =>
        {
            var context = invocation.HttpContext;
            var origin = context.Request.Headers.Origin.ToString();
            if (origin.Length > 0 && !origins.Contains(origin, StringComparer.OrdinalIgnoreCase)) throw ApiError.Denied();
            if (context.Request.Headers["Sec-Fetch-Site"] == "cross-site") throw ApiError.Denied();
            context.Response.Headers.CacheControl = "no-store";
            return await next(invocation);
        });

        auth.MapPost("/register", async (RegisterInput input, RegisterValidator validator, StayoraDb db, IdentityService identity, Access access, Cache cache, HttpContext context) =>
        {
            await validator.ValidateAndThrowAsync(input);
            var email = IdentityService.Normalize(input.Email);
            if (await db.Users.AnyAsync(u => u.Email == email)) throw ApiError.Conflict("Bu e-posta zaten kayıtlı.");
            var user = new User { Email = email, Name = input.Name.Trim() };
            identity.SetPassword(user, input.Password);
            db.Users.Add(user);
            access.Event("UserRegistered", user.Id, "");
            access.Audit(context, "UserRegistered", "User", user.Id);
            var (session, refresh) = identity.CreateSession(user);
            await db.SaveChangesAsync();
            identity.WriteCookie(context, refresh);
            await cache.InvalidateAsync();
            return Results.Json(session, statusCode: 201);
        }).RequireRateLimiting("auth");

        auth.MapPost("/login", async (LoginInput input, StayoraDb db, IdentityService identity, HttpContext context) =>
        {
            var email = IdentityService.Normalize(input.Email);
            if (email.Length > 254) throw new ApiError(401, "E-posta veya şifre hatalı.");
            await using var tx = await db.Database.BeginTransactionAsync();
            var id = await db.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).SingleOrDefaultAsync()
                ?? throw new ApiError(401, "E-posta veya şifre hatalı.");
            await identity.LockUser(id);
            var user = await db.Users.SingleAsync(u => u.Id == id);
            if (!user.Active || !identity.Verify(user, input.Password))
                throw new ApiError(401, "E-posta veya şifre hatalı.");
            var (session, refresh) = identity.CreateSession(user);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            identity.WriteCookie(context, refresh);
            return Results.Ok(session);
        }).RequireRateLimiting("auth");

        auth.MapPost("/refresh", async (StayoraDb db, IdentityService identity, HttpContext context) =>
        {
            if (!context.Request.Cookies.TryGetValue(IdentityService.Cookie(context), out var refresh) || refresh.Length != 64)
                return Results.Unauthorized();
            var hash = IdentityService.Hash(refresh);
            await using var tx = await db.Database.BeginTransactionAsync();
            var owner = await db.RefreshTokens.Where(t => t.Hash == hash).Select(t => (Guid?)t.UserId).SingleOrDefaultAsync();
            if (owner is null) return Results.Unauthorized();
            await identity.LockUser(owner.Value);
            var current = await db.RefreshTokens.SingleAsync(t => t.Hash == hash);
            var user = await db.Users.SingleAsync(u => u.Id == current.UserId);
            if (current.RevokedAt != null || current.ExpiresAt <= DateTimeOffset.UtcNow || !user.Active)
            {
                await db.RefreshTokens.Where(t => t.FamilyId == current.FamilyId && t.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow));
                await tx.CommitAsync();
                identity.Clear(context);
                return Results.Unauthorized();
            }
            current.RevokedAt = DateTimeOffset.UtcNow;
            var (session, next) = identity.CreateSession(user, current.FamilyId);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            identity.WriteCookie(context, next);
            return Results.Ok(session);
        });

        auth.MapPost("/logout", async (StayoraDb db, IdentityService identity, HttpContext context) =>
        {
            if (context.Request.Cookies.TryGetValue(IdentityService.Cookie(context), out var refresh) && refresh.Length == 64)
            {
                var hash = IdentityService.Hash(refresh);
                var token = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.Hash == hash);
                if (token is not null)
                {
                    await using var tx = await db.Database.BeginTransactionAsync();
                    await identity.LockUser(token.UserId);
                    await db.RefreshTokens.Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow));
                    await tx.CommitAsync();
                }
            }
            identity.Clear(context);
            return Results.NoContent();
        });

        auth.MapPost("/forgot-password", async (ForgotInput input, StayoraDb db, IdentityService identity, IConfiguration config, ILogger<IdentityService> logger) =>
        {
            var email = IdentityService.Normalize(input.Email);
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email && u.Active);
            if (user is not null)
            {
                var token = IdentityService.NewSecret();
                await using var tx = await db.Database.BeginTransactionAsync();
                await identity.LockUser(user.Id);
                await db.PasswordResetTokens.Where(t => t.UserId == user.Id && t.UsedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, DateTimeOffset.UtcNow));
                db.PasswordResetTokens.Add(new(IdentityService.Hash(token), user.Id, DateTimeOffset.UtcNow.AddMinutes(30)));
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                var link = $"{origins[0]}/reset-password?email={Uri.EscapeDataString(email)}&token={token}";
                if (demo)
                {
                    // The development Mailpit inbox exposes reset links only through its local UI.
                    using var mail = new MailMessage("noreply@stayora.demo", email, "Stayora şifre yenileme", link);
                    try { await SendAsync(mail, config); }
                    catch (SmtpException) { logger.LogWarning("Password reset mail delivery failed"); }
                }
                else if (!string.IsNullOrWhiteSpace(config["Smtp:Host"]))
                {
                    using var mail = new MailMessage(config["Smtp:From"]!, email, "Stayora şifre yenileme", link);
                    try { await SendAsync(mail, config); }
                    catch (SmtpException) { logger.LogWarning("Password reset mail delivery failed"); }
                }
            }
            return Results.Accepted(value: new { message = "Hesap kayıtlıysa şifre yenileme bağlantısı gönderilir." });
        }).RequireRateLimiting("auth");

        auth.MapPost("/reset-password", async (ResetInput input, StayoraDb db, IdentityService identity) =>
        {
            IdentityService.RequirePassword(input.Password);
            if (input.Token is not { Length: 64 }) throw ApiError.Invalid("Bağlantı geçersiz veya süresi dolmuş.");
            var hash = IdentityService.Hash(input.Token);
            var email = IdentityService.Normalize(input.Email);
            await using var tx = await db.Database.BeginTransactionAsync();
            var userId = await db.Users.Where(u => u.Email == email && u.Active).Select(u => (Guid?)u.Id).SingleOrDefaultAsync()
                ?? throw ApiError.Invalid("Bağlantı geçersiz veya süresi dolmuş.");
            await identity.LockUser(userId);
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            var token = await db.PasswordResetTokens.SingleOrDefaultAsync(t => t.UserId == userId && t.Hash == hash);
            if (token is null || token.UsedAt != null || token.ExpiresAt <= DateTimeOffset.UtcNow || !user.Active)
                throw ApiError.Invalid("Bağlantı geçersiz veya süresi dolmuş.");
            token.UsedAt = DateTimeOffset.UtcNow;
            identity.SetPassword(user, input.Password);
            await identity.RevokeUser(user.Id);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.NoContent();
        }).RequireRateLimiting("auth");

        var profile = api.MapGroup("/account").RequireAuthorization().WithTags("Hesap");
        profile.MapGet("/profile", async (ClaimsPrincipal principal, StayoraDb db) =>
            Access.View(await db.Users.SingleAsync(u => u.Id == Access.Id(principal))));
        profile.MapPut("/profile", async (ProfileInput input, ClaimsPrincipal principal, StayoraDb db) =>
        {
            ValidateProfile(input.Name, input.Phone);
            var user = await db.Users.SingleAsync(u => u.Id == Access.Id(principal));
            user.Name = input.Name.Trim();
            user.Phone = input.Phone?.Trim() ?? "";
            await db.SaveChangesAsync();
            return Access.View(user);
        });
        profile.MapPut("/password", async (ChangePasswordInput input, ClaimsPrincipal principal, StayoraDb db, IdentityService identity) =>
        {
            var id = Access.Id(principal);
            await using var tx = await db.Database.BeginTransactionAsync();
            await identity.LockUser(id);
            var user = await db.Users.SingleAsync(u => u.Id == id);
            if (!identity.Verify(user, input.CurrentPassword)) throw ApiError.Invalid("Mevcut şifre hatalı.");
            identity.SetPassword(user, input.Password);
            await identity.RevokeUser(id);
            await db.PasswordResetTokens.Where(t => t.UserId == id && t.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.NoContent();
        }).RequireRateLimiting("auth");
    }

    internal static void ValidateProfile(string? name, string? phone)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || phone?.Length > 30)
            throw ApiError.Invalid("Ad soyad zorunludur. Telefon en fazla 30 karakter olabilir.");
    }

    private static async Task SendAsync(MailMessage mail, IConfiguration config)
    {
        using var smtp = new SmtpClient(config["Smtp:Host"] ?? "mailpit", config.GetValue("Smtp:Port", 1025))
        {
            EnableSsl = config.GetValue<bool>("Smtp:UseTls")
        };
        if (config["Smtp:Username"] is { Length: > 0 } name) smtp.Credentials = new NetworkCredential(name, config["Smtp:Password"]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { await smtp.SendMailAsync(mail, timeout.Token); }
        catch (OperationCanceledException) { throw new SmtpException("SMTP timeout"); }
    }
}
