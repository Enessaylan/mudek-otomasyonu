using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Endpoints;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

// Rapor ve CSV çıktılarında Türkçe sayı/tarih biçimi (sunucunun dil ayarından bağımsız)
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new System.Globalization.CultureInfo("tr-TR");
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new System.Globalization.CultureInfo("tr-TR");

// Sunucu uygulamayı başka bir klasörden başlatsa da (ör. Windows hizmeti, zamanlanmış görev) arayüz ve veriler
// uygulamanın kendi klasöründen okunur.
string? icerikKoku = null;
if (!Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")) &&
    Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot")))
    icerikKoku = AppContext.BaseDirectory;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = icerikKoku });

// ---------------- Veritabanı (SQLite, kalıcı) ----------------
// Göreli yollar uygulama klasörüne göre çözülür (IIS / systemd / Docker'da çalışma klasörü farklı olabilir).
var baglantiYapici = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("Default") ?? "Data Source=App_Data/mudek.db");
if (!Path.IsPathRooted(baglantiYapici.DataSource))
    baglantiYapici.DataSource = Path.Combine(builder.Environment.ContentRootPath, baglantiYapici.DataSource);
Directory.CreateDirectory(Path.GetDirectoryName(baglantiYapici.DataSource)!);
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(baglantiYapici.ToString()));

// ---------------- Oturum anahtarları (kalıcı) ----------------
// Anahtarlar App_Data/keys altında saklanır; böylece sunucu yeniden başladığında kullanıcıların oturumu düşmez.
var anahtarKlasoru = builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } kp
    ? Path.GetFullPath(kp, builder.Environment.ContentRootPath)
    : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
var dp = builder.Services.AddDataProtection()
    .SetApplicationName("MudekOtomasyonu")
    .PersistKeysToFileSystem(new DirectoryInfo(anahtarKlasoru));
if (OperatingSystem.IsWindows()) dp.ProtectKeysWithDpapi();

// ---------------- Ters vekil (Nginx / Apache / bulut yük dengeleyici) ----------------
// Açıkken gerçek istemci IP'si (giriş hız sınırı için) ve HTTPS bilgisi X-Forwarded-* başlıklarından okunur.
var tersVekil = builder.Configuration.GetValue("ReverseProxy:Enabled", false);
if (tersVekil)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });
}

// ---------------- Servisler ----------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<FileStorage>();
builder.Services.AddScoped<AuditService>();
// ---------------- E-posta bildirimleri (SMTP; ayarlar "Eposta" bölümünde, şifre user-secrets / ortam değişkeninde) ----------------
builder.Services.Configure<EpostaAyarlari>(builder.Configuration.GetSection("Eposta"));
builder.Services.AddSingleton<EpostaKuyrugu>();
builder.Services.AddSingleton<IEpostaGonderici, SmtpEpostaGonderici>();
builder.Services.AddHostedService<EpostaArkaPlanServisi>();
builder.Services.AddScoped<BildirimServisi>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = FileStorage.MaxBoyut + 1024 * 1024);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = FileStorage.MaxBoyut + 1024 * 1024);

// ---------------- Kimlik doğrulama (Cookie) ----------------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "mudek.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        // Canlı ortamda çerez yalnızca HTTPS üzerinden gönderilir (yalnızca HTTP ile denemek için Security:AllowHttpCookies=true)
        o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Configuration.GetValue("Security:AllowHttpCookies", false)
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        // API olduğu için yönlendirme yerine 401/403 döndür
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        // Pasif edilen, rolü/bölümü değişen veya şifresi değiştirilen kullanıcının oturumunu anında geçersiz kıl.
        // Kayan süreye rağmen bir oturum en fazla 12 saat yaşar.
        o.Events.OnValidatePrincipal = async c =>
        {
            var idStr = c.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var db = c.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var u = int.TryParse(idStr, out var id) ? await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) : null;
            var rol = c.Principal?.FindFirstValue(ClaimTypes.Role);
            var bolum = c.Principal?.FindFirstValue(ClaimTurleri.BolumId) ?? "";
            var damga = c.Principal?.FindFirstValue(AuthEndpoints.DamgaClaim);
            var giris = long.TryParse(c.Principal?.FindFirstValue(AuthEndpoints.GirisZamaniClaim), out var t) ? new DateTime(t, DateTimeKind.Utc) : DateTime.MinValue;
            if (u is null || !u.IsActive || u.Role != rol || (u.DepartmentId?.ToString() ?? "") != bolum ||
                u.SecurityStamp != damga || DateTime.UtcNow - giris > TimeSpan.FromHours(12))
            {
                c.RejectPrincipal();
                await c.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politikalar.Yonetim, p => p.RequireRole(Roller.Rektor, Roller.Dekan))
    .AddPolicy(Politikalar.Yonetici, p => p.RequireRole(Roller.Rektor, Roller.Dekan, Roller.BolumBaskani));

