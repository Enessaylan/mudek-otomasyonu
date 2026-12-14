using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>
/// Excel / CSV'den toplu veri aktarımı (laboratuvar envanteri ve kullanıcılar).
/// "kaydet=false" ile önce önizleme yapılır; tek bir hatalı satır varsa hiçbir kayıt eklenmez (ya hep ya hiç).
/// </summary>
public static class ImportEndpoints
{
    private const long MaxBoyut = 2 * 1024 * 1024;
    private const int MaxSatir = 2000;
    private static readonly PasswordHasher<User> Hasher = new();

    public static readonly string[] EnvanterBasliklari = ["BolumKodu", "Laboratuvar", "Cihaz", "Kategori", "AktifAdet", "ArizaliAdet", "BirimYenilemeMaliyeti", "BirimOnarimMaliyeti", "FakulteOrtak"];
    public static readonly string[] KullaniciBasliklari = ["AdSoyad", "Unvan", "Eposta", "Rol", "BolumKodu"];

    public record SatirHatasi(int Satir, string Mesaj);

    public static void MapImportEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/import").RequireAuthorization(Politikalar.Yonetici);

        // Boş şablonlar (Excel ile açılır, örnek satır içerir)
        g.MapGet("/template/{tur}", (string tur) =>
        {
            var sb = new StringBuilder();
            if (tur == "envanter")
            {
                sb.AppendLine(string.Join(';', EnvanterBasliklari));
                sb.AppendLine("BM;Gömülü Sistemler Atölyesi;STM32 ARM Deney Seti;Donanım/Teçhizat;18;4;4.200,00;900,00;Hayır");
            }
            else if (tur == "kullanici")
            {
                sb.AppendLine(string.Join(';', KullaniciBasliklari));
                sb.AppendLine("Ad Soyad;Dr. Öğr. Üyesi;ad.soyad@selcuk.edu.tr;Öğretim Üyesi;BM");
                sb.AppendLine("Ad Soyad;Prof. Dr.;bolum.baskani@selcuk.edu.tr;Bölüm Başkanı;BM");
            }
            else return Hata.Bulunamadi("Şablon bulunamadı.");
            return DocumentEndpoints.CsvSonuc(sb, tur == "envanter" ? "Envanter_Sablonu" : "Kullanici_Sablonu");
        });

