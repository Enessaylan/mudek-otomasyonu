using MudekOtomasyonu.Models;

namespace MudekOtomasyonu.Services;

/// <summary>
/// MÜDEK kanıt belgesi yükleme kuralları ve renk kodları.
///
/// Her belge talebinin bir yükleme penceresi vardır: [Açılış tarihi, Son tarih].
///
/// Belge henüz yüklenmemişse (zaman ilerledikçe renk değişir):
///   GRİ     = PLANLANDI    : Yükleme penceresi henüz açılmadı (yükleme kilitli).
///   MAVİ    = ACIK         : Pencere açık, son tarihe yaklaşma eşiğinden fazla süre var.
///   SARI    = YAKLASIYOR   : Pencere açık, son tarihe "yaklaşma eşiği" (varsayılan 7 gün) veya daha az kaldı.
///   KIRMIZI = GECIKTI      : Son tarih geçti, belge yüklenmedi (yükleme kilitli; yalnızca yönetim süre uzatabilir).
///
/// Belge yüklendiyse:
///   YEŞİL   = YUKLENDI     : Asıl son tarihten önce yüklendi, yönetim incelemesi bekleniyor.
///   TURKUAZ = ONAYLANDI    : Yönetim onayladı, kanıt kesinleşti (değiştirilemez).
///   TURUNCU = GEC_YUKLENDI : Asıl son tarihten sonra (kişiye özel süre uzatımıyla) yüklendi.
///   MOR     = REVIZYON     : Yönetim düzeltme istedi; son tarihe kadar yeni sürüm yüklenebilir.
/// </summary>
public static class DocumentStatusService
{
    /// <summary>Son tarihe kaç gün kala "yaklaşıyor" uyarısı verileceği. Program.cs içinde yapılandırmadan okunur (Belge:YaklasmaGunu).</summary>
    public static TimeSpan YaklasmaEsigi { get; set; } = TimeSpan.FromDays(7);

    /// <summary>MÜDEK kuralı: öğretim üyesine tanınacak en kısa yükleme penceresi.</summary>
    public static readonly TimeSpan EnKisaPencere = TimeSpan.FromDays(3);

    public const string Planlandi = "PLANLANDI";
    public const string Acik = "ACIK";
    public const string Yaklasiyor = "YAKLASIYOR";
    public const string Gecikti = "GECIKTI";
    public const string Yuklendi = "YUKLENDI";
    public const string GecYuklendi = "GEC_YUKLENDI";
    public const string Onaylandi = "ONAYLANDI";
    public const string Revizyon = "REVIZYON";
    public const string Tamamlandi = "TAMAMLANDI";

    public record Sonuc(string Kod, string Renk, string Etiket, bool YuklemeAcik);

    /// <summary>Yükleme penceresinin (zamana bağlı) durumu: belge yüklenip yüklenmediğinden bağımsızdır.</summary>
    public static Sonuc PencereDurumu(DateTime acilisUtc, DateTime sonTarihUtc, DateTime simdiUtc)
    {
        if (simdiUtc < acilisUtc) return new Sonuc(Planlandi, "gri", "Yükleme Henüz Açılmadı", false);
        if (simdiUtc > sonTarihUtc) return new Sonuc(Gecikti, "kirmizi", "Süre Doldu", false);
        return sonTarihUtc - simdiUtc <= YaklasmaEsigi
            ? new Sonuc(Yaklasiyor, "sari", "Son Tarih Yaklaşıyor", true)
            : new Sonuc(Acik, "mavi", "Yükleme Açık", true);
    }

    public static Sonuc Hesapla(DateTime acilisUtc, DateTime sonTarihUtc, DateTime asilSonTarihUtc, DateTime? sonYuklemeUtc,
        DateTime? ilkYuklemeUtc, ReviewStatus inceleme, DateTime simdiUtc)
    {
        var pencere = PencereDurumu(acilisUtc, sonTarihUtc, simdiUtc);

        if (inceleme == ReviewStatus.Onaylandi && sonYuklemeUtc.HasValue)
            return new Sonuc(Onaylandi, "turkuaz", "Onaylandı", false);

        if (inceleme == ReviewStatus.RevizyonIstendi)
            return pencere.YuklemeAcik
                ? new Sonuc(Revizyon, "mor", "Revizyon İstendi", true)
                : new Sonuc(Gecikti, "kirmizi", "Süre Doldu (Revizyon yapılmadı)", false);

        if (sonYuklemeUtc.HasValue)
        {
            // Teslim zamanı olarak ilk yükleme dikkate alınır ve asıl son tarihle kıyaslanır
            // (süre uzatımıyla yapılan teslim "geç yüklendi" olarak işaretlenir). Süre içinde güncelleme yapılabilir.
            var teslim = ilkYuklemeUtc ?? sonYuklemeUtc.Value;
            return teslim <= asilSonTarihUtc
                ? new Sonuc(Yuklendi, "yesil", "Yüklendi", pencere.YuklemeAcik)
                : new Sonuc(GecYuklendi, "turuncu", "Geç Yüklendi", pencere.YuklemeAcik);
        }

        return pencere;
    }

    public static Sonuc Hesapla(DocumentAssignment a, DateTime simdiUtc)
    {
        var dosyalar = a.Files;
        DateTime? son = dosyalar.Count == 0 ? null : dosyalar.Max(f => f.UploadedAt);
        DateTime? ilk = dosyalar.Count == 0 ? null : dosyalar.Min(f => f.UploadedAt);
        var r = a.DocumentRequest;
        return Hesapla(r?.StartDate ?? DateTime.MinValue, a.EffectiveDueDate, r?.DueDate ?? a.EffectiveDueDate, son, ilk, a.ReviewStatus, simdiUtc);
    }

    /// <summary>
    /// İstatistiklere (teslim oranı, geciken, kapsam) dahil edilir mi? Hesabı pasif edilmiş ve hiç belge
    /// yüklememiş kişinin görevi talebi sonsuza kadar "eksik" göstermesin diye sayılmaz.
    /// </summary>
    public static bool Sayilir(DocumentAssignment a) => a.Assignee is null || a.Assignee.IsActive || a.Files.Count > 0;

    /// <summary>
    /// Talebin (yönetim görünümü) takvim rengi: tüm atananlar teslim ettiyse YEŞİL "Tamamlandı",
    /// aksi halde yükleme penceresinin zamana bağlı durumu.
    /// </summary>
    public static Sonuc TalepDurumu(DocumentRequest r, IReadOnlyCollection<DocumentAssignment> atamalar, DateTime simdiUtc)
    {
        atamalar = atamalar.Where(Sayilir).ToList();
        if (atamalar.Count > 0)
        {
            var kodlar = atamalar.Select(a => Hesapla(a, simdiUtc).Kod).ToList();
            if (kodlar.All(k => k is Yuklendi or GecYuklendi or Onaylandi))
                return new Sonuc(Tamamlandi, "yesil", "Tüm Belgeler Teslim Edildi", false);
            if (simdiUtc > r.DueDate && kodlar.Any(k => k is Gecikti))
                return new Sonuc(Gecikti, "kirmizi", "Süre Doldu (Eksik Teslim)", false);
            if (simdiUtc > r.DueDate)
                // Asıl süre geçti ama eksikler süre uzatımıyla hâlâ yükleyebiliyor
                return new Sonuc(Yaklasiyor, "sari", "Süre Uzatımı Devam Ediyor", true);
        }
        return PencereDurumu(r.StartDate, r.DueDate, simdiUtc);
    }
}
