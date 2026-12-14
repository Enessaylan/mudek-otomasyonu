using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

public static class AuthEndpoints
{
    public record GirisIstegi(string? Email, string? Sifre, string? GirisTuru);

    /// <summary>Giriş ekranındaki tür seçimi ile hesabın rolü eşleşmelidir.</summary>
    private static readonly Dictionary<string, (string[] Roller, string Ad)> GirisTurleri = new()
    {
        ["yonetim"] = ([Roller.Rektor, Roller.Dekan], "Rektör / Dekan"),
        ["bolum"] = ([Roller.BolumBaskani], "Bölüm Başkanı"),
        ["ogretim"] = ([Roller.OgretimUyesi], "Öğretim Üyesi"),
    };
    public record SifreDegistirIstegi(string? MevcutSifre, string? YeniSifre);

    private static readonly PasswordHasher<User> Hasher = new();

    // Olmayan bir e-posta için de şifre özeti doğrulanır; böylece yanıt süresinden hesabın varlığı anlaşılamaz.
    private static readonly string SahteOzet = Hasher.HashPassword(new User(), Guid.NewGuid().ToString());

    public const int KilitEsigi = 5;                                   // art arda hatalı deneme
    public static readonly TimeSpan KilitSuresi = TimeSpan.FromMinutes(15);

    private static readonly HashSet<string> YayginSifreler = new(StringComparer.OrdinalIgnoreCase)
    {
        "12345678", "123456789", "1234567890", "password1", "parola123", "sifre123", "qwerty123", "abc12345",
        "123qweasd", "1q2w3e4r", "asdf1234", "iloveyou1", "admin123", "selcuk123", "mudek123", "universite1", "galatasaray1", "fenerbahce1"
    };

    /// <summary>Şifre politikası. Rektör ve dekan hesapları tüm verilere eriştiği için daha uzun şifre gerekir.</summary>
    public static string? SifreKurali(string? sifre, string? rol = null)
    {
        int enAz = Roller.YonetimMi(rol) ? 10 : 8;
        if (string.IsNullOrEmpty(sifre) || sifre.Length < enAz) return $"Şifre en az {enAz} karakter olmalıdır.";
        if (sifre.Length > 128) return "Şifre en fazla 128 karakter olabilir.";
        if (!sifre.Any(char.IsLetter) || !sifre.Any(char.IsDigit)) return "Şifre en az bir harf ve bir rakam içermelidir.";
        if (YayginSifreler.Contains(sifre) || sifre.Distinct().Count() < 4) return "Bu şifre çok kolay tahmin edilebilir; daha güçlü bir şifre seçin.";
        return null;
    }

    public const string DamgaClaim = "damga";
    public const string GirisZamaniClaim = "giris_zamani";

