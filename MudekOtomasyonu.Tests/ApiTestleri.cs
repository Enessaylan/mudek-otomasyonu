using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MudekOtomasyonu.Tests;

/// <summary>Her test sınıfı için ayrı geçici SQLite veritabanı ve dosya deposu kullanan test sunucusu.</summary>
public class TestSunucusu : WebApplicationFactory<Program>
{
    public const string Sifre = "TestSifre2026";
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "mudek-test-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_klasor);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_klasor, "test.db")};Pooling=False");
        builder.UseSetting("Storage:UploadPath", Path.Combine(_klasor, "uploads"));
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Seed:DemoPassword", Sifre);
        builder.UseSetting("Security:LoginAttemptsPerMinute", "1000");
        builder.UseSetting("Security:AllowHttpCookies", "true");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_klasor, true); } catch { /* geçici klasör */ }
    }

    public async Task<HttpClient> GirisYap(string email)
    {
        var c = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email, sifre = Sifre });
        r.EnsureSuccessStatusCode();
        return c;
    }
}

public class ApiTestleri(TestSunucusu sunucu) : IClassFixture<TestSunucusu>
{
    [Fact]
    public async Task Oturumsuz_istek_401_doner()
    {
        var c = sunucu.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Yanlis_sifre_reddedilir()
    {
        var c = sunucu.CreateClient();
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email = "dekan@demo.edu.tr", sifre = "yanlis-sifre" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Theory]
    [InlineData("dekan@demo.edu.tr", "yonetim", HttpStatusCode.OK)]
    [InlineData("rektor@demo.edu.tr", "yonetim", HttpStatusCode.OK)]
    [InlineData("bb.bilgisayar@demo.edu.tr", "bolum", HttpStatusCode.OK)]
    [InlineData("elif.sahin@demo.edu.tr", "ogretim", HttpStatusCode.OK)]
    [InlineData("elif.sahin@demo.edu.tr", "yonetim", HttpStatusCode.Forbidden)]
    [InlineData("dekan@demo.edu.tr", "ogretim", HttpStatusCode.Forbidden)]
    public async Task Giris_turu_hesabin_rolu_ile_eslesmelidir(string email, string tur, HttpStatusCode beklenen)
    {
        var c = sunucu.CreateClient();
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email, sifre = TestSunucusu.Sifre, girisTuru = tur });
        Assert.Equal(beklenen, r.StatusCode);
    }

    [Fact]
    public async Task Saglik_kontrolu_oturumsuz_calisir()
    {
        var r = await sunucu.CreateClient().GetAsync("/saglik");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task Yedek_veritabani_ve_dosyalari_icerir_ve_yalnizca_yonetime_aciktir()
    {
        var hoca = await sunucu.GirisYap("elif.sahin@demo.edu.tr");
        Assert.Equal(HttpStatusCode.Forbidden, (await hoca.GetAsync("/api/admin/backup")).StatusCode);

        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var r = await dekan.GetAsync("/api/admin/backup");
        r.EnsureSuccessStatusCode();
        using var zip = new System.IO.Compression.ZipArchive(await r.Content.ReadAsStreamAsync());
        var db = zip.GetEntry("veritabani/mudek.db");
        Assert.NotNull(db);
        Assert.True(db!.Length > 0);
        Assert.Contains(zip.Entries, e => e.FullName.StartsWith("yuklenen-dosyalar/"));
    }

    [Fact]
    public async Task Csrf_basligi_olmayan_degistirici_istek_reddedilir()
    {
        var c = sunucu.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email = "dekan@demo.edu.tr", sifre = TestSunucusu.Sifre });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/audit")]
    [InlineData("/api/documents/requests")]
    [InlineData("/api/budget/summary")]
    public async Task Ogretim_uyesi_yonetim_sayfalarina_erisemez(string yol)
    {
        var c = await sunucu.GirisYap("burak.arslan@demo.edu.tr");
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(yol)).StatusCode);
    }

    [Fact]
    public async Task Dekan_tum_bolumlerin_belgelerini_gorur_bolum_baskani_yalnizca_kendininkini()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var hepsi = await dekan.GetFromJsonAsync<JsonElement>("/api/documents/archive");
        var bolumler = hepsi.EnumerateArray().Select(x => x.GetProperty("department").GetString()).Distinct().ToList();
        Assert.True(bolumler.Count >= 2);

        var bb = await sunucu.GirisYap("bb.elektrik@demo.edu.tr");
        var eem = await bb.GetFromJsonAsync<JsonElement>("/api/documents/archive");
        Assert.All(eem.EnumerateArray(), x => Assert.Equal("Elektrik-Elektronik Mühendisliği", x.GetProperty("department").GetString()));
    }

    [Fact]
    public async Task Belge_yukleme_suresi_dolunca_kilitlenir_ve_sure_uzatimi_ile_acilir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var hoca = await sunucu.GirisYap("fatma.aydin@demo.edu.tr");

        // Fatma Aydın'ın süresi geçmiş ve yüklemediği görev (demo verisinde kırmızı)
        var benim = await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my");
        var gecikmis = benim.EnumerateArray().First(a => a.GetProperty("durum").GetProperty("kod").GetString() == "GECIKTI");
        var id = gecikmis.GetProperty("id").GetInt32();

        var r1 = await hoca.PostAsync($"/api/documents/assignments/{id}/upload", Dosya("kanit.pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);

        // Yönetim süre uzatır → yükleme açılır → geç yüklendi (turuncu)
        var uz = await dekan.PostAsJsonAsync($"/api/documents/assignments/{id}/extend", new { yeniSonTarih = DateTime.UtcNow.AddDays(2) });
        uz.EnsureSuccessStatusCode();
        var r2 = await hoca.PostAsync($"/api/documents/assignments/{id}/upload", Dosya("kanit.pdf"));
        r2.EnsureSuccessStatusCode();
        var sonuc = await r2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("GEC_YUKLENDI", sonuc.GetProperty("durum").GetProperty("kod").GetString());
        Assert.Equal("turuncu", sonuc.GetProperty("durum").GetProperty("renk").GetString());
    }

    [Fact]
    public async Task Acilmamis_yukleme_penceresine_belge_yuklenemez()
    {
        var hoca = await sunucu.GirisYap("mustafa.ozturk@demo.edu.tr");
        var benim = await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my");
        var planli = benim.EnumerateArray().First(a => a.GetProperty("durum").GetProperty("kod").GetString() == "PLANLANDI");
        Assert.Equal("gri", planli.GetProperty("durum").GetProperty("renk").GetString());
        var r = await hoca.PostAsync($"/api/documents/assignments/{planli.GetProperty("id").GetInt32()}/upload", Dosya("kanit.pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("henüz açılmadı", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mesaj").GetString());
    }

    [Fact]
    public async Task Cok_kisa_yukleme_penceresi_reddedilir_ve_takvimde_gorunur()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var acilis = DateTime.UtcNow.AddDays(1);
        var kisa = await dekan.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Kısa pencere", criterionNo = 1, startDate = acilis, dueDate = acilis.AddDays(1), departmentIds = new[] { 1 }
        });
        Assert.Equal(HttpStatusCode.BadRequest, kisa.StatusCode);

        var uygun = await dekan.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Öğrenci kabul istatistikleri", criterionNo = 1, startDate = acilis, dueDate = acilis.AddDays(14), departmentIds = new[] { 1 }
        });
        uygun.EnsureSuccessStatusCode();

        var takvim = await dekan.GetFromJsonAsync<JsonElement>("/api/documents/calendar");
        var t = takvim.GetProperty("talepler").EnumerateArray().First(x => x.GetProperty("title").GetString() == "Öğrenci kabul istatistikleri");
        Assert.Equal("PLANLANDI", t.GetProperty("durum").GetProperty("kod").GetString());

        var kapsam = await dekan.GetFromJsonAsync<JsonElement>("/api/documents/coverage");
        Assert.Equal(9, kapsam.GetArrayLength());
    }

    [Fact]
    public async Task Izin_verilmeyen_dosya_turu_reddedilir()
    {
        var hoca = await sunucu.GirisYap("zeynep.koc@demo.edu.tr");
        var benim = await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my");
        var acik = benim.EnumerateArray().First(a => a.GetProperty("durum").GetProperty("yuklemeAcik").GetBoolean());
        var r = await hoca.PostAsync($"/api/documents/assignments/{acik.GetProperty("id").GetInt32()}/upload", Dosya("virus.exe"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Baskasinin_belge_gorevine_yukleme_yapilamaz()
    {
        var burak = await sunucu.GirisYap("burak.arslan@demo.edu.tr");
        var elif = await sunucu.GirisYap("elif.sahin@demo.edu.tr");
        var burakinki = (await burak.GetFromJsonAsync<JsonElement>("/api/documents/my")).EnumerateArray().First().GetProperty("id").GetInt32();
        var r = await elif.PostAsync($"/api/documents/assignments/{burakinki}/upload", Dosya("kanit.pdf"));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Ihtiyac_talebi_onay_akisi_sirayla_ilerler()
    {
        var hoca = await sunucu.GirisYap("elif.sahin@demo.edu.tr");
        var bb = await sunucu.GirisYap("bb.bilgisayar@demo.edu.tr");
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");

        var r = await hoca.PostAsJsonAsync("/api/needs", new
        {
            departmentId = 1, title = "Arduino Seti", category = "Donanım/Teçhizat", quantity = 10, unitCost = 1500m,
            priority = "Yüksek", criterionNo = 7, justification = "BM-101 laboratuvarı"
        });
        r.EnsureSuccessStatusCode();
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // Öğretim üyesi kendi talebini onaylayamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await hoca.PostAsJsonAsync($"/api/needs/{id}/decision", new { karar = "bolum_onay" })).StatusCode);
        // Bölüm başkanı dekanlık onayı veremez
        Assert.Equal(HttpStatusCode.Forbidden, (await bb.PostAsJsonAsync($"/api/needs/{id}/decision", new { karar = "dekan_onay" })).StatusCode);
        (await bb.PostAsJsonAsync($"/api/needs/{id}/decision", new { karar = "bolum_onay" })).EnsureSuccessStatusCode();
        (await dekan.PostAsJsonAsync($"/api/needs/{id}/decision", new { karar = "dekan_onay" })).EnsureSuccessStatusCode();

        var liste = await dekan.GetFromJsonAsync<JsonElement>("/api/needs");
        var talep = liste.EnumerateArray().First(n => n.GetProperty("id").GetInt32() == id);
        Assert.Equal("DekanlikOnayli", talep.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Ders_programinda_derslik_cakismasi_engellenir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var mevcut = (await dekan.GetFromJsonAsync<JsonElement>("/api/schedule?departmentId=1")).GetProperty("dersler").EnumerateArray().First();
        var r = await dekan.PostAsJsonAsync("/api/schedule", new
        {
            departmentId = 1, semester = mevcut.GetProperty("semester").GetString(), courseCode = "TST-1", courseName = "Test",
            courseType = "Teorik", room = mevcut.GetProperty("room").GetString(), dayOfWeek = mevcut.GetProperty("dayOfWeek").GetInt32(),
            startTime = mevcut.GetProperty("startTime").GetString(), endTime = mevcut.GetProperty("endTime").GetString(), classYear = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("çakışması", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mesaj").GetString());
    }

    [Fact]
    public async Task Kapasite_analizi_rapordaki_degeri_verir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var kap = await dekan.GetFromJsonAsync<JsonElement>("/api/capacity");
        var bm304 = kap.EnumerateArray().First(x => x.GetProperty("dersKodu").GetString() == "BM-304");
        Assert.Equal(30, bm304.GetProperty("gerekenCihaz").GetInt32());
        Assert.Equal(12, bm304.GetProperty("eksikCihaz").GetInt32());
        Assert.Equal(50400m, bm304.GetProperty("tahminiMaliyet").GetDecimal());
    }

    private static MultipartFormDataContent Dosya(string ad)
    {
        var icerik = new ByteArrayContent("%PDF-1.4 test"u8.ToArray());
        icerik.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { icerik, "file", ad } };
    }
}