        g.MapPost("/inventory", async (HttpRequest request, HttpContext ctx, AppDbContext db, AuditService audit, bool? kaydet) =>
        {
            var k = ctx.Kullanici();
            var (satirlar, dosyaHatasi) = await DosyaOku(request, EnvanterBasliklari);
            if (dosyaHatasi != null) return Hata.Mesaj(dosyaHatasi);

            var bolumler = await db.Departments.ToDictionaryAsync(d => Metin.Katla(d.Code), d => d);
            var mevcut = (await db.LabInventories.Select(x => new { x.DepartmentId, x.LabName, x.ItemName }).ToListAsync())
                .Select(x => (x.DepartmentId, Metin.Katla(x.LabName), Metin.Katla(x.ItemName))).ToHashSet();
            var hatalar = new List<SatirHatasi>();
            var yeniler = new List<LabInventory>();

            for (int i = 0; i < satirlar.Count; i++)
            {
                var s = satirlar[i]; int no = i + 2;   // 1. satır başlık
                string Al(int j) => j < s.Length ? s[j] : "";
                if (!bolumler.TryGetValue(Metin.Katla(Al(0)), out var bolum)) { hatalar.Add(new(no, $"Bölüm kodu bulunamadı: \"{Al(0)}\"")); continue; }
                if (!k.Yonetim && bolum.Id != k.BolumId) { hatalar.Add(new(no, "Yalnızca kendi bölümünüzün envanterini aktarabilirsiniz.")); continue; }
                if (string.IsNullOrWhiteSpace(Al(1)) || Al(1).Length > 150) { hatalar.Add(new(no, "Laboratuvar adı boş veya 150 karakterden uzun.")); continue; }
                if (string.IsNullOrWhiteSpace(Al(2)) || Al(2).Length > 150) { hatalar.Add(new(no, "Cihaz adı boş veya 150 karakterden uzun.")); continue; }
                var kategori = string.IsNullOrWhiteSpace(Al(3)) ? "Donanım/Teçhizat" : Kategoriler.Ihtiyac.FirstOrDefault(c => Metin.Esit(c, Al(3)));
                if (kategori is null) { hatalar.Add(new(no, $"Geçersiz kategori: \"{Al(3)}\". Geçerli: {string.Join(", ", Kategoriler.Ihtiyac)}")); continue; }
                if (!int.TryParse(Al(4), out var aktif) || aktif < 0) { hatalar.Add(new(no, "Aktif adet 0 veya pozitif tam sayı olmalı.")); continue; }
                int arizali = 0;
                if (Al(5) != "" && (!int.TryParse(Al(5), out arizali) || arizali < 0)) { hatalar.Add(new(no, "Arızalı adet 0 veya pozitif tam sayı olmalı.")); continue; }
                if (!CsvOkuyucu.TutarOku(Al(6), out var birim) || birim < 0) { hatalar.Add(new(no, "Birim yenileme maliyeti geçersiz.")); continue; }
                decimal onarim = 0;
                if (Al(7) != "" && (!CsvOkuyucu.TutarOku(Al(7), out onarim) || onarim < 0)) { hatalar.Add(new(no, "Birim onarım maliyeti geçersiz.")); continue; }
                var anahtar = (bolum.Id, Metin.Katla(Al(1)), Metin.Katla(Al(2)));
                if (!mevcut.Add(anahtar)) { hatalar.Add(new(no, "Bu laboratuvar ve cihaz zaten kayıtlı (veya dosyada tekrar ediyor).")); continue; }
                yeniler.Add(new LabInventory
                {
                    DepartmentId = bolum.Id, LabName = Al(1).Trim(), ItemName = Al(2).Trim(), Category = kategori,
                    ActiveCount = aktif, FaultyCount = arizali, UnitReplacementCost = birim, UnitRepairCost = onarim,
                    IsSharedFaculty = CsvOkuyucu.EvetMi(Al(8))
                });
            }

            var onizleme = yeniler.Take(50).Select(x => new { Bolum = bolumler.Values.First(d => d.Id == x.DepartmentId).Code, x.LabName, x.ItemName, x.Category, x.ActiveCount, x.FaultyCount, x.UnitReplacementCost, x.UnitRepairCost, x.IsSharedFaculty });
            if (kaydet != true || hatalar.Count > 0)
                return Results.Ok(new { kaydedildi = false, gecerli = yeniler.Count, hatalar, onizleme });

            db.LabInventories.AddRange(yeniler);
            audit.Kaydet("Envanter içe aktardı", "Envanter", null, $"{yeniler.Count} kalem (CSV)");
            await db.SaveChangesAsync();
            return Results.Ok(new { kaydedildi = true, gecerli = yeniler.Count, hatalar, mesaj = $"{yeniler.Count} envanter kalemi eklendi." });
        }).DisableAntiforgery();