    /// <summary>Kullanıcı için oturum çerezi oluşturur (rol, bölüm, güvenlik damgası ve giriş zamanı ile).</summary>
    public static Task OturumAc(HttpContext ctx, User u)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.DisplayName),
            new(ClaimTypes.Role, u.Role),
            new(ClaimTurleri.BolumId, u.DepartmentId?.ToString() ?? ""),
            new(DamgaClaim, u.SecurityStamp),
            new(GirisZamaniClaim, DateTime.UtcNow.Ticks.ToString())
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        return ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    public static object KullaniciDto(User u) => new
    {
        u.Id, u.FullName, u.Title, u.DisplayName, u.Email, u.Role, RolAdi = Roller.Ad(u.Role),
        u.DepartmentId, DepartmentName = u.Department?.Name, u.IsActive, u.MustChangePassword, u.LastLoginAt, u.CreatedAt
    };

    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/auth");

        g.MapPost("/login", async (GirisIstegi req, AppDbContext db, HttpContext ctx, AuditService audit) =>
        {
            var email = req.Email?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(req.Sifre))
                return Hata.Mesaj("E-posta ve şifre zorunludur.");

            var u = await db.Users.Include(x => x.Department).FirstOrDefaultAsync(x => x.Email == email);
            var simdi = DateTime.UtcNow;
            if (u is { LockoutEnd: not null } && u.LockoutEnd > simdi)
            {
                var dk = (int)Math.Ceiling((u.LockoutEnd.Value - simdi).TotalMinutes);
                return Hata.Mesaj($"Çok sayıda hatalı deneme nedeniyle hesap geçici olarak kilitlendi. {dk} dakika sonra tekrar deneyin.", 429);
            }
            var sonuc = Hasher.VerifyHashedPassword(u ?? new User(), u?.PasswordHash ?? SahteOzet, req.Sifre);
            if (u is null || sonuc == PasswordVerificationResult.Failed)
            {
                if (u != null)
                {
                    u.FailedLoginCount++;
                    if (u.FailedLoginCount >= KilitEsigi)
                    {
                        u.LockoutEnd = simdi + KilitSuresi;
                        u.FailedLoginCount = 0;
                        audit.Kaydet("Hesap kilitlendi", "Oturum", u.Id, $"{email} - {KilitEsigi} hatalı deneme");
                    }
                }
                audit.Kaydet("Başarısız giriş", "Oturum", u?.Id, email);
                await db.SaveChangesAsync();
                return Hata.Mesaj("E-posta veya şifre hatalı.", 401);
            }
            u.FailedLoginCount = 0;
            u.LockoutEnd = null;
            if (!u.IsActive) return Hata.Mesaj("Hesabınız pasif durumdadır. Lütfen dekanlık ile iletişime geçin.", 403);
            if (!string.IsNullOrEmpty(req.GirisTuru) && GirisTurleri.TryGetValue(req.GirisTuru, out var tur) && !tur.Roller.Contains(u.Role))
            {
                var dogru = GirisTurleri.First(x => x.Value.Roller.Contains(u.Role)).Value.Ad;
                return Hata.Mesaj($"Bu hesap bir {Roller.Ad(u.Role)} hesabıdır. Lütfen \"{dogru}\" girişini seçin.", 403);
            }

            if (sonuc == PasswordVerificationResult.SuccessRehashNeeded)
                u.PasswordHash = Hasher.HashPassword(u, req.Sifre);

            await OturumAc(ctx, u);

            u.LastLoginAt = DateTime.UtcNow;
            db.AuditLogs.Add(new AuditLog { UserId = u.Id, UserName = u.DisplayName, Action = "Giriş yaptı", Entity = "Oturum", IpAddress = ctx.Connection.RemoteIpAddress?.ToString() });
            await db.SaveChangesAsync();
            return Results.Ok(KullaniciDto(u));
        }).RequireRateLimiting("giris");

        g.MapPost("/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok(new { mesaj = "Çıkış yapıldı." });
        });

        g.MapGet("/me", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var u = await db.Users.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == k.Id);
            return u is null ? Results.Unauthorized() : Results.Ok(KullaniciDto(u));
        }).RequireAuthorization();

        g.MapPost("/change-password", async (SifreDegistirIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var u = await db.Users.FindAsync(k.Id);
            if (u is null) return Results.Unauthorized();
            if (string.IsNullOrEmpty(req.MevcutSifre) ||
                Hasher.VerifyHashedPassword(u, u.PasswordHash, req.MevcutSifre) == PasswordVerificationResult.Failed)
                return Hata.Mesaj("Mevcut şifre hatalı.");
            var hata = SifreKurali(req.YeniSifre, u.Role);
            if (hata != null) return Hata.Mesaj(hata);
            if (req.YeniSifre == req.MevcutSifre) return Hata.Mesaj("Yeni şifre mevcut şifreden farklı olmalıdır.");

            u.PasswordHash = Hasher.HashPassword(u, req.YeniSifre!);
            u.MustChangePassword = false;
            u.SecurityStamp = Guid.NewGuid().ToString("N");   // diğer cihazlardaki oturumlar sonlanır
            audit.Kaydet("Şifre değiştirdi", "Kullanıcı", u.Id);
            await db.SaveChangesAsync();
            await OturumAc(ctx, u);                           // bu cihazdaki oturum yeni damgayla sürer
            return Results.Ok(new { mesaj = "Şifreniz güncellendi." });
        }).RequireAuthorization();

        // Yalnızca geliştirme ortamında demo verisi açıksa giriş ekranında hızlı giriş listesi gösterilir
        g.MapGet("/demo-accounts", (IWebHostEnvironment env, IConfiguration config, AppDbContext db) =>
        {
            if (!env.IsDevelopment() || !config.GetValue<bool>("Seed:DemoData")) return Results.Ok(new { aktif = false });
            var hesaplar = db.Users.Where(u => u.IsActive && u.Email.EndsWith("@demo.edu.tr")).OrderBy(u => u.Id)
                .Select(u => new { u.Email, u.Role, u.FullName, u.Title }).ToList()
                .Select(u => new { u.Email, Rol = u.Role, RolAdi = Roller.Ad(u.Role), Ad = $"{u.Title} {u.FullName}".Trim() });
            return Results.Ok(new { aktif = true, sifre = config["Seed:DemoPassword"], hesaplar });
        });

        // Arayüzün ihtiyaç duyduğu sabit listeler
        g.MapGet("/meta", async (AppDbContext db) => Results.Ok(new
        {
            Olcutler = MudekOlcutleri.Liste.Select(x => new { No = x.Key, Ad = x.Value }),
            Bolumler = await db.Departments.OrderBy(d => d.Name).Select(d => new { d.Id, d.Name, d.Code, d.StudentQuota }).ToListAsync(),
            Roller = Roller.Tumu.Select(r => new { Kod = r, Ad = Roller.Ad(r) }),
            IhtiyacKategorileri = Kategoriler.Ihtiyac,
            Oncelikler = Kategoriler.Oncelik,
            EtkinlikTurleri = Kategoriler.Etkinlik,
            DersTurleri = Kategoriler.DersTuru,
            IzinliUzantilar = FileStorage.IzinliUzantilar.Order(),
            MaxDosyaBoyutuMb = FileStorage.MaxBoyut / 1024 / 1024,
            YaklasmaGunu = DocumentStatusService.YaklasmaEsigi.TotalDays,
            EnKisaPencereGun = DocumentStatusService.EnKisaPencere.TotalDays,
            Hakkinda = new { Imza.Gelistirici, Imza.OgrenciNo, Imza.Kurum, Imza.Danisman, Imza.Surum, Imza.Yil },
            SunucuZamani = DateTime.UtcNow
        })).RequireAuthorization();
    }
}
