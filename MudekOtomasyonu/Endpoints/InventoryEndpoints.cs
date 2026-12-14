using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>MÜDEK Ölçüt 7 (Altyapı): laboratuvar envanteri, ders gereksinimleri ve kapasite analizi.</summary>
public static class InventoryEndpoints
{
    public record EnvanterIstegi(int DepartmentId, string? LabName, string? ItemName, string? Category, int ActiveCount,
        int FaultyCount, bool IsSharedFaculty, decimal UnitReplacementCost, decimal? UnitRepairCost = null);
    public record DersIstegi(int DepartmentId, string? CourseCode, string? CourseName, int EnrolledStudents, int StudentsPerGroup, int InventoryId, int? SectionCount = null);

    public static void MapInventoryEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("").RequireAuthorization();

        // ---------------- Envanter ----------------
        g.MapGet("/inventory", async (HttpContext ctx, AppDbContext db, int? departmentId) =>
        {
            var k = ctx.Kullanici();
            var q = db.LabInventories.AsNoTracking().Include(x => x.Department).AsQueryable();
            if (!k.Yonetim) q = q.Where(x => x.DepartmentId == k.BolumId || x.IsSharedFaculty);
            else if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId);
            var liste = await q.OrderBy(x => x.LabName).ThenBy(x => x.ItemName).ToListAsync();
            return Results.Ok(liste.Select(x => new
            {
                x.Id, x.DepartmentId, DepartmentName = x.Department?.Name, x.LabName, x.ItemName, x.Category,
                x.ActiveCount, x.FaultyCount, x.IsSharedFaculty, x.UnitReplacementCost, x.UnitRepairCost,
                Duzenleyebilir = k.Yonetim || (k.BolumBaskani && x.DepartmentId == k.BolumId)
            }));
        });

        g.MapPost("/inventory", async (EnvanterIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            if (!k.Yonetim && !(k.BolumBaskani && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await EnvanterDogrula(req, db);
            if (hata != null) return Hata.Mesaj(hata);
            var x = new LabInventory();
            EnvanterAta(x, req);
            db.LabInventories.Add(x);
            await db.SaveChangesAsync();
            audit.Kaydet("Envanter ekledi", "Envanter", x.Id, $"{x.LabName} / {x.ItemName}");
            await db.SaveChangesAsync();
            return Results.Ok(new { x.Id });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPut("/inventory/{id:int}", async (int id, EnvanterIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var x = await db.LabInventories.FindAsync(id);
            if (x is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && x.DepartmentId == k.BolumId && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await EnvanterDogrula(req, db);
            if (hata != null) return Hata.Mesaj(hata);
            EnvanterAta(x, req);
            audit.Kaydet("Envanter güncelledi", "Envanter", x.Id, $"{x.LabName} / {x.ItemName}: aktif {x.ActiveCount}, arızalı {x.FaultyCount}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Envanter güncellendi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/inventory/{id:int}", async (int id, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var x = await db.LabInventories.FindAsync(id);
            if (x is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && x.DepartmentId == k.BolumId)) return Hata.Yasak();
            if (await db.CourseRequirements.AnyAsync(c => c.InventoryId == id))
                return Hata.Mesaj("Bu envanter kalemine bağlı ders gereksinimleri var. Önce onları silin veya başka kaleme bağlayın.");
            db.LabInventories.Remove(x);
            audit.Kaydet("Envanter sildi", "Envanter", x.Id, $"{x.LabName} / {x.ItemName}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Envanter kalemi silindi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Ders gereksinimleri ----------------
        g.MapGet("/courses", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var q = db.CourseRequirements.AsNoTracking().Include(c => c.Department).Include(c => c.Inventory).AsQueryable();
            if (!k.Yonetim) q = q.Where(c => c.DepartmentId == k.BolumId);
            var liste = await q.OrderBy(c => c.CourseCode).ToListAsync();
            return Results.Ok(liste.Select(c => new
            {
                c.Id, c.DepartmentId, DepartmentName = c.Department?.Name, c.CourseCode, c.CourseName, c.EnrolledStudents,
                c.StudentsPerGroup, c.SectionCount, c.InventoryId, InventoryName = c.Inventory is null ? null : $"{c.Inventory.LabName} / {c.Inventory.ItemName}",
                Duzenleyebilir = k.Yonetim || (k.BolumBaskani && c.DepartmentId == k.BolumId)
            }));
        });

        g.MapPost("/courses", async (DersIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            if (!k.Yonetim && !(k.BolumBaskani && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await DersDogrula(req, db, k);
            if (hata != null) return Hata.Mesaj(hata);
            var c = new CourseRequirement();
            DersAta(c, req);
            db.CourseRequirements.Add(c);
            await db.SaveChangesAsync();
            audit.Kaydet("Ders gereksinimi ekledi", "Ders", c.Id, $"{c.CourseCode} {c.CourseName}");
            await db.SaveChangesAsync();
            return Results.Ok(new { c.Id });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPut("/courses/{id:int}", async (int id, DersIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var c = await db.CourseRequirements.FindAsync(id);
            if (c is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && c.DepartmentId == k.BolumId && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await DersDogrula(req, db, k);
            if (hata != null) return Hata.Mesaj(hata);
            DersAta(c, req);
            audit.Kaydet("Ders gereksinimi güncelledi", "Ders", c.Id, $"{c.CourseCode}: {c.EnrolledStudents} öğrenci");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Ders gereksinimi güncellendi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/courses/{id:int}", async (int id, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var c = await db.CourseRequirements.FindAsync(id);
            if (c is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && c.DepartmentId == k.BolumId)) return Hata.Yasak();
            db.CourseRequirements.Remove(c);
            audit.Kaydet("Ders gereksinimi sildi", "Ders", c.Id, c.CourseCode);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Ders gereksinimi silindi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Kapasite analizi (yan etkisiz) ----------------
        g.MapGet("/capacity", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            return Results.Ok(await KapasiteHesapla(db, k));
        });

        // Eksik cihazlar için otomatik ihtiyaç talebi oluşturur (mükerrer açık talep varsa atlar)
        g.MapPost("/capacity/create-needs", async (HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var analiz = await KapasiteHesapla(db, k);
            var yil = DateTime.UtcNow.Year;
            int olusan = 0, atlanan = 0;
            // Aynı cihazı kullanan dersler bölüm bazında gruplanır; en büyük açık esas alınır.
            // Onarım yenilemeden ucuzsa arızalı cihazlar için ayrı bir "Bakım/Onarım" talebi açılır.
            foreach (var grup in analiz.Where(a => a.EksikCihaz > 0).GroupBy(a => (a.InventoryId, a.DepartmentId)))
            {
                var en = grup.OrderByDescending(a => a.EksikCihaz).First();
                bool acikTalepVar = await db.NeedRequests.AnyAsync(n => n.InventoryId == en.InventoryId && n.DepartmentId == en.DepartmentId &&
                    (n.Status == NeedStatus.Bekliyor || n.Status == NeedStatus.BolumOnayli || n.Status == NeedStatus.DekanlikOnayli));
                if (acikTalepVar) { atlanan++; continue; }
                var gerekce = $"{en.DersKodu} ({en.DersAdi}) dersine {en.OgrenciSayisi} öğrenci kayıtlıdır" +
                              (en.SubeSayisi > 1 ? $" ({en.SubeSayisi} şube, oturum başına {en.OturumOgrenci} öğrenci)" : "") + ". " +
                              $"{en.GrupBuyuklugu} öğrenci/1 cihaz standardı için {en.GerekenCihaz} cihaz gerekmekte, " +
                              $"{en.Laboratuvar} laboratuvarında {en.AktifCihaz} aktif cihaz bulunmaktadır. " +
                              "MÜDEK Ölçüt 7 (Altyapı) gereği eksik cihazlar için bütçe talebidir.";
                if (en.SatinAlinacakAdet > 0)
                {
                    db.NeedRequests.Add(new NeedRequest
                    {
                        DepartmentId = en.DepartmentId, RequestedById = k.Id, FiscalYear = yil, Title = en.CihazAdi,
                        Category = "Donanım/Teçhizat", Quantity = en.SatinAlinacakAdet, UnitCost = en.BirimMaliyet,
                        Priority = "Kritik (MÜDEK)", CriterionNo = 7, AutoGenerated = true, InventoryId = en.InventoryId,
                        Justification = gerekce
                    });
                    olusan++;
                }
                if (en.OnarilacakAdet > 0)
                {
                    db.NeedRequests.Add(new NeedRequest
                    {
                        DepartmentId = en.DepartmentId, RequestedById = k.Id, FiscalYear = yil, Title = $"{en.CihazAdi} - arızalı cihaz onarımı",
                        Category = "Bakım/Onarım", Quantity = en.OnarilacakAdet, UnitCost = en.OnarimMaliyeti,
                        Priority = "Kritik (MÜDEK)", CriterionNo = 7, AutoGenerated = true, InventoryId = en.InventoryId,
                        Justification = gerekce + $" Arızalı {en.OnarilacakAdet} cihazın onarımı (birim {en.OnarimMaliyeti:N2} TL) " +
                                        $"yenilemeye göre {en.Tasarruf:N2} TL daha ekonomiktir."
                    });
                    olusan++;
                }
            }
            if (olusan > 0) audit.Kaydet("Kapasite analizinden talep oluşturdu", "İhtiyaç Talebi", null, $"{olusan} yeni talep");
            await db.SaveChangesAsync();
            return Results.Ok(new { olusan, atlanan, mesaj = olusan == 0 ? "Yeni talep oluşturulmadı (eksik yok veya açık talepler zaten mevcut)." : $"{olusan} yeni ihtiyaç talebi oluşturuldu." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // Bütçe kısıtı altında yatırım planı: kalan Donanım/Teçhizat ve Bakım/Onarım ödeneğiyle hangi açıkların kapatılabileceği
        g.MapGet("/capacity/plan", async (HttpContext ctx, AppDbContext db, int? year) =>
        {
            var k = ctx.Kullanici();
            var yil = year ?? DateTime.UtcNow.Year;
            var analiz = await KapasiteHesapla(db, k);
            var ozet = await BudgetEndpoints.Ozet(db, k, yil);
            string[] ilgili = ["Donanım/Teçhizat", "Bakım/Onarım"];
            var kalan = ozet.Kategoriler.Where(x => ilgili.Contains(x.Kategori)).Sum(x => x.Kalan - x.OnayliTalep);

            var gruplar = analiz.Where(a => a.EksikCihaz > 0)
                .GroupBy(a => (a.InventoryId, a.DepartmentId))
                .Select(gr => (En: gr.OrderByDescending(a => a.EksikCihaz).First(), Dersler: gr.ToList()))
                .ToList();
            var kalemler = gruplar.Select((x, i) => new YatirimPlani.Kalem(i, $"{x.En.CihazAdi} ({x.En.DepartmentName})",
                x.En.EksikCihaz, x.En.GerekenCihaz, x.Dersler.Sum(a => a.OgrenciSayisi), x.En.OptimumMaliyet)).ToList();
            var plan = YatirimPlani.Olustur(kalemler, kalan);

            return Results.Ok(new
            {
                Yil = yil,
                KullanilabilirButce = Math.Max(0, kalan),
                ToplamIhtiyac = plan.Sum(p => p.Kalem.Maliyet),
                FonlananTutar = plan.Where(p => p.Fonlanir).Sum(p => p.Kalem.Maliyet),
                Kalemler = plan.Select(p =>
                {
                    var (en, dersler) = gruplar[p.Kalem.Anahtar];
                    return new
                    {
                        p.Sira, en.InventoryId, en.DepartmentName, en.Laboratuvar, en.CihazAdi,
                        Dersler = string.Join(", ", dersler.Select(a => a.DersKodu)),
                        p.Kalem.Eksik, p.Kalem.Gereken, p.AcikOrani, p.Kalem.EtkilenenOgrenci,
                        en.OnarilacakAdet, en.SatinAlinacakAdet, p.Kalem.Maliyet, en.Tasarruf,
                        p.Fonlanir, p.KumulatifMaliyet, p.KalanButce
                    };
                })
            });
        }).RequireAuthorization(Politikalar.Yonetici);
    }

    public record KapasiteSatiri(int CourseId, int DepartmentId, string DepartmentName, string DersKodu, string DersAdi, int OgrenciSayisi,
        int GrupBuyuklugu, int SubeSayisi, int OturumOgrenci, int InventoryId, string Laboratuvar, string CihazAdi, int GerekenCihaz,
        int AktifCihaz, int ArizaliCihaz, int EksikCihaz, decimal BirimMaliyet, decimal OnarimMaliyeti, decimal TahminiMaliyet,
        int OnarilacakAdet, int SatinAlinacakAdet, decimal OptimumMaliyet, decimal Tasarruf, double? OgrenciCihazOrani,
        bool Yeterli, bool AcikTalepVar);

    private static async Task<List<KapasiteSatiri>> KapasiteHesapla(AppDbContext db, OturumKullanicisi k)
    {
        var q = db.CourseRequirements.AsNoTracking().Include(c => c.Inventory).Include(c => c.Department).AsQueryable();
        if (!k.Yonetim) q = q.Where(c => c.DepartmentId == k.BolumId);
        var dersler = await q.OrderBy(c => c.CourseCode).ToListAsync();
        var acikTalepler = await db.NeedRequests
            .Where(n => n.InventoryId != null && (n.Status == NeedStatus.Bekliyor || n.Status == NeedStatus.BolumOnayli || n.Status == NeedStatus.DekanlikOnayli))
            .Select(n => new { Inv = n.InventoryId!.Value, n.DepartmentId }).Distinct().ToListAsync();

        return dersler.Where(c => c.Inventory != null).Select(c =>
        {
            var inv = c.Inventory!;
            int sube = Math.Max(1, c.SectionCount);
            var s = CapacityAnalysis.Hesapla(c.EnrolledStudents, c.StudentsPerGroup, inv.ActiveCount, inv.UnitReplacementCost,
                sube, inv.FaultyCount, inv.UnitRepairCost);
            return new KapasiteSatiri(c.Id, c.DepartmentId, c.Department?.Name ?? "", c.CourseCode, c.CourseName, c.EnrolledStudents,
                c.StudentsPerGroup, sube, s.OturumOgrenci, inv.Id, inv.LabName, inv.ItemName, s.Gereken,
                inv.ActiveCount, inv.FaultyCount, s.Eksik, inv.UnitReplacementCost, inv.UnitRepairCost, s.TahminiMaliyet,
                s.OnarilacakAdet, s.SatinAlinacakAdet, s.OptimumMaliyet, s.Tasarruf, s.OgrenciCihazOrani, s.Yeterli,
                acikTalepler.Any(t => t.Inv == inv.Id && t.DepartmentId == c.DepartmentId));
        }).ToList();
    }

    private static async Task<string?> EnvanterDogrula(EnvanterIstegi r, AppDbContext db)
    {
        var hata = Hata.Ilk(Hata.Zorunlu(r.LabName, "Laboratuvar adı", 150), Hata.Zorunlu(r.ItemName, "Cihaz adı", 150), Hata.Uzunluk(r.Category, "Kategori", 50));
        if (hata != null) return hata;
        if (r.ActiveCount < 0 || r.FaultyCount < 0 || r.ActiveCount > 100000 || r.FaultyCount > 100000) return "Cihaz sayıları 0 veya pozitif olmalıdır.";
        if (r.UnitReplacementCost < 0 || r.UnitReplacementCost > 1_000_000_000m) return "Birim maliyet geçersiz.";
        if (r.UnitRepairCost is < 0 or > 1_000_000_000m) return "Onarım maliyeti geçersiz.";
        if (!await db.Departments.AnyAsync(d => d.Id == r.DepartmentId)) return "Bölüm bulunamadı.";
        return null;
    }

    private static void EnvanterAta(LabInventory x, EnvanterIstegi r)
    {
        x.DepartmentId = r.DepartmentId; x.LabName = r.LabName!.Trim(); x.ItemName = r.ItemName!.Trim();
        x.Category = string.IsNullOrWhiteSpace(r.Category) ? "Donanım/Teçhizat" : r.Category.Trim();
        x.ActiveCount = r.ActiveCount; x.FaultyCount = r.FaultyCount; x.IsSharedFaculty = r.IsSharedFaculty;
        x.UnitReplacementCost = r.UnitReplacementCost;
        x.UnitRepairCost = r.UnitRepairCost ?? 0;
    }

    private static async Task<string?> DersDogrula(DersIstegi r, AppDbContext db, OturumKullanicisi k)
    {
        var hata = Hata.Ilk(Hata.Zorunlu(r.CourseCode, "Ders kodu", 20), Hata.Zorunlu(r.CourseName, "Ders adı", 150));
        if (hata != null) return hata;
        if (r.EnrolledStudents < 0 || r.EnrolledStudents > 5000) return "Öğrenci sayısı 0-5000 arasında olmalıdır.";
        if (r.StudentsPerGroup < 1 || r.StudentsPerGroup > 100) return "Cihaz başına öğrenci sayısı 1-100 arasında olmalıdır.";
        if (r.SectionCount is < 1 or > 50) return "Şube sayısı 1-50 arasında olmalıdır.";
        if (!await db.Departments.AnyAsync(d => d.Id == r.DepartmentId)) return "Bölüm bulunamadı.";
        var inv = await db.LabInventories.FindAsync(r.InventoryId);
        if (inv is null) return "Bağlanacak envanter kalemi bulunamadı.";
        if (!k.Yonetim && inv.DepartmentId != k.BolumId && !inv.IsSharedFaculty) return "Yalnızca kendi bölümünüzün veya fakülte ortak envanterini bağlayabilirsiniz.";
        return null;
    }

    private static void DersAta(CourseRequirement c, DersIstegi r)
    {
        c.DepartmentId = r.DepartmentId; c.CourseCode = r.CourseCode!.Trim().ToUpperInvariant(); c.CourseName = r.CourseName!.Trim();
        c.EnrolledStudents = r.EnrolledStudents; c.StudentsPerGroup = r.StudentsPerGroup; c.InventoryId = r.InventoryId;
        c.SectionCount = r.SectionCount ?? 1;
    }
}
