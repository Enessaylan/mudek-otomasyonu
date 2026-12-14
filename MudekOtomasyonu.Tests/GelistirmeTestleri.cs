using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Tests;

/// <summary>Algoritma geliştirmeleri: şube sayısı, onarım–yenileme karşılaştırması, bütçe kısıtlı yatırım planı.</summary>
public class AlgoritmaGelistirmeTestleri
{
    [Fact]
    public void Sube_ve_onarim_verilmezse_sonuc_rapordaki_formulle_ayni()
    {
        var s = CapacityAnalysis.Hesapla(60, 2, 18, 4200m);
        Assert.Equal((30, 12, 50_400m), (s.Gereken, s.Eksik, s.TahminiMaliyet));
        Assert.Equal(50_400m, s.OptimumMaliyet);
        Assert.Equal(0, s.OnarilacakAdet);
    }

    [Fact]
    public void Sube_sayisi_ayni_anda_gereken_cihazi_azaltir()
    {
        // 40 öğrenci, 2 şube → oturumda 20 öğrenci; 8 öğr./cihaz → 3 cihaz yeterli
        var s = CapacityAnalysis.Hesapla(40, 8, 4, 165_000m, subeSayisi: 2);
        Assert.Equal(20, s.OturumOgrenci);
        Assert.Equal(3, s.Gereken);
        Assert.True(s.Yeterli);
    }

    [Fact]
    public void Onarim_yenilemeden_ucuzsa_once_arizalilar_onarilir()
    {
        // 12 eksik, 4 arızalı; onarım 900 TL < yenileme 4.200 TL
        var s = CapacityAnalysis.Hesapla(60, 2, 18, 4200m, arizaliCihaz: 4, onarimMaliyeti: 900m);
        Assert.Equal(4, s.OnarilacakAdet);
        Assert.Equal(8, s.SatinAlinacakAdet);
        Assert.Equal(4 * 900m + 8 * 4200m, s.OptimumMaliyet);   // 37.200 TL
        Assert.Equal(13_200m, s.Tasarruf);
    }

    [Fact]
    public void Onarim_yenilemeden_pahaliysa_onerilmez()
    {
        var s = CapacityAnalysis.Hesapla(60, 2, 18, 4200m, arizaliCihaz: 4, onarimMaliyeti: 5000m);
        Assert.Equal(0, s.OnarilacakAdet);
        Assert.Equal(s.TahminiMaliyet, s.OptimumMaliyet);
    }

    [Fact]
    public void Yatirim_plani_acik_orani_yuksek_olani_once_fonlar_ve_sigmayani_atlar()
    {
        var kalemler = new[]
        {
            new YatirimPlani.Kalem(1, "A", Eksik: 2, Gereken: 10, EtkilenenOgrenci: 20, Maliyet: 10_000),   // %20
            new YatirimPlani.Kalem(2, "B", Eksik: 6, Gereken: 10, EtkilenenOgrenci: 40, Maliyet: 90_000),   // %60 ama pahalı
            new YatirimPlani.Kalem(3, "C", Eksik: 5, Gereken: 10, EtkilenenOgrenci: 30, Maliyet: 30_000),   // %50
        };
        var plan = YatirimPlani.Olustur(kalemler, butce: 50_000);
        Assert.Equal(["B", "C", "A"], plan.Select(p => p.Kalem.Ad));          // açık oranına göre sıra
        Assert.False(plan[0].Fonlanir);                                       // B bütçeye sığmaz → atlanır
        Assert.True(plan[1].Fonlanir && plan[2].Fonlanir);                    // C ve A fonlanır
        Assert.Equal(10_000, plan[2].KalanButce);
    }
}

