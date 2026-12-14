using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;

namespace MudekOtomasyonu.Services;

/// <summary>
/// E-posta ayarları (appsettings.json → "Eposta"). Şifre asla dosyaya yazılmaz:
/// geliştirmede "dotnet user-secrets", sunucuda ortam değişkeni (Eposta__Sifre) ile verilir.
/// </summary>
public class EpostaAyarlari
{
    public bool Etkin { get; set; }
    public string SmtpSunucu { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool Ssl { get; set; } = true;                 // 587: STARTTLS, 465 desteklenmez (System.Net.Mail)
    public string KullaniciAdi { get; set; } = "";
    public string Sifre { get; set; } = "";
    public string GonderenAdres { get; set; } = "";
    public string GonderenAd { get; set; } = "MÜDEK Otomasyonu";
    public string UygulamaAdresi { get; set; } = "http://localhost:5164";   // e-postadaki "Sisteme git" bağlantısı

    // Kullanıcı adı verildiyse şifre de gerekir (ör. Gmail uygulama şifresi)
    public bool Hazir => Etkin && !string.IsNullOrWhiteSpace(SmtpSunucu) && !string.IsNullOrWhiteSpace(GonderenAdres)
                         && (string.IsNullOrEmpty(KullaniciAdi) || !string.IsNullOrEmpty(Sifre));
}

public record EpostaMesaji(string Alici, string AliciAd, string Konu, string Baslik, string Metin, string? Sayfa);

/// <summary>E-postayı gerçekten gönderen bileşen (testlerde sahte bir sürümle değiştirilir).</summary>
public interface IEpostaGonderici
{
    Task GonderAsync(EpostaMesaji m, CancellationToken ct);
}

public class SmtpEpostaGonderici(IOptionsMonitor<EpostaAyarlari> ayar) : IEpostaGonderici
{
    public async Task GonderAsync(EpostaMesaji m, CancellationToken ct)
    {
        var a = ayar.CurrentValue;
        using var istemci = new SmtpClient(a.SmtpSunucu, a.Port)
        {
            EnableSsl = a.Ssl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 20000,
            Credentials = string.IsNullOrEmpty(a.KullaniciAdi) ? null : new NetworkCredential(a.KullaniciAdi, a.Sifre)
        };
        using var posta = new MailMessage
        {
            From = new MailAddress(a.GonderenAdres, a.GonderenAd),
            Subject = m.Konu,
            Body = EpostaSablonu.Html(m, a.UygulamaAdresi),
            IsBodyHtml = true,
            BodyEncoding = System.Text.Encoding.UTF8,
            SubjectEncoding = System.Text.Encoding.UTF8
        };
        posta.To.Add(new MailAddress(m.Alici, m.AliciAd));
        posta.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(EpostaSablonu.DuzMetin(m, a.UygulamaAdresi), System.Text.Encoding.UTF8, "text/plain"));
        await istemci.SendMailAsync(posta, ct);
    }
}

/// <summary>Bildirim e-postasının görünümü (tüm içerik HTML kodlanır).</summary>
public static class EpostaSablonu
{
    public static string Html(EpostaMesaji m, string uygulamaAdresi)
    {
        string E(string s) => WebUtility.HtmlEncode(s);
        var link = $"{uygulamaAdresi.TrimEnd('/')}/#{Uri.EscapeDataString(m.Sayfa ?? "dashboard")}";
        return $"""
            <!DOCTYPE html><html lang="tr"><body style="margin:0;background:#f5f7fb;font-family:Segoe UI,Arial,sans-serif;color:#1e293b">
            <table width="100%" cellpadding="0" cellspacing="0" style="padding:24px 0"><tr><td align="center">
              <table width="560" cellpadding="0" cellspacing="0" style="background:#ffffff;border-radius:14px;overflow:hidden;border:1px solid #e2e8f0">
                <tr><td style="background:#4f46e5;color:#ffffff;padding:18px 24px;font-size:16px;font-weight:bold">MÜDEK Otomasyonu · Teknoloji Fakültesi</td></tr>
                <tr><td style="padding:24px">
                  <p style="margin:0 0 6px;font-size:14px;color:#64748b">Sayın {E(m.AliciAd)},</p>
                  <h2 style="margin:0 0 12px;font-size:18px">{E(m.Baslik)}</h2>
                  <p style="margin:0 0 20px;font-size:14px;line-height:1.6">{E(m.Metin)}</p>
                  <a href="{E(link)}" style="display:inline-block;background:#4f46e5;color:#ffffff;text-decoration:none;padding:10px 18px;border-radius:10px;font-size:14px;font-weight:bold">Sisteme git</a>
                </td></tr>
                <tr><td style="padding:14px 24px;background:#f8fafc;font-size:11px;color:#64748b">Bu e-posta MÜDEK Otomasyonu tarafından otomatik gönderilmiştir; lütfen yanıtlamayın.</td></tr>
              </table>
            </td></tr></table></body></html>
            """;
    }

