using System.Security.Claims;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;

namespace MudekOtomasyonu.Services;

/// <summary>Oturumdaki kullanıcının bilgileri (cookie claim'lerinden okunur).</summary>
public sealed record OturumKullanicisi(int Id, string Ad, string Rol, int? BolumId)
{
    public bool Yonetim => Roller.YonetimMi(Rol);
    public bool Yonetici => Roller.YoneticiMi(Rol);
    public bool BolumBaskani => Rol == Roller.BolumBaskani;
    public bool OgretimUyesi => Rol == Roller.OgretimUyesi;

    /// <summary>Kullanıcı verilen bölümün verisini görebilir mi? (Yönetim her şeyi görür.)</summary>
    public bool BolumuGorebilir(int? bolumId) => Yonetim || (bolumId.HasValue && bolumId == BolumId);
}

public static class ClaimTurleri
{
    public const string BolumId = "bolum_id";
}

public static class HttpContextExtensions
{
    public static OturumKullanicisi Kullanici(this HttpContext ctx)
    {
        var p = ctx.User;
        var id = int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException());
        var bolum = p.FindFirstValue(ClaimTurleri.BolumId);
        return new OturumKullanicisi(
            id,
            p.FindFirstValue(ClaimTypes.Name) ?? "",
            p.FindFirstValue(ClaimTypes.Role) ?? "",
            int.TryParse(bolum, out var b) ? b : null);
    }
}

/// <summary>Önemli işlemleri İşlem Geçmişi tablosuna yazar.</summary>
public class AuditService(AppDbContext db, IHttpContextAccessor accessor)
{
    public void Kaydet(string islem, string varlik, int? varlikId = null, string? detay = null)
    {
        var ctx = accessor.HttpContext;
        int? uid = null;
        string ad = "Sistem";
        if (ctx?.User.Identity?.IsAuthenticated == true)
        {
            var k = ctx.Kullanici();
            uid = k.Id;
            ad = k.Ad;
        }
        db.AuditLogs.Add(new AuditLog
        {
            UserId = uid, UserName = ad, Action = islem, Entity = varlik, EntityId = varlikId,
            Details = detay is { Length: > 1000 } ? detay[..1000] : detay,
            IpAddress = ctx?.Connection.RemoteIpAddress?.ToString()
        });
    }
}

/// <summary>
/// Türkçe metinlerde büyük/küçük harf ve Türkçe karakterden bağımsız karşılaştırma.
/// "AMFI-1" = "Amfi-1" = "amfı-1", "sahin" araması "Şahin"i bulur.
/// </summary>
public static class Metin
{
    public static string Katla(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var c in s.Trim())
            sb.Append(c switch
            {
                'İ' or 'I' or 'ı' or 'i' => 'i',
                'Ş' or 'ş' => 's', 'Ğ' or 'ğ' => 'g', 'Ü' or 'ü' => 'u', 'Ö' or 'ö' => 'o', 'Ç' or 'ç' => 'c',
                _ => char.ToLowerInvariant(c)
            });
        return sb.ToString();
    }

    public static bool Esit(string? a, string? b) => Katla(a) == Katla(b);
    public static bool Icerir(string? metin, string? aranan) => Katla(metin).Contains(Katla(aranan), StringComparison.Ordinal);
}

/// <summary>Ortak doğrulama ve hata yanıtı yardımcıları.</summary>
public static class Hata
{
    public static IResult Mesaj(string mesaj, int durum = StatusCodes.Status400BadRequest) =>
        Results.Json(new { mesaj }, statusCode: durum);

    public static IResult Yasak(string mesaj = "Bu işlem için yetkiniz yok.") => Mesaj(mesaj, StatusCodes.Status403Forbidden);
    public static IResult Bulunamadi(string mesaj = "Kayıt bulunamadı.") => Mesaj(mesaj, StatusCodes.Status404NotFound);

    public static string? Zorunlu(string? deger, string alan, int maks = 500)
    {
        if (string.IsNullOrWhiteSpace(deger)) return $"{alan} alanı zorunludur.";
        if (deger.Trim().Length > maks) return $"{alan} en fazla {maks} karakter olabilir.";
        return null;
    }

    public static string? Uzunluk(string? deger, string alan, int maks) =>
        deger != null && deger.Length > maks ? $"{alan} en fazla {maks} karakter olabilir." : null;

    /// <summary>Verilen hata mesajlarından ilk null olmayanı döner.</summary>
    public static string? Ilk(params string?[] hatalar) => hatalar.FirstOrDefault(h => h != null);
}
