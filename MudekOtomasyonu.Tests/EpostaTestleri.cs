using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Tests;

/// <summary>Gerçek SMTP yerine gönderilen e-postaları bellekte toplayan sahte gönderici.</summary>
public class SahteEpostaGonderici : IEpostaGonderici
{
    public ConcurrentQueue<EpostaMesaji> Gonderilenler { get; } = new();
    public Task GonderAsync(EpostaMesaji m, CancellationToken ct) { Gonderilenler.Enqueue(m); return Task.CompletedTask; }
}

/// <summary>E-posta bildirimleri açık test sunucusu.</summary>
public class EpostaTestSunucusu : TestSunucusu
{
    public SahteEpostaGonderici Gonderici { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Eposta:Etkin", "true");
        builder.UseSetting("Eposta:SmtpSunucu", "smtp.test.local");
        builder.UseSetting("Eposta:GonderenAdres", "mudek@test.local");
        builder.UseSetting("Eposta:UygulamaAdresi", "https://mudek.test.local");
        builder.ConfigureTestServices(s => s.AddSingleton<IEpostaGonderici>(Gonderici));
    }
}

public class EpostaTestleri(EpostaTestSunucusu sunucu) : IClassFixture<EpostaTestSunucusu>
{
    private async Task<EpostaMesaji?> Bekle(Func<EpostaMesaji, bool> kosul)
    {
        for (int i = 0; i < 50; i++)
        {
            var m = sunucu.Gonderici.Gonderilenler.FirstOrDefault(kosul);
            if (m != null) return m;
            await Task.Delay(100);
        }
        return null;
    }

    [Fact]
    public async Task Rektor_belge_istediginde_ogretim_uyesine_eposta_gider()
    {
        var rektor = await sunucu.GirisYap("rektor@demo.edu.tr");
        var hoca = await sunucu.GirisYap("zeynep.koc@demo.edu.tr");
        var hocaId = (await hoca.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetInt32();

        (await rektor.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Ders öğrenme çıktıları matrisi", criterionNo = 3, dueDate = DateTime.UtcNow.AddDays(10), assigneeIds = new[] { hocaId }
        })).EnsureSuccessStatusCode();

        var m = await Bekle(x => x.Alici == "zeynep.koc@demo.edu.tr" && x.Metin.Contains("Ders öğrenme çıktıları matrisi"));
        Assert.NotNull(m);
        Assert.Equal("Yeni belge talebi", m!.Baslik);
        Assert.Equal("belgelerim", m.Sayfa);
        Assert.Contains("https://mudek.test.local/#belgelerim", EpostaSablonu.Html(m, "https://mudek.test.local"));
    }

    [Fact]
    public async Task Basarisiz_islemde_eposta_gonderilmez()
    {
        var rektor = await sunucu.GirisYap("rektor@demo.edu.tr");
        var once = sunucu.Gonderici.Gonderilenler.Count;
        // Geçersiz istek (son tarih geçmişte) → kayıt yok → e-posta da yok
        var r = await rektor.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Geçersiz talep", criterionNo = 3, dueDate = DateTime.UtcNow.AddDays(-1), departmentIds = new[] { 1 }
        });
        Assert.False(r.IsSuccessStatusCode);
        await Task.Delay(500);
        Assert.DoesNotContain(sunucu.Gonderici.Gonderilenler.Skip(once), x => x.Metin.Contains("Geçersiz talep"));
    }

    [Fact]
    public async Task Test_epostasi_yalnizca_yonetime_acik_ve_yoneticinin_adresine_gider()
    {
        var hoca = await sunucu.GirisYap("burak.arslan@demo.edu.tr");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await hoca.PostAsync("/api/admin/test-email", null)).StatusCode);

        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        (await dekan.PostAsync("/api/admin/test-email", null)).EnsureSuccessStatusCode();
        Assert.Contains(sunucu.Gonderici.Gonderilenler, x => x.Alici == "dekan@demo.edu.tr" && x.Baslik == "Test e-postası");

        var durum = await dekan.GetFromJsonAsync<JsonElement>("/api/admin/email-status");
        Assert.True(durum.GetProperty("hazir").GetBoolean());
        Assert.False(durum.TryGetProperty("sifre", out _));   // şifre asla döndürülmez
    }

    [Fact]
    public void Eposta_icerigi_html_kodlanir()
    {
        var html = EpostaSablonu.Html(new EpostaMesaji("a@b.c", "Ad <script>", "Konu", "<b>Başlık</b>", "\"<img src=x onerror=alert(1)>\"", "belgelerim"), "https://x");
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&lt;b&gt;Başlık&lt;/b&gt;", html);
    }
}