/// <summary>CSV içe aktarma okuyucusu ve Türkçe karşılaştırma yardımcısı.</summary>
public class CsvVeMetinTestleri
{
    [Fact]
    public void Turkce_excel_1254_kodlamasi_ve_noktali_virgul_okunur()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bayt = Encoding.GetEncoding(1254).GetBytes("BolumKodu;Laboratuvar\r\nBM;\"Gömülü; Sistemler \"\"IoT\"\"\"\r\n\r\n");
        var satirlar = CsvOkuyucu.Oku(CsvOkuyucu.Coz(bayt));
        Assert.Equal(2, satirlar.Count);
        Assert.Equal("Gömülü; Sistemler \"IoT\"", satirlar[1][1]);
    }

    [Fact]
    public void Utf8_bomlu_ve_virgullu_dosya_okunur()
    {
        var bayt = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("AdSoyad,Eposta\nŞule Işık,sule@x.edu.tr")).ToArray();
        var satirlar = CsvOkuyucu.Oku(CsvOkuyucu.Coz(bayt));
        Assert.Equal("AdSoyad", satirlar[0][0]);
        Assert.Equal("Şule Işık", satirlar[1][0]);
    }

    [Theory]
    [InlineData("4.200,50", 4200.50)]
    [InlineData("4200.50", 4200.50)]
    [InlineData("4.200", 4200)]
    [InlineData("1.250.000", 1250000)]
    [InlineData("900", 900)]
    [InlineData("12.345,00 ₺", 12345)]
    public void Turkce_ve_noktali_tutarlar_dogru_okunur(string metin, double beklenen)
    {
        Assert.True(CsvOkuyucu.TutarOku(metin, out var d));
        Assert.Equal((decimal)beklenen, d);
    }

    [Theory]
    [InlineData("AMFI-1", "Amfi-1")]
    [InlineData("amfı-1", "AMFİ-1")]
    [InlineData("2026-2027 güz", "2026-2027 Güz")]
    public void Turkce_buyuk_kucuk_harf_farki_esit_sayilir(string a, string b) => Assert.True(Metin.Esit(a, b));

    [Fact]
    public void Aramada_turkce_karakter_aranmasi_gerekmez() => Assert.True(Metin.Icerir("Doç. Dr. Elif Şahin", "sahin"));
}

/// <summary>İncelemede bulunan iş kuralı ve güvenlik hatalarının düzeltildiğini doğrulayan API testleri.</summary>
public class DuzeltmeApiTestleri(TestSunucusu sunucu) : IClassFixture<TestSunucusu>
{
    private static MultipartFormDataContent Dosya(string ad, string icerik = "%PDF-1.4 test", string tur = "application/pdf", string alan = "file")
    {
        var c = new ByteArrayContent(Encoding.UTF8.GetBytes(icerik));
        c.Headers.ContentType = new MediaTypeHeaderValue(tur);
        return new MultipartFormDataContent { { c, alan, ad } };
    }