        g.MapPost("/users", async (HttpRequest request, AppDbContext db, AuditService audit, bool? kaydet) =>
        {
            var (satirlar, dosyaHatasi) = await DosyaOku(request, KullaniciBasliklari);
            if (dosyaHatasi != null) return Hata.Mesaj(dosyaHatasi);
            var geciciSifre = request.Form["geciciSifre"].ToString();

            var bolumler = await db.Departments.ToDictionaryAsync(d => Metin.Katla(d.Code), d => d);
            var epostalar = (await db.Users.Select(u => u.Email).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hatalar = new List<SatirHatasi>();
            var yeniler = new List<User>();

            for (int i = 0; i < satirlar.Count; i++)
            {
                var s = satirlar[i]; int no = i + 2;
                string Al(int j) => j < s.Length ? s[j] : "";
                if (string.IsNullOrWhiteSpace(Al(0)) || Al(0).Length > 150) { hatalar.Add(new(no, "Ad Soyad boş veya çok uzun.")); continue; }
                var email = Al(2).Trim().ToLowerInvariant();
                if (!System.Net.Mail.MailAddress.TryCreate(email, out _) || email.Length > 200) { hatalar.Add(new(no, $"Geçersiz e-posta: \"{Al(2)}\"")); continue; }
                if (!epostalar.Add(email)) { hatalar.Add(new(no, $"E-posta zaten kayıtlı (veya dosyada tekrar ediyor): {email}")); continue; }
                var rol = RolBul(Al(3));
                if (rol is null) { hatalar.Add(new(no, $"Geçersiz rol: \"{Al(3)}\" (Rektör, Dekan, Bölüm Başkanı, Öğretim Üyesi)")); continue; }
                Department? bolum = null;
                if (!Roller.YonetimMi(rol) && !bolumler.TryGetValue(Metin.Katla(Al(4)), out bolum)) { hatalar.Add(new(no, $"Bölüm kodu bulunamadı: \"{Al(4)}\"")); continue; }
                yeniler.Add(new User
                {
                    FullName = Al(0).Trim(), Title = Al(1).Trim(), Email = email, Role = rol,
                    DepartmentId = bolum?.Id, IsActive = true, MustChangePassword = true
                });
            }

            // Geçici şifre, listedeki en yetkili rolün şifre kuralını sağlamalıdır
            string? sifreHatasi = null;
            if (kaydet == true)
                sifreHatasi = AuthEndpoints.SifreKurali(geciciSifre, yeniler.Any(u => Roller.YonetimMi(u.Role)) ? Roller.Dekan : Roller.OgretimUyesi);

            var onizleme = yeniler.Take(50).Select(u => new { u.FullName, u.Title, u.Email, RolAdi = Roller.Ad(u.Role), Bolum = bolumler.Values.FirstOrDefault(d => d.Id == u.DepartmentId)?.Code });
            if (kaydet != true || hatalar.Count > 0 || sifreHatasi != null)
                return Results.Ok(new { kaydedildi = false, gecerli = yeniler.Count, hatalar, onizleme, sifreHatasi });

            foreach (var u in yeniler) u.PasswordHash = Hasher.HashPassword(u, geciciSifre);
            db.Users.AddRange(yeniler);
            audit.Kaydet("Kullanıcı içe aktardı", "Kullanıcı", null, $"{yeniler.Count} kullanıcı (CSV)");
            await db.SaveChangesAsync();
            return Results.Ok(new { kaydedildi = true, gecerli = yeniler.Count, hatalar, mesaj = $"{yeniler.Count} kullanıcı eklendi. İlk girişte geçici şifrelerini değiştirmeleri istenecek." });
        }).RequireAuthorization(Politikalar.Yonetim).DisableAntiforgery();
    }

    private static string? RolBul(string s)
    {
        var x = Metin.Katla(s).Replace(" ", "");
        return x switch
        {
            "rektor" => Roller.Rektor,
            "dekan" => Roller.Dekan,
            "bolumbaskani" => Roller.BolumBaskani,
            "ogretimuyesi" or "ogretimelemani" or "ogretimgorevlisi" => Roller.OgretimUyesi,
            _ => Roller.Tumu.FirstOrDefault(r => Metin.Esit(r, s))
        };
    }

    private static async Task<(List<string[]> Satirlar, string? Hata)> DosyaOku(HttpRequest request, string[] beklenenBasliklar)
    {
        if (!request.HasFormContentType) return ([], "Dosya yükleme formu bekleniyor.");
        var form = await request.ReadFormAsync();
        var dosya = form.Files.GetFile("file");
        if (dosya is null || dosya.Length == 0) return ([], "Lütfen bir CSV dosyası seçin.");
        if (dosya.Length > MaxBoyut) return ([], "Dosya en fazla 2 MB olabilir.");
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        if (uzanti is ".xlsx" or ".xls")
            return ([], "Excel dosyasını \"Farklı Kaydet > CSV UTF-8 (virgülle ayrılmış)\" veya \"CSV (virgülle ayrılmış)\" olarak kaydedip yükleyin.");
        if (uzanti is not (".csv" or ".txt")) return ([], "Yalnızca .csv dosyası yüklenebilir.");

        using var ms = new MemoryStream();
        await dosya.CopyToAsync(ms);
        var satirlar = CsvOkuyucu.Oku(CsvOkuyucu.Coz(ms.ToArray()));
        if (satirlar.Count < 2) return ([], "Dosyada başlık satırının altında veri bulunamadı.");
        if (satirlar.Count - 1 > MaxSatir) return ([], $"Tek seferde en fazla {MaxSatir} satır aktarılabilir.");
        var baslik = satirlar[0];
        if (baslik.Length < beklenenBasliklar.Length - 1 || !Metin.Esit(baslik[0], beklenenBasliklar[0]))
            return ([], $"Başlık satırı şablonla uyuşmuyor. Beklenen sütunlar: {string.Join(";", beklenenBasliklar)} (şablonu indirip kullanın).");
        return (satirlar.Skip(1).ToList(), null);
    }
}
