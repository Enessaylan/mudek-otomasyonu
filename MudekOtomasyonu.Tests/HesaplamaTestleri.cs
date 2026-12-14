using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Tests;

/// <summary>Ölçüt 7 kapasite analizi algoritması birim testleri.</summary>
public class KapasiteAnaliziTestleri
{
    [Fact]
    public void Rapordaki_ornek_Mikrodenetleyiciler_dersi_dogru_hesaplanir()
    {
        // 60 öğrenci, 2 öğrenci/cihaz, 18 aktif cihaz, 4.200 TL birim maliyet
        var s = CapacityAnalysis.Hesapla(60, 2, 18, 4200m);
        Assert.Equal(30, s.Gereken);
        Assert.Equal(12, s.Eksik);
        Assert.Equal(50_400m, s.TahminiMaliyet);
        Assert.False(s.Yeterli);
        Assert.Equal(3.33, s.OgrenciCihazOrani);
    }

    [Theory]
    [InlineData(45, 4, 12)]   // ⌈45/4⌉ = 12 (yukarı yuvarlama)
    [InlineData(40, 8, 5)]
    [InlineData(1, 2, 1)]
    [InlineData(0, 2, 0)]
    public void Gereken_cihaz_yukari_yuvarlanir(int ogrenci, int grup, int beklenen) =>
        Assert.Equal(beklenen, CapacityAnalysis.Hesapla(ogrenci, grup, 0, 0).Gereken);

    [Fact]
    public void Yeterli_cihaz_varsa_eksik_ve_maliyet_sifirdir()
    {
        var s = CapacityAnalysis.Hesapla(58, 2, 30, 45000m);
        Assert.Equal(0, s.Eksik);
        Assert.Equal(0m, s.TahminiMaliyet);
        Assert.True(s.Yeterli);
    }

    [Fact]
    public void Aktif_cihaz_yoksa_oran_tanimsizdir() =>
        Assert.Null(CapacityAnalysis.Hesapla(10, 2, 0, 100).OgrenciCihazOrani);

    [Fact]
    public void Gecersiz_grup_buyuklugu_reddedilir() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CapacityAnalysis.Hesapla(10, 0, 5, 100));
}

/// <summary>Belge durum / buton rengi kuralları birim testleri.</summary>
public class BelgeDurumuTestleri
{
    private static readonly DateTime Simdi = new(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);

    private static DocumentStatusService.Sonuc H(DateTime son, DateTime? ilkYukleme = null, ReviewStatus r = ReviewStatus.Incelenmedi, DateTime? asil = null) =>
        DocumentStatusService.Hesapla(Simdi.AddDays(-30), son, asil ?? son, ilkYukleme, ilkYukleme, r, Simdi);

    [Fact]
    public void Suresi_olan_yuklenmemis_belge_mavi_ve_yukleme_acik()
    {
        var d = H(Simdi.AddDays(10));
        Assert.Equal(("ACIK", "mavi", true), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Son_yedi_gun_sari_uyari_verir()
    {
        var d = H(Simdi.AddDays(2));
        Assert.Equal(("YAKLASIYOR", "sari", true), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Suresi_dolan_yuklenmemis_belge_kirmizi_ve_kilitli()
    {
        var d = H(Simdi.AddMinutes(-1));
        Assert.Equal(("GECIKTI", "kirmizi", false), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Zamaninda_yuklenen_belge_yesil_ve_sure_bitene_kadar_guncellenebilir()
    {
        var d = H(Simdi.AddDays(5), Simdi.AddDays(-1));
        Assert.Equal(("YUKLENDI", "yesil", true), (d.Kod, d.Renk, d.YuklemeAcik));

        var bitti = H(Simdi.AddDays(-1), Simdi.AddDays(-2));
        Assert.Equal(("YUKLENDI", "yesil", false), (bitti.Kod, bitti.Renk, bitti.YuklemeAcik));
    }

    [Fact]
    public void Sure_uzatimiyla_yuklenen_belge_turuncu_gec_yuklendi()
    {
        var asil = Simdi.AddDays(-5);
        var uzatilmis = Simdi.AddDays(3);
        var d = H(uzatilmis, Simdi.AddDays(-1), asil: asil);
        Assert.Equal(("GEC_YUKLENDI", "turuncu", true), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Onaylanan_belge_yesil_ve_degistirilemez()
    {
        var d = H(Simdi.AddDays(5), Simdi.AddDays(-1), ReviewStatus.Onaylandi);
        Assert.Equal(("ONAYLANDI", "turkuaz", false), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Acilis_tarihinden_once_gri_ve_yukleme_kilitli()
    {
        var d = DocumentStatusService.Hesapla(Simdi.AddDays(2), Simdi.AddDays(20), Simdi.AddDays(20), null, null, ReviewStatus.Incelenmedi, Simdi);
        Assert.Equal(("PLANLANDI", "gri", false), (d.Kod, d.Renk, d.YuklemeAcik));
    }

    [Fact]
    public void Zaman_ilerledikce_renk_gri_mavi_sari_kirmizi_sirasiyla_degisir()
    {
        var acilis = Simdi;
        var son = Simdi.AddDays(20);
        string Renk(DateTime an) => DocumentStatusService.PencereDurumu(acilis, son, an).Renk;
        Assert.Equal("gri", Renk(acilis.AddDays(-1)));
        Assert.Equal("mavi", Renk(acilis.AddDays(1)));
        Assert.Equal("sari", Renk(son.AddDays(-7)));
        Assert.Equal("sari", Renk(son.AddMinutes(-1)));
        Assert.Equal("kirmizi", Renk(son.AddMinutes(1)));
    }

    [Fact]
    public void Tum_atananlar_teslim_edince_talep_yesil_tamamlandi()
    {
        var talep = new DocumentRequest { StartDate = Simdi.AddDays(-10), DueDate = Simdi.AddDays(5) };
        DocumentAssignment Atama(bool yuklendi)
        {
            var a = new DocumentAssignment { DocumentRequest = talep };
            if (yuklendi) a.Files.Add(new DocumentFile { UploadedAt = Simdi.AddDays(-1) });
            return a;
        }
        Assert.Equal("TAMAMLANDI", DocumentStatusService.TalepDurumu(talep, [Atama(true), Atama(true)], Simdi).Kod);
        Assert.Equal("sari", DocumentStatusService.TalepDurumu(talep, [Atama(true), Atama(false)], Simdi).Renk);
    }

    [Fact]
    public void Revizyon_istenen_belge_mor_ve_sure_dolunca_kirmizi()
    {
        var acik = H(Simdi.AddDays(5), Simdi.AddDays(-1), ReviewStatus.RevizyonIstendi);
        Assert.Equal(("REVIZYON", "mor", true), (acik.Kod, acik.Renk, acik.YuklemeAcik));

        var kapali = H(Simdi.AddDays(-1), Simdi.AddDays(-2), ReviewStatus.RevizyonIstendi);
        Assert.Equal(("GECIKTI", "kirmizi", false), (kapali.Kod, kapali.Renk, kapali.YuklemeAcik));
    }
}