    public static string DuzMetin(EpostaMesaji m, string uygulamaAdresi) =>
        $"Sayın {m.AliciAd},\n\n{m.Baslik}\n\n{m.Metin}\n\nSisteme git: {uygulamaAdresi.TrimEnd('/')}/#{m.Sayfa ?? "dashboard"}\n\n" +
        "Bu e-posta MÜDEK Otomasyonu tarafından otomatik gönderilmiştir.";
}

/// <summary>Gönderilecek e-postaların kuyruğu. İstekler e-postanın gönderilmesini beklemez.</summary>
public class EpostaKuyrugu
{
    private readonly Channel<EpostaMesaji> _kanal = Channel.CreateBounded<EpostaMesaji>(new BoundedChannelOptions(5000)
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });

    public void Ekle(EpostaMesaji m) => _kanal.Writer.TryWrite(m);
    public ChannelReader<EpostaMesaji> Okuyucu => _kanal.Reader;
}

/// <summary>
/// Arka plan işi: (1) kuyruktaki e-postaları gönderir (3 deneme), (2) saatte bir tüm kullanıcılar için
/// yaklaşan belge son tarihlerini kontrol edip hatırlatma bildirimi (ve e-postası) üretir.
/// </summary>
public class EpostaArkaPlanServisi(EpostaKuyrugu kuyruk, IEpostaGonderici gonderici, IServiceScopeFactory kapsam,
    IOptionsMonitor<EpostaAyarlari> ayar, ILogger<EpostaArkaPlanServisi> log) : BackgroundService
{
    public static TimeSpan KontrolAraligi { get; set; } = TimeSpan.FromHours(1);

    protected override Task ExecuteAsync(CancellationToken ct) => Task.WhenAll(GonderimDongusu(ct), SonTarihDongusu(ct));

    private async Task GonderimDongusu(CancellationToken ct)
    {
        await foreach (var m in kuyruk.Okuyucu.ReadAllAsync(ct))
        {
            if (!ayar.CurrentValue.Hazir) continue;
            for (int deneme = 1; deneme <= 3; deneme++)
            {
                try
                {
                    await gonderici.GonderAsync(m, ct);
                    log.LogInformation("E-posta gönderildi: {Alici} - {Konu}", m.Alici, m.Konu);
                    break;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "E-posta gönderilemedi ({Deneme}/3): {Alici}", deneme, m.Alici);
                    if (deneme < 3) await Task.Delay(TimeSpan.FromSeconds(5 * deneme), ct);
                }
            }
        }
    }

    private async Task SonTarihDongusu(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(30), ct); } catch (OperationCanceledException) { return; }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var s = kapsam.CreateScope();
                var db = s.ServiceProvider.GetRequiredService<AppDbContext>();
                var bildirim = s.ServiceProvider.GetRequiredService<BildirimServisi>();
                var kisiler = await db.DocumentAssignments.Where(a => a.Files.Count == 0 && a.Assignee!.IsActive)
                    .Select(a => a.AssigneeId).Distinct().ToListAsync(ct);
                foreach (var id in kisiler) await bildirim.YaklasanSonTarihleriKontrolEt(id);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogWarning(ex, "Son tarih hatırlatma kontrolü başarısız."); }
            try { await Task.Delay(KontrolAraligi, ct); } catch (OperationCanceledException) { return; }
        }
    }
}