// Kaba kuvvet (brute-force) giriş denemelerine karşı hız sınırlama (IP başına dakikada N deneme)
var girisLimiti = builder.Configuration.GetValue("Security:LoginAttemptsPerMinute", 10);
// Belge son tarihine kaç gün kala "yaklaşıyor" (sarı) uyarısı verileceği
DocumentStatusService.YaklasmaEsigi = TimeSpan.FromDays(Math.Clamp(builder.Configuration.GetValue("Belge:YaklasmaGunu", 7), 1, 60));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("giris", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = girisLimiti, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (tersVekil) app.UseForwardedHeaders();

await SeedData.InitializeAsync(app.Services);
app.Logger.LogInformation("MÜDEK Otomasyonu v{Surum} · Geliştiren: {Gelistirici} · {Kurum}", Imza.Surum, Imza.Gelistirici, Imza.Kurum);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(e => e.Run(async ctx =>
    {
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { mesaj = "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin." });
    }));
    app.UseHsts();
}

// Canlı ortamda HTTP ile gelen istekler HTTPS'e yönlendirilir (Https:Redirect=true, IIS kurulum betiği ayarlar)
if (app.Configuration.GetValue("Https:Redirect", false))
    app.UseHttpsRedirection();

// Güvenlik başlıkları
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "same-origin";
    h["X-Gelistirici"] = "Enes Saylan";
    // API yanıtları (kişisel veri içerir) ortak bilgisayarlarda tarayıcı önbelleğinde kalmasın
    if (ctx.Request.Path.StartsWithSegments("/api")) h.CacheControl = "no-store";
    await next();
});

// CSRF koruması: durum değiştiren API isteklerinde özel başlık zorunlu.
// Tarayıcılar başka bir siteden bu başlığı CORS izni olmadan gönderemez (SameSite=Strict cookie ile birlikte).
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api") &&
        !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) &&
        ctx.Request.Headers["X-Requested-With"] != "MudekApp")
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { mesaj = "Geçersiz istek başlığı." });
        return;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        // Arayüz güncellemeleri hemen görünsün
        c.Context.Response.Headers.CacheControl = "no-cache";
    }
});

app.UseRateLimiter();
app.UseAuthentication();

// Geçici şifreyle giren kullanıcı, şifresini değiştirene kadar yalnızca oturum işlemlerini (/api/auth/*: giriş, çıkış,
// şifre değiştirme, profil) yapabilir; diğer tüm API istekleri 403 ile reddedilir.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true && ctx.Request.Path.StartsWithSegments("/api") &&
        !ctx.Request.Path.StartsWithSegments("/api/auth"))
    {
        var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
        var id = ctx.Kullanici().Id;
        if (await db.Users.AnyAsync(u => u.Id == id && u.MustChangePassword))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { mesaj = "Devam etmeden önce geçici şifrenizi değiştirmelisiniz.", sifreDegistir = true });
            return;
        }
    }
    await next();
});

app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapUserEndpoints();
api.MapDocumentEndpoints();
api.MapDocumentCalendarEndpoints();
api.MapInventoryEndpoints();
api.MapBudgetEndpoints();
api.MapScheduleEndpoints();
api.MapDashboardEndpoints();

api.MapAdminEndpoints();
api.MapNotificationEndpoints();
api.MapImportEndpoints();

// Sağlık kontrolü: sunucu izleme araçları ve yük dengeleyiciler için (oturum gerektirmez)
app.MapGet("/saglik", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { durum = "çalışıyor", surum = Imza.Surum, zaman = DateTime.UtcNow })
        : Results.Json(new { durum = "veritabanına ulaşılamıyor" }, statusCode: 503));

// Bilinmeyen API yolları için JSON 404
app.MapFallback("/api/{**yol}", () => Hata.Bulunamadi("İstenen API adresi bulunamadı."));

app.Run();

public partial class Program;
