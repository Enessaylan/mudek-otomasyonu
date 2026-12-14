using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>Haftalık ders programı (derslik / öğretim üyesi çakışma kontrolü) ve fakülte takvimi.</summary>
public static class ScheduleEndpoints
{
    public record DersProgramiIstegi(int DepartmentId, string? Semester, string? CourseCode, string? CourseName, string? CourseType,
        int? InstructorId, string? Room, int DayOfWeek, string? StartTime, string? EndTime, int ClassYear);
    public record EtkinlikIstegi(string? Title, string? Type, DateTime? StartDate, DateTime? EndDate, string? Location, string? Description);

    public static void MapScheduleEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("").RequireAuthorization();

        // ---------------- Ders programı ----------------
        g.MapGet("/schedule", async (HttpContext ctx, AppDbContext db, int? departmentId, string? semester, bool? mine) =>
        {
            var k = ctx.Kullanici();
            var q = db.ScheduleEntries.AsNoTracking().Include(s => s.Department).Include(s => s.Instructor).AsQueryable();
            if (mine == true) q = q.Where(s => s.InstructorId == k.Id);
            else if (departmentId.HasValue) q = q.Where(s => s.DepartmentId == departmentId);
            if (!string.IsNullOrWhiteSpace(semester)) q = q.Where(s => s.Semester == semester);
            var liste = await q.ToListAsync();
            var donemler = await db.ScheduleEntries.Select(s => s.Semester).Distinct().ToListAsync();
            return Results.Ok(new
            {
                Donemler = donemler.OrderDescending(),
                Dersler = liste.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).Select(s => new
                {
                    s.Id, s.DepartmentId, DepartmentName = s.Department?.Name, DepartmentCode = s.Department?.Code, s.Semester, s.CourseCode, s.CourseName,
                    s.CourseType, s.InstructorId, Instructor = s.Instructor?.DisplayName, s.Room, s.DayOfWeek, s.StartTime, s.EndTime, s.ClassYear,
                    Duzenleyebilir = k.Yonetim || (k.BolumBaskani && s.DepartmentId == k.BolumId)
                })
            });
        });

        g.MapPost("/schedule", async (DersProgramiIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            if (!k.Yonetim && !(k.BolumBaskani && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await ProgramDogrula(req, db, null);
            if (hata != null) return Hata.Mesaj(hata);
            var s = new ScheduleEntry();
            ProgramAta(s, req);
            db.ScheduleEntries.Add(s);
            await db.SaveChangesAsync();
            audit.Kaydet("Ders programına ekledi", "Ders Programı", s.Id, $"{s.CourseCode} {Gun(s.DayOfWeek)} {s.StartTime}-{s.EndTime} {s.Room}");
            await db.SaveChangesAsync();
            return Results.Ok(new { s.Id });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapPut("/schedule/{id:int}", async (int id, DersProgramiIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var s = await db.ScheduleEntries.FindAsync(id);
            if (s is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && s.DepartmentId == k.BolumId && req.DepartmentId == k.BolumId)) return Hata.Yasak();
            var hata = await ProgramDogrula(req, db, id);
            if (hata != null) return Hata.Mesaj(hata);
            ProgramAta(s, req);
            audit.Kaydet("Ders programını güncelledi", "Ders Programı", s.Id, $"{s.CourseCode} {Gun(s.DayOfWeek)} {s.StartTime}-{s.EndTime} {s.Room}");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Ders programı güncellendi." });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/schedule/{id:int}", async (int id, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var s = await db.ScheduleEntries.FindAsync(id);
            if (s is null) return Hata.Bulunamadi();
            if (!k.Yonetim && !(k.BolumBaskani && s.DepartmentId == k.BolumId)) return Hata.Yasak();
            db.ScheduleEntries.Remove(s);
            audit.Kaydet("Ders programından sildi", "Ders Programı", s.Id, s.CourseCode);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Ders programdan kaldırıldı." });
        }).RequireAuthorization(Politikalar.Yonetici);

        // ---------------- Takvim ----------------
        g.MapGet("/events", async (HttpContext ctx, AppDbContext db, DateTime? from, DateTime? to) =>
        {
            var k = ctx.Kullanici();
            var bas = from.HasValue ? DocumentEndpoints.Utc(from.Value) : DateTime.UtcNow.Date.AddDays(-30);
            var bit = to.HasValue ? DocumentEndpoints.Utc(to.Value) : DateTime.UtcNow.Date.AddDays(180);
            var etkinlikler = await db.CalendarEvents.AsNoTracking()
                .Where(e => (e.EndDate ?? e.StartDate) >= bas && e.StartDate <= bit).OrderBy(e => e.StartDate).ToListAsync();

            // Belge son tarihleri de takvimde otomatik görünür
            var belgeQ = db.DocumentRequests.AsNoTracking().Where(r => r.DueDate >= bas && r.DueDate <= bit);
            if (!k.Yonetici) belgeQ = belgeQ.Where(r => r.Assignments.Any(a => a.AssigneeId == k.Id));
            else if (!k.Yonetim) belgeQ = belgeQ.Where(r => r.Assignments.Any(a => a.Assignee!.DepartmentId == k.BolumId) || r.CreatedById == k.Id);
            var belgeler = await belgeQ.Select(r => new { r.Id, r.Title, r.DueDate, r.CriterionNo }).ToListAsync();

            var sonuc = etkinlikler.Select(e => new
            {
                Kaynak = "etkinlik", e.Id, e.Title, e.Type, e.StartDate, e.EndDate, e.Location, e.Description,
                Silinebilir = k.Yonetim || e.CreatedById == k.Id
            }).Concat(belgeler.Select(b => new
            {
                Kaynak = "belge", b.Id, Title = "Belge son tarihi: " + b.Title, Type = "Son Tarih", StartDate = b.DueDate, EndDate = (DateTime?)null,
                Location = (string?)null, Description = (string?)MudekOlcutleri.Liste.GetValueOrDefault(b.CriterionNo), Silinebilir = false
            })).OrderBy(x => x.StartDate);
            return Results.Ok(sonuc);
        });

        g.MapPost("/events", async (EtkinlikIstegi req, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var hata = Hata.Ilk(Hata.Zorunlu(req.Title, "Başlık", 200), Hata.Uzunluk(req.Location, "Yer", 150), Hata.Uzunluk(req.Description, "Açıklama", 1000));
            if (hata != null) return Hata.Mesaj(hata);
            if (string.IsNullOrEmpty(req.Type) || !Kategoriler.Etkinlik.Contains(req.Type)) return Hata.Mesaj("Geçerli bir etkinlik türü seçin.");
            if (req.StartDate is null) return Hata.Mesaj("Başlangıç tarihi zorunludur.");
            var bas = DocumentEndpoints.Utc(req.StartDate.Value);
            DateTime? bit = req.EndDate.HasValue ? DocumentEndpoints.Utc(req.EndDate.Value) : null;
            if (bit.HasValue && bit < bas) return Hata.Mesaj("Bitiş tarihi başlangıçtan önce olamaz.");
            var e = new CalendarEvent
            {
                Title = req.Title!.Trim(), Type = req.Type, StartDate = bas, EndDate = bit,
                Location = req.Location?.Trim(), Description = req.Description?.Trim(), CreatedById = k.Id
            };
            db.CalendarEvents.Add(e);
            await db.SaveChangesAsync();
            audit.Kaydet("Takvime etkinlik ekledi", "Takvim", e.Id, e.Title);
            await db.SaveChangesAsync();
            return Results.Ok(new { e.Id });
        }).RequireAuthorization(Politikalar.Yonetici);

        g.MapDelete("/events/{id:int}", async (int id, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            var e = await db.CalendarEvents.FindAsync(id);
            if (e is null) return Hata.Bulunamadi();
            if (!k.Yonetim && e.CreatedById != k.Id) return Hata.Yasak();
            db.CalendarEvents.Remove(e);
            audit.Kaydet("Takvimden etkinlik sildi", "Takvim", e.Id, e.Title);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Etkinlik silindi." });
        }).RequireAuthorization(Politikalar.Yonetici);
    }

    public static string Gun(int g) => g switch { 1 => "Pazartesi", 2 => "Salı", 3 => "Çarşamba", 4 => "Perşembe", 5 => "Cuma", 6 => "Cumartesi", 7 => "Pazar", _ => "?" };

    private static bool SaatGecerli(string? s, out TimeOnly t) =>
        TimeOnly.TryParseExact(s ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

    private static async Task<string?> ProgramDogrula(DersProgramiIstegi r, AppDbContext db, int? id)
    {
        var hata = Hata.Ilk(Hata.Zorunlu(r.Semester, "Dönem", 50), Hata.Zorunlu(r.CourseCode, "Ders kodu", 20),
            Hata.Zorunlu(r.CourseName, "Ders adı", 150), Hata.Zorunlu(r.Room, "Derslik", 80));
        if (hata != null) return hata;
        if (string.IsNullOrEmpty(r.CourseType) || !Kategoriler.DersTuru.Contains(r.CourseType)) return "Geçerli bir ders türü seçin.";
        if (r.DayOfWeek is < 1 or > 6) return "Geçerli bir gün seçin.";
        if (r.ClassYear is < 1 or > 4) return "Sınıf 1-4 arasında olmalıdır.";
        if (!SaatGecerli(r.StartTime, out var bas) || !SaatGecerli(r.EndTime, out var bit)) return "Saatler SS:dd biçiminde olmalıdır.";
        if (bit <= bas) return "Bitiş saati başlangıç saatinden sonra olmalıdır.";
        if (!await db.Departments.AnyAsync(d => d.Id == r.DepartmentId)) return "Bölüm bulunamadı.";
        if (r.InstructorId.HasValue && !await db.Users.AnyAsync(u => u.Id == r.InstructorId && u.IsActive)) return "Öğretim üyesi bulunamadı.";

        // Çakışma kontrolü: aynı dönem + aynı gün + saat aralığı kesişiyor + (aynı derslik veya aynı hoca)
        var room = r.Room!.Trim();
        var adaylar = await db.ScheduleEntries.AsNoTracking().Include(s => s.Instructor)
            .Where(s => s.Id != id && s.DayOfWeek == r.DayOfWeek)
            .ToListAsync();
        // Dönem ve derslik adları büyük/küçük harf ve Türkçe karakterden bağımsız karşılaştırılır ("AMFI-1" = "Amfi-1")
        adaylar = adaylar.Where(s => Metin.Esit(s.Semester, r.Semester)).ToList();
        foreach (var s in adaylar)
        {
            if (!SaatGecerli(s.StartTime, out var sb) || !SaatGecerli(s.EndTime, out var se)) continue;
            bool kesisiyor = bas < se && sb < bit;
            if (!kesisiyor) continue;
            if (Metin.Esit(s.Room, room))
                return $"Derslik çakışması: {room} {Gun(s.DayOfWeek)} {s.StartTime}-{s.EndTime} saatlerinde {s.CourseCode} dersi için dolu.";
            if (r.InstructorId.HasValue && s.InstructorId == r.InstructorId)
                return $"Öğretim üyesi çakışması: {s.Instructor?.DisplayName} aynı saatte {s.CourseCode} dersini veriyor.";
        }
        return null;
    }

    private static void ProgramAta(ScheduleEntry s, DersProgramiIstegi r)
    {
        s.DepartmentId = r.DepartmentId; s.Semester = r.Semester!.Trim(); s.CourseCode = r.CourseCode!.Trim().ToUpperInvariant();
        s.CourseName = r.CourseName!.Trim(); s.CourseType = r.CourseType!; s.InstructorId = r.InstructorId; s.Room = r.Room!.Trim();
        s.DayOfWeek = r.DayOfWeek; s.StartTime = r.StartTime!; s.EndTime = r.EndTime!; s.ClassYear = r.ClassYear;
    }
}
