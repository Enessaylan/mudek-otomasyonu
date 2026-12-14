namespace MudekOtomasyonu.Services;

/// <summary>
/// MÜDEK Ölçüt 7 (Altyapı) laboratuvar kapasite analizi.
///
///   S_oturum  = ⌈S / K⌉                         (K: şube / oturum sayısı, varsayılan 1)          (3.1a)
///   N_gereken = ⌈S_oturum / G⌉                                                                    (3.1)
///   N_eksik   = max(0, N_gereken − N_aktif)                                                       (3.2)
///   M         = N_eksik × C_birim               (yenileme maliyeti)                               (3.3)
///   O         = S_oturum / N_aktif              (oturum başına öğrenci / cihaz oranı)             (3.4)
///
/// Onarım–yenileme karşılaştırması (C_onarım &gt; 0 ve C_onarım &lt; C_birim ise):
///   N_onarım  = min(N_eksik, N_arızalı) ;  N_alım = N_eksik − N_onarım
///   M_opt     = N_onarım × C_onarım + N_alım × C_birim ;  Tasarruf = M − M_opt
///
/// K = 1 ve C_onarım = 0 iken sonuçlar prototipteki formüllerle birebir aynıdır.
/// </summary>
public static class CapacityAnalysis
{
    public record Sonuc(
        int Gereken, int Eksik, decimal TahminiMaliyet, double? OgrenciCihazOrani, bool Yeterli,
        int OturumOgrenci, int OnarilacakAdet, int SatinAlinacakAdet, decimal OptimumMaliyet, decimal Tasarruf);

    public static Sonuc Hesapla(int ogrenciSayisi, int grupBuyuklugu, int aktifCihaz, decimal birimMaliyet,
        int subeSayisi = 1, int arizaliCihaz = 0, decimal onarimMaliyeti = 0)
    {
        if (ogrenciSayisi < 0) throw new ArgumentOutOfRangeException(nameof(ogrenciSayisi));
        if (grupBuyuklugu <= 0) throw new ArgumentOutOfRangeException(nameof(grupBuyuklugu));
        if (aktifCihaz < 0) throw new ArgumentOutOfRangeException(nameof(aktifCihaz));
        if (subeSayisi <= 0) throw new ArgumentOutOfRangeException(nameof(subeSayisi));
        if (arizaliCihaz < 0) throw new ArgumentOutOfRangeException(nameof(arizaliCihaz));
        if (birimMaliyet < 0 || onarimMaliyeti < 0) throw new ArgumentOutOfRangeException(nameof(birimMaliyet));

        int oturumOgrenci = (int)Math.Ceiling((double)ogrenciSayisi / subeSayisi);
        int gereken = (int)Math.Ceiling((double)oturumOgrenci / grupBuyuklugu);
        int eksik = Math.Max(0, gereken - aktifCihaz);
        decimal maliyet = eksik * birimMaliyet;
        double? oran = aktifCihaz == 0 ? null : Math.Round((double)oturumOgrenci / aktifCihaz, 2);

        // Onarım yenilemeden ucuzsa önce arızalı cihazlar onarılır
        bool onarimAvantajli = onarimMaliyeti > 0 && onarimMaliyeti < birimMaliyet;
        int onarilacak = onarimAvantajli ? Math.Min(eksik, arizaliCihaz) : 0;
        int alinacak = eksik - onarilacak;
        decimal optimum = onarilacak * onarimMaliyeti + alinacak * birimMaliyet;

        return new Sonuc(gereken, eksik, maliyet, oran, eksik == 0, oturumOgrenci, onarilacak, alinacak, optimum, maliyet - optimum);
    }
}

/// <summary>
/// Bütçe kısıtı altında yatırım önceliklendirme (açgözlü yaklaşım).
/// Kalemler açık oranına (N_eksik / N_gereken) göre büyükten küçüğe sıralanır; eşitlikte etkilenen öğrenci
/// başına maliyeti düşük olan öne alınır. Kalan bütçeye sığan kalem fonlanır, sığmayan atlanır ve daha
/// küçük kalemlerle devam edilir. Böylece bütçe, açığı en kritik derslere öncelik verilerek dağıtılır.
/// </summary>
public static class YatirimPlani
{
    public record Kalem(int Anahtar, string Ad, int Eksik, int Gereken, int EtkilenenOgrenci, decimal Maliyet);
    public record Sonuc(Kalem Kalem, int Sira, double AcikOrani, bool Fonlanir, decimal KumulatifMaliyet, decimal KalanButce);

    public static List<Sonuc> Olustur(IEnumerable<Kalem> kalemler, decimal butce)
    {
        var sirali = kalemler
            .Where(k => k.Eksik > 0)
            .Select(k => (k, oran: k.Gereken == 0 ? 0 : (double)k.Eksik / k.Gereken))
            .OrderByDescending(x => x.oran)
            .ThenBy(x => x.k.EtkilenenOgrenci == 0 ? decimal.MaxValue : x.k.Maliyet / x.k.EtkilenenOgrenci)
            .ThenBy(x => x.k.Ad, StringComparer.Ordinal)
            .ToList();

        var sonuc = new List<Sonuc>();
        decimal kalan = Math.Max(0, butce), kumulatif = 0;
        int sira = 1;
        foreach (var (k, oran) in sirali)
        {
            bool sigar = k.Maliyet <= kalan;
            if (sigar) { kalan -= k.Maliyet; kumulatif += k.Maliyet; }
            sonuc.Add(new Sonuc(k, sira++, Math.Round(oran * 100, 1), sigar, kumulatif, kalan));
        }
        return sonuc;
    }
}
