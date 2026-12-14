using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>Role göre özetlenmiş gösterge paneli verisi.</summary>
public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var simdi = DateTime.UtcNow;
            var yil = simdi.Year;

            // ---- Kendi belge görevlerim (herkes) ----
            var benim = await db.DocumentAssignments.AsNoTracking()
                .Include(a => a.DocumentRequest).Include(a => a.Files)
                .Where(a => a.AssigneeId == k.Id).AsSplitQuery().ToListAsync();
            var benimDurum = benim.Select(a => new { a, d = DocumentStatusService.Hesapla(a, simdi) }).ToList();
            var yaklasanlarim = benimDurum.Where(x => x.d.YuklemeAcik && x.a.Files.Count == 0 || x.d.Kod == DocumentStatusService.Revizyon)
                .OrderBy(x => x.a.EffectiveDueDate).Take(6)
                .Select(x => new { x.a.Id, x.a.DocumentRequest!.Title, DueDate = x.a.EffectiveDueDate, x.d.Kod, x.d.Renk, x.d.Etiket });

            // ---- Kapsamdaki tüm belge atamaları (yöneticiler) ----
            Dictionary<string, int> belgeDurumlari = new();
            object? gecikenler = null;
            int toplamAtama = 0;
            if (k.Yonetici)
            {
                var q = db.DocumentAssignments.AsNoTracking()
                    .Include(a => a.DocumentRequest).Include(a => a.Files).Include(a => a.Assignee).AsSplitQuery();
                var atamalar = k.Yonetim ? await q.ToListAsync() : await q.Where(a => a.Assignee!.DepartmentId == k.BolumId).ToListAsync();
                var durumlar = atamalar.Where(DocumentStatusService.Sayilir).Select(a => new { a, d = DocumentStatusService.Hesapla(a, simdi) }).ToList();
                toplamAtama = durumlar.Count;
                belgeDurumlari = durumlar.GroupBy(x => x.d.Kod).ToDictionary(g => g.Key, g => g.Count());
                gecikenler = durumlar.Where(x => x.d.Kod == DocumentStatusService.Gecikti)
                    .OrderBy(x => x.a.EffectiveDueDate).Take(8)
                    .Select(x => new { x.a.Id, RequestId = x.a.DocumentRequestId, x.a.DocumentRequest!.Title, Assignee = x.a.Assignee?.DisplayName, DueDate = x.a.EffectiveDueDate })
                    .ToList();
            }

            // ---- İhtiyaç talepleri ----
            var talepQ = db.NeedRequests.AsNoTracking().Where(n => n.FiscalYear == yil);
            if (!k.Yonetim) talepQ = talepQ.Where(n => n.DepartmentId == k.BolumId);
            var talepler = await talepQ.ToListAsync();
            int onayimiBekleyen = k.Yonetim
                ? talepler.Count(n => n.Status is NeedStatus.BolumOnayli or NeedStatus.Bekliyor)
                : k.BolumBaskani ? talepler.Count(n => n.Status == NeedStatus.Bekliyor) : 0;

            // ---- Bütçe ----
            object? butce = null;
            if (k.Yonetici)
            {
                var o = await BudgetEndpoints.Ozet(db, k, yil);
                butce = new { o.ToplamOdenek, o.ToplamHarcanan, o.ToplamOnayliTalep, o.ToplamBekleyenTalep, o.Kategoriler };
            }

            // ---- Kapasite (Ölçüt 7) ----
            var dersQ = db.CourseRequirements.AsNoTracking().Include(c => c.Inventory).AsQueryable();
            if (!k.Yonetim) dersQ = dersQ.Where(c => c.DepartmentId == k.BolumId);
            var dersler = await dersQ.ToListAsync();
            var kapasite = dersler.Where(c => c.Inventory != null)
                .Select(c => CapacityAnalysis.Hesapla(c.EnrolledStudents, c.StudentsPerGroup, c.Inventory!.ActiveCount, c.Inventory.UnitReplacementCost)).ToList();

            // ---- Yaklaşan etkinlikler ----
            var etkinlikler = await db.CalendarEvents.AsNoTracking()
                .Where(e => (e.EndDate ?? e.StartDate) >= simdi).OrderBy(e => e.StartDate).Take(5)
                .Select(e => new { e.Id, e.Title, e.Type, e.StartDate, e.EndDate, e.Location }).ToListAsync();

            return Results.Ok(new
            {
                Kullanici = k.Ad, Rol = k.Rol, RolAdi = Roller.Ad(k.Rol), Yil = yil,
                Benim = new
                {
                    Toplam = benim.Count,
                    Durumlar = benimDurum.GroupBy(x => x.d.Kod).ToDictionary(g => g.Key, g => g.Count()),
                    Yaklasanlar = yaklasanlarim
                },
                Belgeler = new { Toplam = toplamAtama, Durumlar = belgeDurumlari, Gecikenler = gecikenler },
                Talepler = new
                {
                    Toplam = talepler.Count,
                    OnayimiBekleyen = onayimiBekleyen,
                    OnayliTutar = talepler.Where(n => n.Status is NeedStatus.DekanlikOnayli or NeedStatus.Tamamlandi).Sum(n => n.Total),
                    BekleyenTutar = talepler.Where(n => n.Status is NeedStatus.Bekliyor or NeedStatus.BolumOnayli).Sum(n => n.Total)
                },
                Butce = butce,
                Kapasite = new
                {
                    DersSayisi = kapasite.Count,
                    YetersizDers = kapasite.Count(x => !x.Yeterli),
                    ToplamEksikCihaz = kapasite.Sum(x => x.Eksik),
                    TahminiMaliyet = kapasite.Sum(x => x.TahminiMaliyet)
                },
                Etkinlikler = etkinlikler,
                Bolumler = k.Yonetim ? await db.Departments.CountAsync() : 1,
                Kullanicilar = k.Yonetim ? await db.Users.CountAsync(u => u.IsActive) : 0
            });
        }).RequireAuthorization();
    }
}
