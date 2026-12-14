using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;

namespace MudekOtomasyonu.Services;

/// <summary>
/// Uygulama içi bildirimler ve e-posta. İş akışındaki olaylarda ilgili kişilere bildirim üretir.
/// Aynı anahtarlı (Key) bildirim aynı kişiye yalnızca bir kez gönderilir.
/// Çağıran taraf SaveChanges ile birlikte kaydeder; e-postalar ancak kayıt BAŞARILI olduktan sonra kuyruğa alınır
/// (başarısız bir işlem için yanlışlıkla e-posta gitmez).
/// </summary>
public class BildirimServisi
{
    private readonly AppDbContext db;
    private readonly EpostaKuyrugu kuyruk;
    private readonly IOptionsMonitor<EpostaAyarlari> ayar;
    private readonly List<EpostaMesaji> bekleyenEpostalar = [];

    public BildirimServisi(AppDbContext db, EpostaKuyrugu kuyruk, IOptionsMonitor<EpostaAyarlari> ayar)
    {
        this.db = db; this.kuyruk = kuyruk; this.ayar = ayar;
        db.SavedChanges += (_, _) =>
        {
            foreach (var m in bekleyenEpostalar) kuyruk.Ekle(m);
            bekleyenEpostalar.Clear();
        };
        db.SaveChangesFailed += (_, _) => bekleyenEpostalar.Clear();
    }

    public void Gonder(int kullaniciId, string baslik, string mesaj, string? sayfa = null, string? anahtar = null)
    {
        if (anahtar != null)
        {
            bool varMi = db.Notifications.Local.Any(n => n.UserId == kullaniciId && n.Key == anahtar)
                         || db.Notifications.Any(n => n.UserId == kullaniciId && n.Key == anahtar);
            if (varMi) return;
        }
        db.Notifications.Add(new Notification
        {
            UserId = kullaniciId,
            Title = Kisalt(baslik, 200),
            Message = Kisalt(mesaj, 1000),
            Link = sayfa,
            Key = anahtar
        });

        if (ayar.CurrentValue.Hazir)
        {
            var u = db.Users.Find(kullaniciId);
            if (u is { IsActive: true } && !string.IsNullOrWhiteSpace(u.Email))
                bekleyenEpostalar.Add(new EpostaMesaji(u.Email, u.DisplayName, $"MÜDEK Otomasyonu: {Kisalt(baslik, 150)}", baslik, mesaj, sayfa));
        }
    }

    public void Gonder(IEnumerable<int> kullanicilar, string baslik, string mesaj, string? sayfa = null, string? anahtar = null)
    {
        foreach (var id in kullanicilar.Distinct()) Gonder(id, baslik, mesaj, sayfa, anahtar);
    }

    /// <summary>Bir bölümün bölüm başkanlarının kimlikleri.</summary>
    public Task<List<int>> BolumBaskanlari(int bolumId) =>
        db.Users.Where(u => u.IsActive && u.Role == Roller.BolumBaskani && u.DepartmentId == bolumId).Select(u => u.Id).ToListAsync();

    /// <summary>Rektör ve dekanların kimlikleri.</summary>
    public Task<List<int>> Yonetim() =>
        db.Users.Where(u => u.IsActive && (u.Role == Roller.Dekan || u.Role == Roller.Rektor)).Select(u => u.Id).ToListAsync();

    /// <summary>
    /// Kullanıcının yükleme penceresi açık, belgesi yüklenmemiş ve son tarihi yaklaşan görevleri için
    /// (her görev için bir kez) hatırlatma üretir. Bildirimler listelenirken çağrılır.
    /// </summary>
    public async Task YaklasanSonTarihleriKontrolEt(int kullaniciId)
    {
        var simdi = DateTime.UtcNow;
        var esik = simdi + DocumentStatusService.YaklasmaEsigi;
        var adaylar = await db.DocumentAssignments
            .Include(a => a.DocumentRequest).Include(a => a.Files)
            .Where(a => a.AssigneeId == kullaniciId && a.Files.Count == 0
                        && a.DocumentRequest!.StartDate <= simdi
                        && (a.ExtendedDueDate ?? a.DocumentRequest.DueDate) >= simdi
                        && (a.ExtendedDueDate ?? a.DocumentRequest.DueDate) <= esik)
            .AsSplitQuery().ToListAsync();
        bool degisti = false;
        foreach (var a in adaylar)
        {
            var anahtar = $"yaklasiyor:{a.Id}:{a.EffectiveDueDate:yyyyMMddHHmm}";
            int once = db.ChangeTracker.Entries<Notification>().Count(e => e.State == EntityState.Added);
            Gonder(kullaniciId, "Belge son tarihi yaklaşıyor",
                $"\"{a.DocumentRequest!.Title}\" için son yükleme tarihi: {Endpoints.DocumentEndpoints.TrSaat(a.EffectiveDueDate)}.",
                "belgelerim", anahtar);
            degisti |= db.ChangeTracker.Entries<Notification>().Count(e => e.State == EntityState.Added) > once;
        }
        if (degisti) await db.SaveChangesAsync();
    }

    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
