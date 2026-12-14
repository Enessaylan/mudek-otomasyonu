using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>
/// MÜDEK kanıt belgesi yönetimi: yönetim belge talebi açar (son tarihli), öğretim üyeleri yükler,
/// yönetim inceler (onay / revizyon), süre uzatır ve tüm arşive erişir.
/// </summary>
public static class DocumentEndpoints
{
    public record TalepIstegi(string? Title, string? Description, int CriterionNo, DateTime? StartDate, DateTime? DueDate,
        int[]? AssigneeIds, int[]? DepartmentIds);
    public record IncelemeIstegi(string? Karar, string? Not);
    public record SureUzatIstegi(DateTime? YeniSonTarih);

    public static void MapDocumentEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/documents").RequireAuthorization();

        // ---------------- Belge talepleri (yönetici görünümü) ----------------
        g.MapGet("/requests", async (HttpContext ctx, AppDbContext db, int? criterion) =>
        {
            var k = ctx.Kullanici();
            var q = db.DocumentRequests.AsNoTracking()
                .Include(r => r.CreatedBy)
                .Include(r => r.Assignments).ThenInclude(a => a.Files)
                .Include(r => r.Assignments).ThenInclude(a => a.Assignee)
                .AsSplitQuery();
            if (criterion.HasValue) q = q.Where(r => r.CriterionNo == criterion);
            var liste = await q.OrderBy(r => r.DueDate).ToListAsync();
            var simdi = DateTime.UtcNow;

            var sonuc = liste
                .Select(r => new { r, atamalar = KapsamdakiAtamalar(r, k) })
                .Where(x => x.atamalar.Count > 0 || x.r.CreatedById == k.Id || k.Yonetim)
                .Select(x =>
                {
                    var durumlar = x.atamalar.Where(DocumentStatusService.Sayilir).Select(a => DocumentStatusService.Hesapla(a, simdi).Kod).ToList();
                    int yuklenen = durumlar.Count(d => d is DocumentStatusService.Yuklendi or DocumentStatusService.GecYuklendi or DocumentStatusService.Onaylandi);
                    return new
                    {
                        x.r.Id, x.r.Title, x.r.Description, x.r.CriterionNo, CriterionName = MudekOlcutleri.Liste.GetValueOrDefault(x.r.CriterionNo),
                        x.r.StartDate, x.r.DueDate, x.r.AcademicYear, x.r.CreatedAt, CreatedBy = x.r.CreatedBy?.DisplayName,
                        SureDoldu = simdi > x.r.DueDate,
                        Pencere = DocumentStatusService.TalepDurumu(x.r, x.atamalar, simdi),
                        Toplam = durumlar.Count,
                        Yuklenen = yuklenen,
                        Durumlar = durumlar.GroupBy(d => d).ToDictionary(gr => gr.Key, gr => gr.Count()),
                        Duzenleyebilir = k.Yonetim || x.r.CreatedById == k.Id
                    };
                });
            return Results.Ok(sonuc);
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapGet("/requests/{id:int}", async (int id, HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var r = await db.DocumentRequests.AsNoTracking()
                .Include(x => x.CreatedBy)
                .Include(x => x.Assignments).ThenInclude(a => a.Files)
                .Include(x => x.Assignments).ThenInclude(a => a.Assignee).ThenInclude(u => u!.Department)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.Id == id);
            if (r is null) return Hata.Bulunamadi();
            var atamalar = KapsamdakiAtamalar(r, k);
            if (!k.Yonetim && r.CreatedById != k.Id && atamalar.Count == 0) return Hata.Yasak();
            var simdi = DateTime.UtcNow;
            return Results.Ok(new
            {
                r.Id, r.Title, r.Description, r.CriterionNo, CriterionName = MudekOlcutleri.Liste.GetValueOrDefault(r.CriterionNo),
                r.StartDate, r.DueDate, r.AcademicYear, r.CreatedAt, CreatedBy = r.CreatedBy?.DisplayName,
                Duzenleyebilir = k.Yonetim || r.CreatedById == k.Id,
                Atamalar = atamalar.OrderBy(a => a.Assignee?.FullName).Select(a => AtamaDto(a, simdi))
            });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPost("/requests", async (TalepIstegi req, HttpContext ctx, AppDbContext db, AuditService audit, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            var simdi = DateTime.UtcNow;
            var hata = TalepDogrula(req, yeni: true, mevcutAcilis: simdi);
            if (hata != null) return Hata.Mesaj(hata);
            var uyari = await MudekZiyaretUyarisi(db, Utc(req.DueDate!.Value));

            var (kisiler, kisiHatasi, yasak) = await AtanacakKisiler(req, db, k);
            if (kisiHatasi != null) return yasak ? Hata.Yasak(kisiHatasi) : Hata.Mesaj(kisiHatasi);
            if (kisiler.Count == 0) return Hata.Mesaj("En az bir öğretim üyesi veya bölüm seçmelisiniz.");

            var t = new DocumentRequest
            {
                Title = req.Title!.Trim(), Description = req.Description?.Trim() ?? "", CriterionNo = req.CriterionNo,
                StartDate = req.StartDate.HasValue ? Utc(req.StartDate.Value) : simdi, DueDate = Utc(req.DueDate!.Value), CreatedById = k.Id,
                AcademicYear = simdi.Month >= 9 ? $"{simdi.Year}-{simdi.Year + 1}" : $"{simdi.Year - 1}-{simdi.Year}"
            };
            foreach (var uid in kisiler) t.Assignments.Add(new DocumentAssignment { AssigneeId = uid });
            db.DocumentRequests.Add(t);
            await db.SaveChangesAsync();
            BelgeTalebiBildir(bildirim, t, kisiler);
            audit.Kaydet("Belge talebi oluşturdu", "Belge Talebi", t.Id, $"{t.Title} ({kisiler.Count} kişi)");
            await db.SaveChangesAsync();
            return Results.Ok(new { t.Id, mesaj = $"Belge talebi {kisiler.Count} kişiye atandı.", uyari });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPut("/requests/{id:int}", async (int id, TalepIstegi req, HttpContext ctx, AppDbContext db, AuditService audit, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            var t = await db.DocumentRequests.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Hata.Bulunamadi();
            if (!k.Yonetim && t.CreatedById != k.Id) return Hata.Yasak();
            var hata = TalepDogrula(req, yeni: false, mevcutAcilis: t.StartDate);
            if (hata != null) return Hata.Mesaj(hata);
            var uyari = await MudekZiyaretUyarisi(db, Utc(req.DueDate!.Value));

            var (ekKisiler, kisiHatasi, yasak) = await AtanacakKisiler(req, db, k);
            if (kisiHatasi != null) return yasak ? Hata.Yasak(kisiHatasi) : Hata.Mesaj(kisiHatasi);

            t.Title = req.Title!.Trim();
            t.Description = req.Description?.Trim() ?? "";
            t.CriterionNo = req.CriterionNo;
            if (req.StartDate.HasValue) t.StartDate = Utc(req.StartDate.Value);
            t.DueDate = Utc(req.DueDate!.Value);
            var yeniler = ekKisiler.Where(uid => t.Assignments.All(a => a.AssigneeId != uid)).ToList();
            foreach (var uid in yeniler) t.Assignments.Add(new DocumentAssignment { AssigneeId = uid });
            BelgeTalebiBildir(bildirim, t, yeniler);
            audit.Kaydet("Belge talebi güncelledi", "Belge Talebi", t.Id, $"{t.Title}; yeni atanan: {yeniler.Count}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = yeniler.Count > 0 ? $"Talep güncellendi, {yeniler.Count} kişi eklendi." : "Talep güncellendi.", uyari });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/requests/{id:int}", async (int id, HttpContext ctx, AppDbContext db, FileStorage storage, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var t = await db.DocumentRequests.Include(x => x.Assignments).ThenInclude(a => a.Files).FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Hata.Bulunamadi();
            if (!k.Yonetim && t.CreatedById != k.Id) return Hata.Yasak();
            if (!k.Yonetim)
            {
                // Bölüm başkanı, talebe sonradan başka bölümlerden kişi eklenmişse onların belgelerini silemez
                var kisiler = t.Assignments.Select(a => a.AssigneeId).ToList();
                if (await db.Users.AnyAsync(u => kisiler.Contains(u.Id) && u.DepartmentId != k.BolumId))
                    return Hata.Yasak("Bu talepte başka bölümlerden atamalar var; silme işlemini yalnızca dekanlık yapabilir.");
            }
            var dosyalar = t.Assignments.SelectMany(a => a.Files).Select(f => f.StoredName).ToList();
            db.DocumentRequests.Remove(t);
            audit.Kaydet("Belge talebi sildi", "Belge Talebi", t.Id, $"{t.Title} ({dosyalar.Count} dosya)");
            await db.SaveChangesAsync();
            foreach (var f in dosyalar) storage.Sil(f);
            return Results.Ok(new { mesaj = "Belge talebi ve ilgili dosyalar silindi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/assignments/{id:int}", async (int id, HttpContext ctx, AppDbContext db, FileStorage storage, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var a = await AtamaGetir(db, id);
            if (a is null) return Hata.Bulunamadi();
            if (!k.Yonetim && (a.DocumentRequest!.CreatedById != k.Id || a.Assignee?.DepartmentId != k.BolumId)) return Hata.Yasak();
            var dosyalar = a.Files.Select(f => f.StoredName).ToList();
            db.DocumentAssignments.Remove(a);
            audit.Kaydet("Belge atamasını kaldırdı", "Belge Ataması", a.Id, $"{a.DocumentRequest!.Title} - {a.Assignee?.DisplayName}");
            await db.SaveChangesAsync();
            foreach (var f in dosyalar) storage.Sil(f);
            return Results.Ok(new { mesaj = "Atama kaldırıldı." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Öğretim üyesi görünümü ----------------
        g.MapGet("/my", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var liste = await db.DocumentAssignments.AsNoTracking()
                .Include(a => a.DocumentRequest).ThenInclude(r => r!.CreatedBy)
                .Include(a => a.Files)
                .Include(a => a.Assignee).ThenInclude(u => u!.Department)
                .Where(a => a.AssigneeId == k.Id)
                .AsSplitQuery()
                .ToListAsync();
            var simdi = DateTime.UtcNow;
            return Results.Ok(liste.OrderBy(a => a.EffectiveDueDate).Select(a => AtamaDto(a, simdi)));
        });

        g.MapPost("/assignments/{id:int}/upload", async (int id, HttpRequest request, HttpContext ctx, AppDbContext db,
            FileStorage storage, AuditService audit, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            if (!request.HasFormContentType) return Hata.Mesaj("Dosya yükleme formu bekleniyor.");
            var form = await request.ReadFormAsync();
            var dosya = form.Files.GetFile("file");
            var not = form["note"].ToString().Trim();

            var a = await AtamaGetir(db, id);
            if (a is null) return Hata.Bulunamadi();
            if (a.AssigneeId != k.Id) return Hata.Yasak("Bu belge size atanmamış.");

            var durum = DocumentStatusService.Hesapla(a, DateTime.UtcNow);
            if (!durum.YuklemeAcik)
                return Hata.Mesaj(durum.Kod switch
                {
                    DocumentStatusService.Onaylandi => "Belge onaylandığı için değiştirilemez.",
                    DocumentStatusService.Planlandi => $"Yükleme penceresi henüz açılmadı. Yükleme {TrSaat(a.DocumentRequest!.StartDate)} tarihinde açılacak.",
                    _ => "Son yükleme tarihi geçtiği için yükleme kapalıdır. Süre uzatımı için yönetim ile iletişime geçin."
                });

            var hata = FileStorage.Dogrula(dosya) ?? Hata.Uzunluk(not, "Açıklama", 500);
            if (hata != null) return Hata.Mesaj(hata);
            if (a.Files.Count >= FileStorage.EnFazlaSurum)
                return Hata.Mesaj($"Bir belge için en fazla {FileStorage.EnFazlaSurum} sürüm yüklenebilir. Yönetimle iletişime geçin.");

            var kayit = await storage.KaydetAsync(dosya!, "belgeler");
            var surum = a.Files.Count == 0 ? 1 : a.Files.Max(f => f.Version) + 1;
            a.Files.Add(new DocumentFile
            {
                Version = surum, OriginalName = kayit.OriginalName, StoredName = kayit.StoredName, ContentType = kayit.ContentType,
                Size = kayit.Size, Note = string.IsNullOrEmpty(not) ? null : not, UploadedById = k.Id, UploadedAt = DateTime.UtcNow
            });
            // Revizyon sonrası yeniden yükleme: inceleme sıfırlanır ve incelemeyi yapan kişiye haber verilir
            if (a.ReviewStatus == ReviewStatus.RevizyonIstendi)
            {
                a.ReviewStatus = ReviewStatus.Incelenmedi;
                if (a.ReviewedById is int inceleyen)
                    bildirim.Gonder(inceleyen, "Revizyon yüklendi", $"{k.Ad}, \"{a.DocumentRequest!.Title}\" için düzeltilmiş belgeyi yükledi.", "talepler");
            }
            audit.Kaydet("Belge yükledi", "Belge Ataması", a.Id, $"{a.DocumentRequest!.Title} - v{surum} - {kayit.OriginalName}");
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Aynı anda iki yükleme aynı sürüm numarasını almaya çalıştıysa diskteki dosya geri alınır
                storage.Sil(kayit.StoredName);
                return Hata.Mesaj("Belge aynı anda başka bir pencereden de yükleniyor. Lütfen sayfayı yenileyip tekrar deneyin.", 409);
            }
            return Results.Ok(new { mesaj = surum == 1 ? "Belge başarıyla yüklendi." : $"Belge güncellendi (sürüm {surum}).", Durum = DocumentStatusService.Hesapla(a, DateTime.UtcNow) });
        }).DisableAntiforgery();

        // ---------------- İnceleme ve süre uzatma ----------------
        g.MapPost("/assignments/{id:int}/review", async (int id, IncelemeIstegi req, HttpContext ctx, AppDbContext db,
            AuditService audit, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            var a = await AtamaGetir(db, id);
            if (a is null) return Hata.Bulunamadi();
            if (!k.BolumuGorebilir(a.Assignee?.DepartmentId)) return Hata.Yasak();
            if (a.AssigneeId == k.Id && !k.Yonetim) return Hata.Yasak("Kendi belgenizi inceleyemezsiniz; inceleme dekanlık tarafından yapılır.");
            if (a.Files.Count == 0) return Hata.Mesaj("Henüz yüklenmiş belge yok.");
            var hata = Hata.Uzunluk(req.Not, "Not", 1000);
            if (hata != null) return Hata.Mesaj(hata);

            string mesaj = "İnceleme kaydedildi.";
            var baslik = a.DocumentRequest!.Title;
            switch (req.Karar)
            {
                case "onayla":
                    a.ReviewStatus = ReviewStatus.Onaylandi;
                    bildirim.Gonder(a.AssigneeId, "Belgeniz onaylandı", $"\"{baslik}\" için yüklediğiniz belge onaylandı.", "belgelerim");
                    break;
                case "revizyon":
                    if (string.IsNullOrWhiteSpace(req.Not)) return Hata.Mesaj("Revizyon isterken açıklama yazmalısınız.");
                    a.ReviewStatus = ReviewStatus.RevizyonIstendi;
                    // Süre geçmişse öğretim üyesinin düzeltme yükleyebilmesi için otomatik süre tanınır
                    if (a.EffectiveDueDate <= DateTime.UtcNow.AddDays(1))
                    {
                        a.ExtendedDueDate = DateTime.UtcNow.Date.AddDays(RevizyonSuresiGun + 1).AddMinutes(-1);
                        mesaj = $"Revizyon istendi. Son tarih geçmiş olduğundan düzeltme için {TrSaat(a.EffectiveDueDate)} tarihine kadar süre tanındı.";
                    }
                    bildirim.Gonder(a.AssigneeId, "Revizyon istendi",
                        $"\"{baslik}\" için düzeltme istendi: {req.Not!.Trim()} Son tarih: {TrSaat(a.EffectiveDueDate)}.", "belgelerim");
                    break;
                case "sifirla": a.ReviewStatus = ReviewStatus.Incelenmedi; break;
                default: return Hata.Mesaj("Geçersiz karar.");
            }
            a.ReviewNote = string.IsNullOrWhiteSpace(req.Not) ? null : req.Not.Trim();
            a.ReviewedById = k.Id;
            a.ReviewedAt = DateTime.UtcNow;
            audit.Kaydet($"Belge inceledi ({req.Karar})", "Belge Ataması", a.Id, $"{baslik} - {a.Assignee?.DisplayName}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPost("/assignments/{id:int}/extend", async (int id, SureUzatIstegi req, HttpContext ctx, AppDbContext db,
            AuditService audit, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            var a = await AtamaGetir(db, id);
            if (a is null) return Hata.Bulunamadi();
            if (!k.BolumuGorebilir(a.Assignee?.DepartmentId)) return Hata.Yasak();
            if (a.AssigneeId == k.Id && !k.Yonetim) return Hata.Yasak("Kendi belgeniz için süre uzatamazsınız.");
            if (req.YeniSonTarih is null)
            {
                a.ExtendedDueDate = null;
            }
            else
            {
                var yeni = Utc(req.YeniSonTarih.Value);
                if (yeni <= DateTime.UtcNow) return Hata.Mesaj("Yeni son tarih ileri bir tarih olmalıdır.");
                if (yeni <= a.DocumentRequest!.DueDate)
                    return Hata.Mesaj($"Uzatılan tarih, talebin son tarihinden ({TrSaat(a.DocumentRequest.DueDate)}) sonra olmalıdır.");
                a.ExtendedDueDate = yeni;
                bildirim.Gonder(a.AssigneeId, "Süre uzatıldı",
                    $"\"{a.DocumentRequest.Title}\" için son yükleme tarihiniz {TrSaat(yeni)} olarak uzatıldı.", "belgelerim");
            }
            audit.Kaydet("Süre uzattı", "Belge Ataması", a.Id, $"{a.DocumentRequest!.Title} - {a.Assignee?.DisplayName} → {a.ExtendedDueDate:u}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = a.ExtendedDueDate is null ? "Süre uzatımı kaldırıldı." : "Süre uzatıldı." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Dosya indirme ----------------
        g.MapGet("/files/{id:int}", async (int id, HttpContext ctx, AppDbContext db, FileStorage storage, bool? inline) =>
        {
            var k = ctx.Kullanici();
            var f = await db.DocumentFiles.AsNoTracking()
                .Include(x => x.Assignment).ThenInclude(a => a!.Assignee)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (f is null) return Hata.Bulunamadi();
            bool yetkili = f.Assignment!.AssigneeId == k.Id || (k.Yonetici && k.BolumuGorebilir(f.Assignment.Assignee?.DepartmentId));
            if (!yetkili) return Hata.Yasak();
            var yol = storage.TamYol(f.StoredName);
            if (yol is null) return Hata.Bulunamadi("Dosya depoda bulunamadı.");
            bool satirIci = inline == true && (f.ContentType == "application/pdf" || f.ContentType.StartsWith("image/"));
            return Results.File(yol, f.ContentType, satirIci ? null : f.OriginalName, enableRangeProcessing: true);
        });

        // ---------------- Arşiv (tüm belgeler) ----------------
        g.MapGet("/archive", async (HttpContext ctx, AppDbContext db, int? criterion, int? departmentId, string? q) =>
        {
            var k = ctx.Kullanici();
            var dosyalar = await ArsivSorgusu(db, k, criterion, departmentId, null);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var s = q.Trim();
                dosyalar = dosyalar.Where(f =>
                    Metin.Icerir(f.OriginalName, s) ||
                    Metin.Icerir(f.Assignment!.DocumentRequest!.Title, s) ||
                    Metin.Icerir(f.Assignment.Assignee?.FullName, s)).ToList();
            }
            return Results.Ok(dosyalar.Select(f => new
            {
                f.Id, f.OriginalName, f.Size, f.UploadedAt, f.Version, f.Note, f.ContentType,
                RequestId = f.Assignment!.DocumentRequestId, RequestTitle = f.Assignment.DocumentRequest!.Title,
                f.Assignment.DocumentRequest.CriterionNo,
                CriterionName = MudekOlcutleri.Liste.GetValueOrDefault(f.Assignment.DocumentRequest.CriterionNo),
                Assignee = f.Assignment.Assignee?.DisplayName, Department = f.Assignment.Assignee?.Department?.Name,
                ReviewStatus = f.Assignment.ReviewStatus
            }));
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapGet("/archive/zip", async (HttpContext ctx, AppDbContext db, FileStorage storage, AuditService audit,
            int? criterion, int? departmentId, int? requestId) =>
        {
            var k = ctx.Kullanici();
            var dosyalar = await ArsivSorgusu(db, k, criterion, departmentId, requestId);
            if (dosyalar.Count == 0) return Hata.Mesaj("Seçilen kriterlere uygun belge bulunamadı.", 404);

            var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                var kullanilan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in dosyalar)
                {
                    var yol = storage.TamYol(f.StoredName);
                    if (yol is null) continue;
                    var r = f.Assignment!.DocumentRequest!;
                    var ad = $"Olcut-{r.CriterionNo}/{Temiz(r.Title)}/{Temiz(f.Assignment.Assignee?.FullName ?? "Bilinmiyor")}_{Temiz(f.OriginalName)}";
                    var benzersiz = ad;
                    // Aynı adlı iki dosya olursa klasör yapısı korunarak sonuna sıra numarası eklenir
                    var klasor = ad[..(ad.LastIndexOf('/') + 1)];
                    for (int i = 2; !kullanilan.Add(benzersiz); i++)
                        benzersiz = $"{klasor}{Path.GetFileNameWithoutExtension(ad)}_{i}{Path.GetExtension(ad)}";
                    zip.CreateEntryFromFile(yol, benzersiz, CompressionLevel.Fastest);
                }
            }
            ms.Position = 0;
            audit.Kaydet("Arşiv indirdi (ZIP)", "Belge Arşivi", null, $"Ölçüt={criterion}, Bölüm={departmentId}, Talep={requestId}, {dosyalar.Count} dosya");
            await db.SaveChangesAsync();
            return Results.File(ms, "application/zip", $"MUDEK_Kanit_Arsivi_{DateTime.Now:yyyyMMdd_HHmm}.zip");
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Durum raporu (CSV, Excel ile açılır) ----------------
        g.MapGet("/report.csv", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var talepler = await db.DocumentRequests.AsNoTracking()
                .Include(r => r.Assignments).ThenInclude(a => a.Files)
                .Include(r => r.Assignments).ThenInclude(a => a.Assignee).ThenInclude(u => u!.Department)
                .AsSplitQuery().OrderBy(r => r.CriterionNo).ThenBy(r => r.DueDate).ToListAsync();
            var simdi = DateTime.UtcNow;
            var sb = new StringBuilder();
            sb.AppendLine("Ölçüt;Belge Talebi;Son Tarih;Öğretim Üyesi;Bölüm;Durum;Son Yükleme;Sürüm Sayısı;İnceleme Notu");
            foreach (var r in talepler)
                foreach (var a in KapsamdakiAtamalar(r, k).OrderBy(a => a.Assignee?.FullName))
                {
                    var d = DocumentStatusService.Hesapla(a, simdi);
                    var son = a.Files.Count == 0 ? "" : TrSaat(a.Files.Max(f => f.UploadedAt));
                    sb.AppendLine(string.Join(';', Csv(MudekOlcutleri.Liste.GetValueOrDefault(r.CriterionNo)), Csv(r.Title), TrSaat(a.EffectiveDueDate),
                        Csv(a.Assignee?.DisplayName), Csv(a.Assignee?.Department?.Name), Csv(d.Etiket), son, a.Files.Count, Csv(a.ReviewNote)));
                }
            sb.AppendLine();
            sb.AppendLine(Imza.RaporSatiri);
            return CsvSonuc(sb, "Belge_Durum_Raporu");
        }).RequireAuthorization(Politikalar.Yonetici);
    }

    // =====================================================================
    // Belge takvimi ve MÜDEK ölçüt kapsamı
    // =====================================================================
    public static void MapDocumentCalendarEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/documents").RequireAuthorization();

        // Yükleme pencereleri: yönetici için talep bazında (bölüm kapsamında), öğretim üyesi için kendi görevleri
        g.MapGet("/calendar", async (HttpContext ctx, AppDbContext db, DateTime? from, DateTime? to) =>
        {
            var k = ctx.Kullanici();
            var simdi = DateTime.UtcNow;
            var bas = from.HasValue ? Utc(from.Value) : simdi.Date.AddDays(-60);
            var bit = to.HasValue ? Utc(to.Value) : simdi.Date.AddDays(120);

            var talepler = await db.DocumentRequests.AsNoTracking()
                .Include(r => r.Assignments).ThenInclude(a => a.Files)
                .Include(r => r.Assignments).ThenInclude(a => a.Assignee)
                .Where(r => r.StartDate <= bit && r.DueDate >= bas.AddDays(-30)) // uzatmalar için 30 gün pay
                .AsSplitQuery().ToListAsync();

            var sonuc = new List<object>();
            foreach (var r in talepler.OrderBy(r => r.DueDate))
            {
                var benim = r.Assignments.FirstOrDefault(a => a.AssigneeId == k.Id);
                var kapsam = k.Yonetici ? KapsamdakiAtamalar(r, k) : [];
                if (benim is null && kapsam.Count == 0 && !(k.Yonetim || r.CreatedById == k.Id && k.Yonetici)) continue;

                // Öğretim üyesi (ve kendisine de atanmış yöneticiler) için kişisel durum; yöneticiler için talep durumu
                var kisisel = benim is not null && !k.Yonetici;
                kapsam = kapsam.Where(DocumentStatusService.Sayilir).ToList();
                var durum = kisisel ? DocumentStatusService.Hesapla(benim!, simdi) : DocumentStatusService.TalepDurumu(r, kapsam, simdi);
                var sonTarih = kisisel ? benim!.EffectiveDueDate : r.DueDate;
                if (sonTarih < bas || r.StartDate > bit) continue;
                int yuklenen = kapsam.Count(a => a.Files.Count > 0);
                sonuc.Add(new
                {
                    r.Id, AtamaId = benim?.Id, r.Title, r.CriterionNo, CriterionName = MudekOlcutleri.Liste.GetValueOrDefault(r.CriterionNo),
                    r.StartDate, DueDate = sonTarih, OriginalDueDate = r.DueDate,
                    YaklasmaBaslangici = sonTarih - DocumentStatusService.YaklasmaEsigi,
                    Durum = durum, Kisisel = kisisel,
                    Toplam = kapsam.Count, Yuklenen = yuklenen,
                    Geciken = kapsam.Count(a => DocumentStatusService.Hesapla(a, simdi).Kod == DocumentStatusService.Gecikti)
                });
            }

            // MÜDEK ziyareti / ÖDR son tarihleri takvimde referans çizgisi olarak gösterilir
            var kilometreTaslari = await db.CalendarEvents.AsNoTracking()
                .Where(e => (e.Type == "MÜDEK Ziyareti" || e.Type == "Son Tarih") && e.StartDate >= bas && e.StartDate <= bit)
                .OrderBy(e => e.StartDate).Select(e => new { e.Id, e.Title, e.Type, e.StartDate }).ToListAsync();

            return Results.Ok(new
            {
                Simdi = simdi, YaklasmaGunu = DocumentStatusService.YaklasmaEsigi.TotalDays,
                Talepler = sonuc, KilometreTaslari = kilometreTaslari
            });
        });

        // MÜDEK kuralı: her ölçüt için kanıt toplanmalıdır. Ölçüt bazında kanıt kapsamı (yöneticiler).
        g.MapGet("/coverage", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var simdi = DateTime.UtcNow;
            var talepler = await db.DocumentRequests.AsNoTracking()
                .Include(r => r.Assignments).ThenInclude(a => a.Files)
                .Include(r => r.Assignments).ThenInclude(a => a.Assignee)
                .AsSplitQuery().ToListAsync();

            var sonuc = MudekOlcutleri.Liste.Select(o =>
            {
                var ilgili = talepler.Where(r => r.CriterionNo == o.Key).ToList();
                var atamalar = ilgili.SelectMany(r => KapsamdakiAtamalar(r, k)).Where(DocumentStatusService.Sayilir).ToList();
                var kodlar = atamalar.Select(a => DocumentStatusService.Hesapla(a, simdi).Kod).ToList();
                int teslim = kodlar.Count(c => c is DocumentStatusService.Yuklendi or DocumentStatusService.GecYuklendi or DocumentStatusService.Onaylandi);
                int onayli = kodlar.Count(c => c == DocumentStatusService.Onaylandi);
                int geciken = kodlar.Count(c => c == DocumentStatusService.Gecikti);
                string seviye = ilgili.Count == 0 ? "yok" : atamalar.Count == 0 ? "yok" : geciken > 0 ? "risk" : teslim == atamalar.Count ? "tam" : "devam";
                return new
                {
                    No = o.Key, Ad = o.Value, TalepSayisi = ilgili.Count, Atama = atamalar.Count, Teslim = teslim, Onayli = onayli, Geciken = geciken,
                    Oran = atamalar.Count == 0 ? 0 : Math.Round(teslim * 100.0 / atamalar.Count),
                    Seviye = seviye,
                    SonrakiSonTarih = ilgili.Where(r => r.DueDate >= simdi).OrderBy(r => r.DueDate).Select(r => (DateTime?)r.DueDate).FirstOrDefault()
                };
            });
            return Results.Ok(sonuc);
        }).RequireAuthorization(Politikalar.Yonetici);
    }

    /// <summary>
    /// MÜDEK kuralı: kanıtların değerlendirme takımı ziyaretinden önce hazır olması gerekir.
    /// Son tarih planlanmış bir MÜDEK ziyaretinden sonraya düşüyorsa uyarı döner (engellemez; ziyaret sonrası
    /// düzeltme/yanıt kanıtları için bilinçli olarak sonraki tarih seçilebilir).
    /// </summary>
    private static async Task<string?> MudekZiyaretUyarisi(AppDbContext db, DateTime sonTarih)
    {
        var simdi = DateTime.UtcNow;
        var ziyaret = await db.CalendarEvents.AsNoTracking()
            .Where(e => e.Type == "MÜDEK Ziyareti" && e.StartDate >= simdi && e.StartDate < sonTarih)
            .OrderBy(e => e.StartDate).FirstOrDefaultAsync();
        return ziyaret is null ? null
            : $"Uyarı: Son tarih, {TrSaat(ziyaret.StartDate)} tarihli \"{ziyaret.Title}\" etkinliğinden sonra. MÜDEK kanıtlarının ziyaret öncesinde hazır olması beklenir.";
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    /// <summary>Bölüm başkanı yalnızca kendi bölümündeki atamaları görür; yönetim hepsini.</summary>
    private static List<DocumentAssignment> KapsamdakiAtamalar(DocumentRequest r, OturumKullanicisi k) =>
        k.Yonetim ? r.Assignments : r.Assignments.Where(a => a.Assignee?.DepartmentId == k.BolumId || a.AssigneeId == k.Id).ToList();

    private static object AtamaDto(DocumentAssignment a, DateTime simdi)
    {
        var d = DocumentStatusService.Hesapla(a, simdi);
        var r = a.DocumentRequest!;
        return new
        {
            a.Id, RequestId = r.Id, r.Title, r.Description, r.CriterionNo, CriterionName = MudekOlcutleri.Liste.GetValueOrDefault(r.CriterionNo),
            r.StartDate, DueDate = a.EffectiveDueDate, OriginalDueDate = r.DueDate, Uzatildi = a.ExtendedDueDate.HasValue,
            CreatedBy = r.CreatedBy?.DisplayName,
            Assignee = new { a.AssigneeId, Ad = a.Assignee?.DisplayName, Bolum = a.Assignee?.Department?.Name },
            Durum = d,
            a.ReviewStatus, a.ReviewNote, a.ReviewedAt,
            Dosyalar = a.Files.OrderByDescending(f => f.Version).Select(f => new { f.Id, f.Version, f.OriginalName, f.Size, f.UploadedAt, f.Note, f.ContentType })
        };
    }

    private static Task<DocumentAssignment?> AtamaGetir(AppDbContext db, int id) =>
        db.DocumentAssignments
            .Include(a => a.DocumentRequest)
            .Include(a => a.Files)
            .Include(a => a.Assignee)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Id == id);

    /// <param name="mevcutAcilis">İstekte açılış tarihi yoksa kullanılacak açılış (yeni talepte şimdi, güncellemede kayıtlı değer).</param>
    private static string? TalepDogrula(TalepIstegi req, bool yeni, DateTime mevcutAcilis)
    {
        var hata = Hata.Ilk(Hata.Zorunlu(req.Title, "Başlık", 200), Hata.Uzunluk(req.Description, "Açıklama", 2000));
        if (hata != null) return hata;
        if (!MudekOlcutleri.Gecerli(req.CriterionNo)) return "Geçerli bir MÜDEK ölçütü seçin.";
        if (req.DueDate is null) return "Son yükleme tarihi zorunludur.";
        var son = Utc(req.DueDate.Value);
        if (yeni && son <= DateTime.UtcNow) return "Son yükleme tarihi ileri bir tarih olmalıdır.";
        var acilis = req.StartDate.HasValue ? Utc(req.StartDate.Value) : mevcutAcilis;
        if (acilis >= son) return "Yükleme açılış tarihi son tarihten önce olmalıdır.";
        // MÜDEK kanıt toplama kuralı: öğretim üyesine makul hazırlık süresi tanınmalıdır
        if (son - acilis < DocumentStatusService.EnKisaPencere)
            return $"Yükleme penceresi (açılış - son tarih arası) en az {DocumentStatusService.EnKisaPencere.TotalDays:0} gün olmalıdır.";
        return null;
    }

    /// <summary>
    /// İstekteki kişi ve bölümlerden atanacak kullanıcı kimliklerini çıkarır.
    /// Geçersiz/pasif kişi varsa sessizce atlamak yerine adıyla hata döner; yetki dışı seçimde Yasak=true döner.
    /// </summary>
    private static async Task<(List<int> Kisiler, string? Hata, bool Yasak)> AtanacakKisiler(TalepIstegi req, AppDbContext db, OturumKullanicisi k)
    {
        var kimlikler = (req.AssigneeIds ?? []).Distinct().ToList();
        var bolumler = (req.DepartmentIds ?? []).Distinct().ToList();

        var secilen = await db.Users.Where(u => kimlikler.Contains(u.Id)).Select(u => new { u.Id, u.DepartmentId, u.IsActive, u.FullName }).ToListAsync();
        var bulunamayan = kimlikler.Except(secilen.Select(x => x.Id)).ToList();
        if (bulunamayan.Count > 0) return ([], $"Seçilen kişilerden {bulunamayan.Count} tanesi bulunamadı. Sayfayı yenileyip tekrar deneyin.", false);
        var pasif = secilen.Where(x => !x.IsActive).Select(x => x.FullName).ToList();
        if (pasif.Count > 0) return ([], $"Pasif hesaplara belge atanamaz: {string.Join(", ", pasif)}.", false);
        if (bolumler.Count > 0 && await db.Departments.CountAsync(d => bolumler.Contains(d.Id)) != bolumler.Count)
            return ([], "Seçilen bölümlerden biri bulunamadı.", false);
        if (!k.Yonetim && (secilen.Any(x => x.DepartmentId != k.BolumId) || bolumler.Any(b => b != k.BolumId)))
            return ([], "Yalnızca kendi bölümünüzdeki öğretim üyelerine belge talebi açabilirsiniz.", true);

        var bolumKisileri = await db.Users
            .Where(u => u.IsActive && u.DepartmentId != null && bolumler.Contains(u.DepartmentId.Value) && u.Role == Roller.OgretimUyesi)
            .Select(u => u.Id).ToListAsync();
        return (secilen.Select(x => x.Id).Union(bolumKisileri).ToList(), null, false);
    }

    private static void BelgeTalebiBildir(BildirimServisi bildirim, DocumentRequest t, IEnumerable<int> kisiler)
    {
        var acilis = t.StartDate > DateTime.UtcNow ? $" Yükleme {TrSaat(t.StartDate)} tarihinde açılacak." : "";
        bildirim.Gonder(kisiler, "Yeni belge talebi",
            $"\"{t.Title}\" ({MudekOlcutleri.Liste.GetValueOrDefault(t.CriterionNo)}) için son yükleme tarihi: {TrSaat(t.DueDate)}.{acilis}",
            "belgelerim", $"talep:{t.Id}");
    }

    /// <summary>Süresi geçtikten sonra revizyon istenirse öğretim üyesine tanınan düzeltme süresi (gün).</summary>
    public const int RevizyonSuresiGun = 7;

    private static async Task<List<DocumentFile>> ArsivSorgusu(AppDbContext db, OturumKullanicisi k, int? criterion, int? departmentId, int? requestId)
    {
        var q = db.DocumentFiles.AsNoTracking()
            .Include(f => f.Assignment).ThenInclude(a => a!.DocumentRequest)
            .Include(f => f.Assignment).ThenInclude(a => a!.Assignee).ThenInclude(u => u!.Department)
            .AsQueryable();
        if (criterion.HasValue) q = q.Where(f => f.Assignment!.DocumentRequest!.CriterionNo == criterion);
        if (requestId.HasValue) q = q.Where(f => f.Assignment!.DocumentRequestId == requestId);
        if (!k.Yonetim) q = q.Where(f => f.Assignment!.Assignee!.DepartmentId == k.BolumId);
        else if (departmentId.HasValue) q = q.Where(f => f.Assignment!.Assignee!.DepartmentId == departmentId);

        var hepsi = await q.ToListAsync();
        // Her atamanın yalnızca en güncel sürümü arşivde gösterilir
        return hepsi.GroupBy(f => f.AssignmentId)
            .Select(gr => gr.OrderByDescending(f => f.Version).First())
            .OrderBy(f => f.Assignment!.DocumentRequest!.CriterionNo)
            .ThenBy(f => f.Assignment!.DocumentRequest!.Title)
            .ThenBy(f => f.Assignment!.Assignee?.FullName)
            .ToList();
    }

    public static DateTime Utc(DateTime d) => d.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d, DateTimeKind.Utc)
    };

    // Türkiye 2016dan beri sabit UTC+3 kullanır; saat dilimi verisi olmayan sunucularda (ör. küçük Linux konteynerleri) buna düşülür.
    private static readonly TimeZoneInfo TrSaatDilimi = SaatDilimiBul();

    private static TimeZoneInfo SaatDilimiBul()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz)) return tz;
        return TimeZoneInfo.CreateCustomTimeZone("TR+3", TimeSpan.FromHours(3), "Türkiye (UTC+3)", "Türkiye (UTC+3)");
    }

    public static string TrSaat(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(Utc(utc), TrSaatDilimi).ToString("dd.MM.yyyy HH:mm");

    private static readonly Dictionary<char, char> TrAscii = new()
    {
        ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u',
        ['Ç'] = 'C', ['Ğ'] = 'G', ['İ'] = 'I', ['Ö'] = 'O', ['Ş'] = 'S', ['Ü'] = 'U'
    };

    /// <summary>ZIP içi dosya adı: Türkçe karakterler ASCII'ye çevrilir (eski Windows Gezgini uyumluluğu).</summary>
    private static string Temiz(string s)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        var t = new string(s.Select(c => TrAscii.TryGetValue(c, out var a) ? a : c)
            .Select(c => gecersiz.Contains(c) || c == '/' || c == '\\' || c > 127 ? '_' : c).ToArray()).Trim();
        return t.Length > 80 ? t[..80] : t;
    }

    public static string Csv(object? v)
    {
        var s = v?.ToString() ?? "";
        // Excel formül enjeksiyonuna karşı koruma
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public static IResult CsvSonuc(StringBuilder sb, string ad)
    {
        var bom = Encoding.UTF8.GetPreamble();
        var govde = Encoding.UTF8.GetBytes(sb.ToString());
        return Results.File(bom.Concat(govde).ToArray(), "text/csv; charset=utf-8", $"{ad}_{DateTime.Now:yyyyMMdd}.csv");
    }
}
