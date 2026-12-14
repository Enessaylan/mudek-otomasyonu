using System.IO.Compression;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>Sistem bakımı: yedek alma ve sistem bilgisi (yalnızca Rektör / Dekan).</summary>
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/admin").RequireAuthorization(Politikalar.Yonetim);

        // Veritabanının tutarlı anlık kopyası (VACUUM INTO) + yüklenen tüm dosyalar tek ZIP olarak indirilir.
        // Uygulama çalışırken güvenle alınabilir.
        g.MapGet("/backup", async (AppDbContext db, FileStorage storage, AuditService audit) =>
        {
            var gecici = Path.Combine(Path.GetTempPath(), "mudek-yedek-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(gecici);
            try
            {
                var dbKopya = Path.Combine(gecici, "mudek.db");
                await db.Database.ExecuteSqlAsync($"VACUUM INTO {dbKopya}"); // yol parametre olarak gönderilir

                var zipYolu = Path.Combine(Path.GetTempPath(), $"mudek-yedek-{Guid.NewGuid():N}.zip");
                var atlanan = new List<string>();
                try
                {
                    using var zip = ZipFile.Open(zipYolu, ZipArchiveMode.Create);
                    zip.CreateEntryFromFile(dbKopya, "veritabani/mudek.db", CompressionLevel.Optimal);
                    var kok = storage.Kok;
                    if (Directory.Exists(kok))
                        foreach (var dosya in Directory.EnumerateFiles(kok, "*", SearchOption.AllDirectories))
                        {
                            var ad = "yuklenen-dosyalar/" + Path.GetRelativePath(kok, dosya).Replace('\\', '/');
                            try
                            {
                                // O an yüklenmekte olan bir dosya yedeği bozmasın: paylaşımlı okunur, okunamazsa atlanır
                                await using var kaynak = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                                await using var hedef = zip.CreateEntry(ad, CompressionLevel.Fastest).Open();
                                await kaynak.CopyToAsync(hedef);
                            }
                            catch (IOException) { atlanan.Add(ad); }
                        }
                    var bilgi = zip.CreateEntry("YEDEK_BILGISI.txt");
                    await using var w = new StreamWriter(bilgi.Open());
                    await w.WriteAsync($"MÜDEK Otomasyonu v{Imza.Surum} yedeği\nOluşturulma (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}\n\n" +
                        "Geri yükleme: uygulamayı durdurun, veritabani/mudek.db dosyasını App_Data/mudek.db olarak,\n" +
                        "yuklenen-dosyalar klasörünün içeriğini App_Data/uploads altına kopyalayın, uygulamayı başlatın.\n" +
                        (atlanan.Count > 0 ? $"\nYedek sırasında kullanımda olduğu için atlanan dosyalar:\n{string.Join("\n", atlanan)}\n" : ""));
                }
                catch
                {
                    try { File.Delete(zipYolu); } catch { /* geçici dosya */ }
                    throw;
                }

                audit.Kaydet("Sistem yedeği indirdi", "Sistem");
                await db.SaveChangesAsync();
                var akis = new FileStream(zipYolu, FileMode.Open, FileAccess.Read, FileShare.None, 81920, FileOptions.DeleteOnClose);
                return Results.File(akis, "application/zip", $"MUDEK_Yedek_{DateTime.Now:yyyyMMdd_HHmm}.zip");
            }
            finally
            {
                try { Directory.Delete(gecici, true); } catch { /* geçici klasör */ }
            }
        });

        // E-posta ayar durumu (şifre asla döndürülmez)
        g.MapGet("/email-status", (IOptionsMonitor<EpostaAyarlari> ayar) =>
        {
            var a = ayar.CurrentValue;
            return Results.Ok(new
            {
                a.Etkin, a.Hazir, a.SmtpSunucu, a.Port, a.GonderenAdres, a.UygulamaAdresi,
                SifreTanimli = !string.IsNullOrEmpty(a.Sifre)
            });
        });

        // Test e-postası: oturumdaki yöneticinin adresine doğrudan (kuyruğu beklemeden) gönderilir; hata ayrıntısı gösterilir
        g.MapPost("/test-email", async (HttpContext ctx, AppDbContext db, IOptionsMonitor<EpostaAyarlari> ayar,
            IEpostaGonderici gonderici, AuditService audit, ILogger<EpostaAyarlari> log) =>
        {
            var a = ayar.CurrentValue;
            if (!a.Etkin) return Hata.Mesaj("E-posta bildirimleri kapalı (Eposta:Etkin = false).");
            if (!a.Hazir) return Hata.Mesaj("E-posta ayarları eksik: SMTP sunucusu ve gönderen adresi tanımlanmalı.");
            var u = await db.Users.FindAsync(ctx.Kullanici().Id);
            if (u is null) return Results.Unauthorized();
            try
            {
                await gonderici.GonderAsync(new EpostaMesaji(u.Email, u.DisplayName, "MÜDEK Otomasyonu: Test e-postası",
                    "Test e-postası", "Bu e-postayı görüyorsanız MÜDEK Otomasyonu e-posta bildirimleri doğru yapılandırılmıştır.", "dashboard"), ctx.RequestAborted);
                audit.Kaydet("Test e-postası gönderdi", "Sistem", null, u.Email);
                await db.SaveChangesAsync();
                return Results.Ok(new { mesaj = $"Test e-postası {u.Email} adresine gönderildi. Gelen kutusunu (ve Spam klasörünü) kontrol edin." });
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Test e-postası gönderilemedi");
                var ayrinti = ex is SmtpException se && se.Message.Contains("5.7.") || ex.InnerException?.Message.Contains("5.7.") == true
                    ? " Gmail kullanıyorsanız normal şifre yerine 16 haneli \"Uygulama Şifresi\" girmelisiniz."
                    : "";
                return Hata.Mesaj($"E-posta gönderilemedi: {ex.GetBaseException().Message}{ayrinti}", 502);
            }
        });

        g.MapGet("/system", async (AppDbContext db, FileStorage storage, IWebHostEnvironment env) =>
        {
            long boyut = 0; int dosyaSayisi = 0;
            if (Directory.Exists(storage.Kok))
                foreach (var f in Directory.EnumerateFiles(storage.Kok, "*", SearchOption.AllDirectories)) { boyut += new FileInfo(f).Length; dosyaSayisi++; }
            return Results.Ok(new
            {
                Surum = Imza.Surum,
                Ortam = env.EnvironmentName,
                Kullanici = await db.Users.CountAsync(u => u.IsActive),
                BelgeTalebi = await db.DocumentRequests.CountAsync(),
                DosyaSayisi = dosyaSayisi,
                DepolamaMb = Math.Round(boyut / 1024.0 / 1024.0, 1),
                SonYedek = await db.AuditLogs.Where(a => a.Action == "Sistem yedeği indirdi").OrderByDescending(a => a.Id).Select(a => (DateTime?)a.CreatedAt).FirstOrDefaultAsync()
            });
        });
    }
}