    private async Task<HttpClient> YeniKullaniciIleGiris(string email, string rol = "OgretimUyesi", int? bolum = 1, string sifre = "IlkSifre2026x")
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        (await dekan.PostAsJsonAsync("/api/users", new { fullName = "Test Kişi", title = "Dr.", email, role = rol, departmentId = bolum, isActive = true, sifre })).EnsureSuccessStatusCode();
        var c = sunucu.CreateClient();
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        (await c.PostAsJsonAsync("/api/auth/login", new { email, sifre })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Suresi_gecmis_belgeye_revizyon_istenince_duzeltme_icin_sure_taninir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var hoca = await sunucu.GirisYap("burak.arslan@demo.edu.tr");
        // Burak'ın süresi geçmiş ama zamanında yüklediği görev (demo: Laboratuvar envanteri, YUKLENDI)
        var benim = await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my");
        var gorev = benim.EnumerateArray().First(a => a.GetProperty("durum").GetProperty("kod").GetString() == "YUKLENDI" && !a.GetProperty("durum").GetProperty("yuklemeAcik").GetBoolean());
        var id = gorev.GetProperty("id").GetInt32();

        (await dekan.PostAsJsonAsync($"/api/documents/assignments/{id}/review", new { karar = "revizyon", not = "Tutanak imzasız" })).EnsureSuccessStatusCode();

        benim = await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my");
        var sonra = benim.EnumerateArray().First(a => a.GetProperty("id").GetInt32() == id).GetProperty("durum");
        Assert.Equal("REVIZYON", sonra.GetProperty("kod").GetString());
        Assert.True(sonra.GetProperty("yuklemeAcik").GetBoolean());
        (await hoca.PostAsync($"/api/documents/assignments/{id}/upload", Dosya("duzeltilmis.pdf"))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Sure_uzatma_asil_son_tarihi_kisaltamaz()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var hoca = await sunucu.GirisYap("zeynep.koc@demo.edu.tr");
        var gorev = (await hoca.GetFromJsonAsync<JsonElement>("/api/documents/my")).EnumerateArray()
            .First(a => a.GetProperty("durum").GetProperty("kod").GetString() == "ACIK");
        var asil = gorev.GetProperty("originalDueDate").GetDateTime();
        var r = await dekan.PostAsJsonAsync($"/api/documents/assignments/{gorev.GetProperty("id").GetInt32()}/extend",
            new { yeniSonTarih = DateTime.UtcNow.AddDays(1) < asil ? DateTime.UtcNow.AddDays(1) : asil.AddMinutes(-1) });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Bolum_baskani_kendi_belgesini_onaylayamaz_ve_kendine_sure_uzatamaz()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var bb = await sunucu.GirisYap("bb.bilgisayar@demo.edu.tr");
        var bbId = (await bb.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetInt32();
        var olustur = await dekan.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "BB öz değerlendirme", criterionNo = 9, startDate = DateTime.UtcNow.AddMinutes(-1), dueDate = DateTime.UtcNow.AddDays(10), assigneeIds = new[] { bbId }
        });
        olustur.EnsureSuccessStatusCode();
        var gorev = (await bb.GetFromJsonAsync<JsonElement>("/api/documents/my")).EnumerateArray().First(a => a.GetProperty("title").GetString() == "BB öz değerlendirme");
        var id = gorev.GetProperty("id").GetInt32();
        (await bb.PostAsync($"/api/documents/assignments/{id}/upload", Dosya("oz.pdf"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await bb.PostAsJsonAsync($"/api/documents/assignments/{id}/review", new { karar = "onayla" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bb.PostAsJsonAsync($"/api/documents/assignments/{id}/extend", new { yeniSonTarih = DateTime.UtcNow.AddDays(30) })).StatusCode);
        (await dekan.PostAsJsonAsync($"/api/documents/assignments/{id}/review", new { karar = "onayla" })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Belge_talebi_atanan_kisiye_bildirim_olarak_ulasir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var hoca = await sunucu.GirisYap("mustafa.ozturk@demo.edu.tr");
        var hocaId = (await hoca.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetInt32();
        (await dekan.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Bildirim testi talebi", criterionNo = 1, dueDate = DateTime.UtcNow.AddDays(10), assigneeIds = new[] { hocaId }
        })).EnsureSuccessStatusCode();

        var b = await hoca.GetFromJsonAsync<JsonElement>("/api/notifications");
        Assert.True(b.GetProperty("okunmamis").GetInt32() >= 1);
        Assert.Contains(b.GetProperty("bildirimler").EnumerateArray(), n => n.GetProperty("message").GetString()!.Contains("Bildirim testi talebi"));
        (await hoca.PostAsync("/api/notifications/read-all", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await hoca.GetFromJsonAsync<JsonElement>("/api/notifications")).GetProperty("okunmamis").GetInt32());
    }

    [Fact]
    public async Task Gecersiz_kisi_secilince_talep_sessizce_bos_kalmaz_hata_doner()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var r = await dekan.PostAsJsonAsync("/api/documents/requests", new
        {
            title = "Geçersiz kişi", criterionNo = 1, dueDate = DateTime.UtcNow.AddDays(10), assigneeIds = new[] { 999999 }
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("bulunamadı", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mesaj").GetString());
    }

    [Fact]
    public async Task Bes_hatali_denemeden_sonra_hesap_kilitlenir()
    {
        await YeniKullaniciIleGiris("kilit.test@demo.edu.tr");
        var c = sunucu.CreateClient();
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        for (int i = 0; i < AuthEndpointsKilitEsigi; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", new { email = "kilit.test@demo.edu.tr", sifre = "yanlis-sifre-1" })).StatusCode);
        // Doğru şifre de kilit süresince reddedilir
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email = "kilit.test@demo.edu.tr", sifre = "IlkSifre2026x" });
        Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode);
    }

    private const int AuthEndpointsKilitEsigi = Endpoints.AuthEndpoints.KilitEsigi;

    [Fact]
    public async Task Gecici_sifreyle_giren_kullanici_sifresini_degistirmeden_islem_yapamaz()
    {
        var c = await YeniKullaniciIleGiris("gecici.sifre@demo.edu.tr");
        var r = await c.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.True((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sifreDegistir").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/me")).StatusCode);

        (await c.PostAsJsonAsync("/api/auth/change-password", new { mevcutSifre = "IlkSifre2026x", yeniSifre = "YeniGuvenli2026" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Sifre_degisince_diger_cihazdaki_oturum_sonlanir()
    {
        var cihaz1 = await YeniKullaniciIleGiris("iki.cihaz@demo.edu.tr");
        (await cihaz1.PostAsJsonAsync("/api/auth/change-password", new { mevcutSifre = "IlkSifre2026x", yeniSifre = "IkinciSifre2026" })).EnsureSuccessStatusCode();
        var cihaz2 = sunucu.CreateClient();
        cihaz2.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        (await cihaz2.PostAsJsonAsync("/api/auth/login", new { email = "iki.cihaz@demo.edu.tr", sifre = "IkinciSifre2026" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await cihaz2.GetAsync("/api/dashboard")).StatusCode);

        // Cihaz 1'de şifre tekrar değişir → cihaz 2'nin oturumu geçersiz olur, cihaz 1 devam eder
        (await cihaz1.PostAsJsonAsync("/api/auth/change-password", new { mevcutSifre = "IkinciSifre2026", yeniSifre = "UcuncuSifre2026" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await cihaz2.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cihaz1.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Kaydi_olmayan_kullanici_silinir_kaydi_olan_silinemez()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var yeni = await (await dekan.PostAsJsonAsync("/api/users", new { fullName = "Silinecek Hesap", email = "silinecek@demo.edu.tr", role = "OgretimUyesi", departmentId = 1, sifre = "SilinecekHesap1" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var r1 = await dekan.DeleteAsync($"/api/users/{yeni.GetProperty("id").GetInt32()}");
        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);

        // Belge görevi ve yüklemesi olan demo öğretim üyesi silinemez (MÜDEK kanıt geçmişi korunur)
        var elifId = (await dekan.GetFromJsonAsync<JsonElement>("/api/users")).EnumerateArray()
            .First(u => u.GetProperty("email").GetString() == "elif.sahin@demo.edu.tr").GetProperty("id").GetInt32();
        var r2 = await dekan.DeleteAsync($"/api/users/{elifId}");
        Assert.Equal(HttpStatusCode.Conflict, r2.StatusCode);

        // Dekan kendini silemez, öğretim üyesi kimseyi silemez
        var dekanId = (await dekan.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.BadRequest, (await dekan.DeleteAsync($"/api/users/{dekanId}")).StatusCode);
        var hoca = await sunucu.GirisYap("burak.arslan@demo.edu.tr");
        Assert.Equal(HttpStatusCode.Forbidden, (await hoca.DeleteAsync($"/api/users/{elifId}")).StatusCode);
    }

    [Fact]
    public async Task Kolay_tahmin_edilen_sifre_reddedilir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var r = await dekan.PostAsJsonAsync("/api/users", new { fullName = "X", email = "kolay@demo.edu.tr", role = "OgretimUyesi", departmentId = 1, sifre = "12345678" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Bolum_baskani_yalnizca_kendi_bolumunun_odenegini_gorur()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        (await dekan.PostAsJsonAsync("/api/budget/allocations", new { fiscalYear = DateTime.UtcNow.Year, departmentId = 2, category = "Sarf Malzeme", amount = 1000m })).EnsureSuccessStatusCode();
        var bb = await sunucu.GirisYap("bb.bilgisayar@demo.edu.tr");
        var liste = await bb.GetFromJsonAsync<JsonElement>("/api/budget/allocations");
        Assert.All(liste.EnumerateArray(), a => Assert.Equal(1, a.GetProperty("departmentId").GetInt32()));
    }

    [Fact]
    public async Task Gider_onaylanmamis_talebe_baglanamaz()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var bekleyen = (await dekan.GetFromJsonAsync<JsonElement>("/api/needs")).EnumerateArray().First(n => n.GetProperty("status").GetString() == "Bekliyor");
        var form = new MultipartFormDataContent
        {
            { new StringContent("Test gider"), "title" }, { new StringContent("Sarf Malzeme"), "category" },
            { new StringContent("100"), "amount" }, { new StringContent("2026-11-20"), "expenseDate" },
            { new StringContent(bekleyen.GetProperty("id").GetInt32().ToString()), "needRequestId" }
        };
        var r = await dekan.PostAsync("/api/expenses", form);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Envanter_csv_once_onizlenir_hatali_satir_varsa_hicbiri_eklenmez()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var csv = "BolumKodu;Laboratuvar;Cihaz;Kategori;AktifAdet;ArizaliAdet;BirimYenilemeMaliyeti;BirimOnarimMaliyeti;FakulteOrtak\n" +
                  "BM;Robotik Lab;Robot Kol;Donanım/Teçhizat;5;1;125.000,00;8.000;Hayır\n" +
                  "XX;Bilinmeyen;Cihaz;;1;0;100;;\n";
        var once = await (await dekan.PostAsync("/api/import/inventory?kaydet=true", Dosya("envanter.csv", csv, "text/csv"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(once.GetProperty("kaydedildi").GetBoolean());
        Assert.Equal(3, once.GetProperty("hatalar")[0].GetProperty("satir").GetInt32());

        var dogru = csv[..csv.LastIndexOf("XX", StringComparison.Ordinal)];
        var onizleme = await (await dekan.PostAsync("/api/import/inventory?kaydet=false", Dosya("envanter.csv", dogru, "text/csv"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, onizleme.GetProperty("gecerli").GetInt32());
        Assert.False(onizleme.GetProperty("kaydedildi").GetBoolean());

        var kayit = await (await dekan.PostAsync("/api/import/inventory?kaydet=true", Dosya("envanter.csv", dogru, "text/csv"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(kayit.GetProperty("kaydedildi").GetBoolean());
        var envanter = await dekan.GetFromJsonAsync<JsonElement>("/api/inventory");
        var robot = envanter.EnumerateArray().First(x => x.GetProperty("itemName").GetString() == "Robot Kol");
        Assert.Equal(125_000m, robot.GetProperty("unitReplacementCost").GetDecimal());
        Assert.Equal(8_000m, robot.GetProperty("unitRepairCost").GetDecimal());
    }

    [Fact]
    public async Task Kullanici_csv_ile_toplu_eklenir_ve_ilk_giriste_sifre_degistirmesi_istenir()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var csv = "AdSoyad;Unvan;Eposta;Rol;BolumKodu\nAli Veli;Dr. Öğr. Üyesi;ali.veli@demo.edu.tr;Öğretim Üyesi;BM\n";
        var form = Dosya("kullanici.csv", csv, "text/csv");
        form.Add(new StringContent("TopluSifre2026"), "geciciSifre");
        var r = await (await dekan.PostAsync("/api/import/users?kaydet=true", form)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.GetProperty("kaydedildi").GetBoolean());

        var c = sunucu.CreateClient();
        c.DefaultRequestHeaders.Add("X-Requested-With", "MudekApp");
        var giris = await (await c.PostAsJsonAsync("/api/auth/login", new { email = "ali.veli@demo.edu.tr", sifre = "TopluSifre2026" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(giris.GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task Yatirim_plani_ve_onarim_onerisi_doner()
    {
        var dekan = await sunucu.GirisYap("dekan@demo.edu.tr");
        var kap = await dekan.GetFromJsonAsync<JsonElement>("/api/capacity");
        var bm304 = kap.EnumerateArray().First(x => x.GetProperty("dersKodu").GetString() == "BM-304");
        Assert.Equal(4, bm304.GetProperty("onarilacakAdet").GetInt32());
        Assert.Equal(37_200m, bm304.GetProperty("optimumMaliyet").GetDecimal());

        var plan = await dekan.GetFromJsonAsync<JsonElement>("/api/capacity/plan");
        Assert.True(plan.GetProperty("kalemler").GetArrayLength() > 0);
        Assert.Equal(1, plan.GetProperty("kalemler")[0].GetProperty("sira").GetInt32());
    }
}

/// <summary>Eski sürümle oluşturulmuş bir veritabanının veri kaybı olmadan yeni şemaya yükseltilmesi.</summary>
public class SemaGuncellemeTestleri
{
    [Fact]
    public async Task Eski_veritabani_yeni_sutun_ve_tablolari_alir()
    {
        var klasor = Path.Combine(Path.GetTempPath(), "mudek-sema-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(klasor);
        var baglanti = $"Data Source={Path.Combine(klasor, "eski.db")};Pooling=False";
        try
        {
            // 1) Güncel şemayla oluştur, ardından 1.0 sürümüne geri götür (yeni alanları kaldır)
            var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(baglanti).Options;
            await using (var db = new AppDbContext(opt))
            {
                await db.Database.EnsureCreatedAsync();
                await db.Database.ExecuteSqlRawAsync("DROP TABLE Notifications");
                await db.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS IX_DocumentFiles_AssignmentId_Version");
                foreach (var (tablo, sutun) in new[] { ("LabInventories", "UnitRepairCost"), ("CourseRequirements", "SectionCount"),
                             ("Users", "SecurityStamp"), ("Users", "FailedLoginCount"), ("Users", "LockoutEnd"), ("DocumentRequests", "StartDate") })
                    await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {tablo} DROP COLUMN {sutun}");
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Departments (Name, Code, StudentQuota) VALUES ('Eski Bölüm', 'ESK', 50)");
            }

            // 2) Uygulamanın başlangıç güncellemesini çalıştır
            var servisler = new ServiceCollection()
                .AddLogging()
                .AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build())
                .AddSingleton<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>(new SahteOrtam(klasor))
                .AddSingleton<FileStorage>()
                .AddDbContext<AppDbContext>(o => o.UseSqlite(baglanti))
                .BuildServiceProvider();
            await SeedData.InitializeAsync(servisler);

            // 3) Eski veri duruyor, yeni alanlar EF üzerinden kullanılabiliyor
            await using var kontrol = new AppDbContext(opt);
            Assert.True(await kontrol.Departments.AnyAsync(d => d.Code == "ESK"));
            _ = await kontrol.Notifications.CountAsync();
            _ = await kontrol.LabInventories.Select(x => x.UnitRepairCost).ToListAsync();
            _ = await kontrol.Users.Select(x => new { x.SecurityStamp, x.LockoutEnd }).ToListAsync();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(klasor, true); } catch { }
        }
    }

    private sealed class SahteOrtam(string kok) : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = kok;
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ApplicationName { get; set; } = "Test";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ContentRootPath { get; set; } = kok;
        public string EnvironmentName { get; set; } = "Testing";
    }
}
