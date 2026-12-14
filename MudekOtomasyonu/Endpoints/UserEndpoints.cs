using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

public static class UserEndpoints
{
    public record KullaniciIstegi(string? FullName, string? Title, string? Email, string? Role, int? DepartmentId, bool? IsActive, string? Sifre);
    public record BolumIstegi(string? Name, string? Code, int StudentQuota);
    public record SifreSifirlaIstegi(string? YeniSifre);

    private static readonly PasswordHasher<User> Hasher = new();

    public static void MapUserEndpoints(this RouteGroupBuilder api)
    {
        // Atama listeleri için: yöneticiler kullanıcıların kısa listesini görebilir
        api.MapGet("/users/lookup", async (HttpContext ctx, AppDbContext db, int? departmentId) =>
        {
            var k = ctx.Kullanici();
            var q = db.Users.Where(u => u.IsActive);
            if (!k.Yonetim) q = q.Where(u => u.DepartmentId == k.BolumId);
            else if (departmentId.HasValue) q = q.Where(u => u.DepartmentId == departmentId);
            var liste = await q.Include(u => u.Department).OrderBy(u => u.FullName).ToListAsync();
            return Results.Ok(liste.Select(u => new { u.Id, u.DisplayName, u.Role, RolAdi = Roller.Ad(u.Role), u.DepartmentId, DepartmentName = u.Department?.Name }));
        }).RequireAuthorization(Politikalar.Yonetici);

        var g = api.MapGroup("/users").RequireAuthorization(Politikalar.Yonetim);

        g.MapGet("/", async (AppDbContext db) =>
        {
            var liste = await db.Users.Include(u => u.Department).OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync();
            return Results.Ok(liste.Select(AuthEndpoints.KullaniciDto));
        });

        g.MapPost("/", async (KullaniciIstegi req, AppDbContext db, AuditService audit) =>
        {
            var hata = await Dogrula(req, db, null);
            hata ??= AuthEndpoints.SifreKurali(req.Sifre, req.Role);
            if (hata != null) return Hata.Mesaj(hata);

            var u = new User
            {
                FullName = req.FullName!.Trim(), Title = req.Title?.Trim() ?? "", Email = req.Email!.Trim().ToLowerInvariant(),
                Role = req.Role!, DepartmentId = Roller.YonetimMi(req.Role) ? null : req.DepartmentId,
                IsActive = req.IsActive ?? true, MustChangePassword = true
            };
            u.PasswordHash = Hasher.HashPassword(u, req.Sifre!);
            db.Users.Add(u);
            await db.SaveChangesAsync();
            audit.Kaydet("Kullanıcı oluşturdu", "Kullanıcı", u.Id, $"{u.DisplayName} ({Roller.Ad(u.Role)})");
            await db.SaveChangesAsync();
            return Results.Ok(new { u.Id });
        });

        g.MapPut("/{id:int}", async (int id, KullaniciIstegi req, AppDbContext db, AuditService audit, HttpContext ctx) =>
        {
            var u = await db.Users.FindAsync(id);
            if (u is null) return Hata.Bulunamadi();
            var hata = await Dogrula(req, db, id);
            if (hata != null) return Hata.Mesaj(hata);
            var k = ctx.Kullanici();
            if (k.Id == id && (req.IsActive == false || req.Role != u.Role))
                return Hata.Mesaj("Kendi hesabınızın rolünü değiştiremez veya pasif edemezsiniz.");

            u.FullName = req.FullName!.Trim();
            u.Title = req.Title?.Trim() ?? "";
            u.Email = req.Email!.Trim().ToLowerInvariant();
            u.Role = req.Role!;
            u.DepartmentId = Roller.YonetimMi(req.Role) ? null : req.DepartmentId;
            u.IsActive = req.IsActive ?? u.IsActive;
            if (!u.IsActive) u.SecurityStamp = Guid.NewGuid().ToString("N");
            audit.Kaydet("Kullanıcı güncelledi", "Kullanıcı", u.Id, u.DisplayName);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Kullanıcı güncellendi." });
        });

        // Kalıcı silme yalnızca hiç kaydı olmayan hesaplar içindir (yanlış / deneme amaçlı açılmış hesaplar).
        // Belgesi, belge talebi, ataması veya ihtiyaç talebi olan kişi silinirse MÜDEK kanıt geçmişi bozulur:
        // bu hesaplar pasif yapılır (giriş yapamaz, listelerde görünmez, geçmiş kayıtları korunur).
        g.MapDelete("/{id:int}", async (int id, HttpContext ctx, AppDbContext db, AuditService audit) =>
        {
            var k = ctx.Kullanici();
            if (k.Id == id) return Hata.Mesaj("Kendi hesabınızı silemezsiniz.");
            var u = await db.Users.FindAsync(id);
            if (u is null) return Hata.Bulunamadi();

            var kayitlar = new List<string>();
            if (await db.DocumentAssignments.AnyAsync(a => a.AssigneeId == id)) kayitlar.Add("belge görevi");
            if (await db.DocumentFiles.AnyAsync(f => f.UploadedById == id)) kayitlar.Add("yüklenmiş belge");
            if (await db.DocumentRequests.AnyAsync(r => r.CreatedById == id)) kayitlar.Add("açtığı belge talebi");
            if (await db.NeedRequests.AnyAsync(n => n.RequestedById == id || n.DecidedById == id)) kayitlar.Add("ihtiyaç talebi / kararı");
            if (await db.Expenses.AnyAsync(e => e.CreatedById == id)) kayitlar.Add("gider kaydı");
            if (await db.DocumentAssignments.AnyAsync(a => a.ReviewedById == id)) kayitlar.Add("belge incelemesi");
            if (kayitlar.Count > 0)
                return Hata.Mesaj($"Bu kullanıcının sistemde kayıtları var ({string.Join(", ", kayitlar)}). " +
                                  "MÜDEK kanıt geçmişi korunmalı olduğundan silinemez; bunun yerine hesabı pasif yapın.", 409);

            // Ders programındaki derslerinde öğretim üyesi alanı boşaltılır, bildirimleri silinir
            await db.ScheduleEntries.Where(s => s.InstructorId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.InstructorId, (int?)null));
            db.Users.Remove(u);
            audit.Kaydet("Kullanıcı sildi", "Kullanıcı", id, $"{u.DisplayName} ({u.Email})");
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = $"{u.DisplayName} kalıcı olarak silindi." });
        });

        g.MapPost("/{id:int}/reset-password", async (int id, SifreSifirlaIstegi req, AppDbContext db, AuditService audit) =>
        {
            var u = await db.Users.FindAsync(id);
            if (u is null) return Hata.Bulunamadi();
            var hata = AuthEndpoints.SifreKurali(req.YeniSifre, u.Role);
            if (hata != null) return Hata.Mesaj(hata);
            u.PasswordHash = Hasher.HashPassword(u, req.YeniSifre!);
            u.MustChangePassword = true;
            u.SecurityStamp = Guid.NewGuid().ToString("N");   // eski oturumlar sonlanır
            u.FailedLoginCount = 0; u.LockoutEnd = null;
            audit.Kaydet("Şifre sıfırladı", "Kullanıcı", u.Id, u.DisplayName);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Şifre sıfırlandı. Kullanıcı ilk girişte şifresini değiştirmelidir." });
        });

        // ---------- Bölümler ----------
        var d = api.MapGroup("/departments").RequireAuthorization(Politikalar.Yonetim);

        d.MapPost("/", async (BolumIstegi req, AppDbContext db, AuditService audit) =>
        {
            var hata = await BolumDogrula(req, db, null);
            if (hata != null) return Hata.Mesaj(hata);
            var b = new Department { Name = req.Name!.Trim(), Code = req.Code!.Trim().ToUpperInvariant(), StudentQuota = req.StudentQuota };
            db.Departments.Add(b);
            await db.SaveChangesAsync();
            audit.Kaydet("Bölüm ekledi", "Bölüm", b.Id, b.Name);
            await db.SaveChangesAsync();
            return Results.Ok(new { b.Id });
        });

        d.MapPut("/{id:int}", async (int id, BolumIstegi req, AppDbContext db, AuditService audit) =>
        {
            var b = await db.Departments.FindAsync(id);
            if (b is null) return Hata.Bulunamadi();
            var hata = await BolumDogrula(req, db, id);
            if (hata != null) return Hata.Mesaj(hata);
            b.Name = req.Name!.Trim();
            b.Code = req.Code!.Trim().ToUpperInvariant();
            b.StudentQuota = req.StudentQuota;
            audit.Kaydet("Bölüm güncelledi", "Bölüm", b.Id, b.Name);
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Bölüm güncellendi." });
        });

        // ---------- İşlem geçmişi ----------
        api.MapGet("/audit", async (AppDbContext db, int? sayfa) =>
        {
            int s = Math.Max(1, sayfa ?? 1);
            const int boyut = 50;
            var toplam = await db.AuditLogs.CountAsync();
            var kayitlar = await db.AuditLogs.OrderByDescending(a => a.Id).Skip((s - 1) * boyut).Take(boyut).ToListAsync();
            return Results.Ok(new { toplam, sayfa = s, sayfaBoyutu = boyut, kayitlar });
        }).RequireAuthorization(Politikalar.Yonetim);
    }

    private static async Task<string?> Dogrula(KullaniciIstegi req, AppDbContext db, int? id)
    {
        var hata = Hata.Ilk(
            Hata.Zorunlu(req.FullName, "Ad Soyad", 150),
            Hata.Uzunluk(req.Title, "Unvan", 50),
            Hata.Zorunlu(req.Email, "E-posta", 200));
        if (hata != null) return hata;
        var email = req.Email!.Trim().ToLowerInvariant();
        if (!System.Net.Mail.MailAddress.TryCreate(email, out _)) return "Geçerli bir e-posta adresi girin.";
        if (string.IsNullOrEmpty(req.Role) || !Roller.Tumu.Contains(req.Role)) return "Geçerli bir rol seçin.";
        if (!Roller.YonetimMi(req.Role))
        {
            if (req.DepartmentId is null) return "Bölüm başkanı ve öğretim üyeleri için bölüm seçilmelidir.";
            if (!await db.Departments.AnyAsync(x => x.Id == req.DepartmentId)) return "Seçilen bölüm bulunamadı.";
        }
        if (await db.Users.AnyAsync(x => x.Email == email && x.Id != id)) return "Bu e-posta adresi başka bir kullanıcıya ait.";
        return null;
    }

    private static async Task<string?> BolumDogrula(BolumIstegi req, AppDbContext db, int? id)
    {
        var hata = Hata.Ilk(Hata.Zorunlu(req.Name, "Bölüm adı", 150), Hata.Zorunlu(req.Code, "Bölüm kodu", 10));
        if (hata != null) return hata;
        if (req.StudentQuota < 0 || req.StudentQuota > 10000) return "Kontenjan 0-10000 arasında olmalıdır.";
        var kod = req.Code!.Trim().ToUpperInvariant();
        if (await db.Departments.AnyAsync(x => x.Code == kod && x.Id != id)) return "Bu bölüm kodu zaten kullanılıyor.";
        return null;
    }
}
