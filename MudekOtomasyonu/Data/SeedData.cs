using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Models;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Data;

/// <summary>
/// Veritabanını oluşturur ve ilk verileri yükler.
/// - Her ortamda: hiç kullanıcı yoksa yapılandırmadaki yönetici hesabı (Seed:AdminEmail / Seed:AdminPassword) oluşturulur.
/// - Seed:DemoData = true ise Teknoloji Fakültesi örnek verileri ve demo hesaplar (Seed:DemoPassword) yüklenir.
/// </summary>
public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var storage = scope.ServiceProvider.GetRequiredService<FileStorage>();
        var hasher = new PasswordHasher<User>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");

        await db.Database.EnsureCreatedAsync();
        await SemaGuncelle(db);

        if (await db.Users.AnyAsync()) return;

        if (config.GetValue<bool>("Seed:DemoData"))
        {
            var demoSifre = config["Seed:DemoPassword"];
            if (string.IsNullOrWhiteSpace(demoSifre))
                throw new InvalidOperationException("Seed:DemoData açık ancak Seed:DemoPassword tanımlı değil.");
            await DemoVeriYukle(db, hasher, storage, demoSifre);
            logger.LogInformation("Demo verileri yüklendi.");
            return;
        }

        var email = config["Seed:AdminEmail"];
        var sifre = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(sifre))
        {
            logger.LogWarning("Hiç kullanıcı yok ve Seed:AdminEmail / Seed:AdminPassword tanımlı değil. Giriş yapılamayacak.");
            return;
        }
        var admin = new User
        {
            FullName = "Sistem Yöneticisi", Title = "", Email = email.Trim().ToLowerInvariant(),
            Role = Roller.Dekan, MustChangePassword = true
        };
        admin.PasswordHash = hasher.HashPassword(admin, sifre);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("İlk yönetici hesabı oluşturuldu: {Email}", admin.Email);
    }

    private static async Task DemoVeriYukle(AppDbContext db, PasswordHasher<User> hasher, FileStorage storage, string sifre)
    {
        var simdi = DateTime.UtcNow;
        int yil = simdi.Year;
        string akademikYil = simdi.Month >= 9 ? $"{yil}-{yil + 1}" : $"{yil - 1}-{yil}";
        string donem = akademikYil + (simdi.Month >= 9 || simdi.Month == 1 ? " Güz" : " Bahar");

        // ---------- Bölümler ----------
        var bm = new Department { Name = "Bilgisayar Mühendisliği", Code = "BM", StudentQuota = 80 };
        var eem = new Department { Name = "Elektrik-Elektronik Mühendisliği", Code = "EEM", StudentQuota = 70 };
        var mak = new Department { Name = "Makine Mühendisliği", Code = "MAK", StudentQuota = 75 };
        var mek = new Department { Name = "Mekatronik Mühendisliği", Code = "MKT", StudentQuota = 60 };
        db.Departments.AddRange(bm, eem, mak, mek);
        await db.SaveChangesAsync();

        // ---------- Kullanıcılar ----------
        User K(string ad, string unvan, string email, string rol, Department? d)
        {
            var u = new User { FullName = ad, Title = unvan, Email = email, Role = rol, DepartmentId = d?.Id };
            u.PasswordHash = hasher.HashPassword(u, sifre);
            return u;
        }
        var rektor = K("Ahmet Yılmaz", "Prof. Dr.", "rektor@demo.edu.tr", Roller.Rektor, null);
        var dekan = K("Mehmet Kaya", "Prof. Dr.", "dekan@demo.edu.tr", Roller.Dekan, null);
        var bbBm = K("Ayşe Demir", "Prof. Dr.", "bb.bilgisayar@demo.edu.tr", Roller.BolumBaskani, bm);
        var bbEem = K("Hasan Çelik", "Prof. Dr.", "bb.elektrik@demo.edu.tr", Roller.BolumBaskani, eem);
        var h1 = K("Elif Şahin", "Doç. Dr.", "elif.sahin@demo.edu.tr", Roller.OgretimUyesi, bm);
        var h2 = K("Burak Arslan", "Dr. Öğr. Üyesi", "burak.arslan@demo.edu.tr", Roller.OgretimUyesi, bm);
        var h3 = K("Zeynep Koç", "Dr. Öğr. Üyesi", "zeynep.koc@demo.edu.tr", Roller.OgretimUyesi, bm);
        var h4 = K("Mustafa Öztürk", "Doç. Dr.", "mustafa.ozturk@demo.edu.tr", Roller.OgretimUyesi, eem);
        var h5 = K("Fatma Aydın", "Dr. Öğr. Üyesi", "fatma.aydin@demo.edu.tr", Roller.OgretimUyesi, mak);
        db.Users.AddRange(rektor, dekan, bbBm, bbEem, h1, h2, h3, h4, h5);
        await db.SaveChangesAsync();

        // ---------- Laboratuvar envanteri ve ders gereksinimleri ----------
        var inv1 = new LabInventory { DepartmentId = bm.Id, LabName = "Gömülü Sistemler ve IoT Atölyesi", ItemName = "STM32 ARM Deney Seti", Category = "Donanım/Teçhizat", ActiveCount = 18, FaultyCount = 4, UnitReplacementCost = 4200m, UnitRepairCost = 900m };
        var inv2 = new LabInventory { DepartmentId = bm.Id, LabName = "Merkezi Bilgisayar Lab-1", ItemName = "Yüksek Performanslı İş İstasyonu (RTX GPU)", Category = "Donanım/Teçhizat", ActiveCount = 30, FaultyCount = 2, IsSharedFaculty = true, UnitReplacementCost = 45000m };
        var inv3 = new LabInventory { DepartmentId = bm.Id, LabName = "Ağ ve Güvenlik Laboratuvarı", ItemName = "Yönetilebilir Switch / Router Seti", Category = "Donanım/Teçhizat", ActiveCount = 8, FaultyCount = 1, UnitReplacementCost = 18500m };
        var inv4 = new LabInventory { DepartmentId = eem.Id, LabName = "Elektronik Devreler Lab.", ItemName = "Dijital Osiloskop (100 MHz)", Category = "Donanım/Teçhizat", ActiveCount = 12, FaultyCount = 3, UnitReplacementCost = 27500m, UnitRepairCost = 3500m };
        var inv5 = new LabInventory { DepartmentId = mak.Id, LabName = "CNC ve İmalat Atölyesi", ItemName = "Masaüstü CNC Freze", Category = "Donanım/Teçhizat", ActiveCount = 4, FaultyCount = 1, UnitReplacementCost = 165000m };
        db.LabInventories.AddRange(inv1, inv2, inv3, inv4, inv5);
        await db.SaveChangesAsync();

        db.CourseRequirements.AddRange(
            new CourseRequirement { DepartmentId = bm.Id, CourseCode = "BM-304", CourseName = "Mikrodenetleyiciler", EnrolledStudents = 60, StudentsPerGroup = 2, InventoryId = inv1.Id },
            new CourseRequirement { DepartmentId = bm.Id, CourseCode = "BM-205", CourseName = "Nesneye Dayalı Programlama", EnrolledStudents = 58, StudentsPerGroup = 2, InventoryId = inv2.Id },
            new CourseRequirement { DepartmentId = bm.Id, CourseCode = "BM-401", CourseName = "Bilgisayar Ağları", EnrolledStudents = 45, StudentsPerGroup = 4, InventoryId = inv3.Id },
            new CourseRequirement { DepartmentId = eem.Id, CourseCode = "EEM-203", CourseName = "Elektronik Devreler I", EnrolledStudents = 64, StudentsPerGroup = 4, InventoryId = inv4.Id },
            new CourseRequirement { DepartmentId = mak.Id, CourseCode = "MAK-312", CourseName = "Bilgisayar Destekli İmalat", EnrolledStudents = 40, StudentsPerGroup = 8, SectionCount = 2, InventoryId = inv5.Id });
        await db.SaveChangesAsync();

        // ---------- Belge talepleri (farklı son tarih durumları) ----------
        DocumentRequest T(string baslik, string aciklama, int olcut, DateTime son, User[] kisiler, DateTime? acilis = null)
        {
            var t = new DocumentRequest
            {
                Title = baslik, Description = aciklama, CriterionNo = olcut, StartDate = acilis ?? simdi.Date.AddDays(-20), DueDate = son,
                AcademicYear = akademikYil, CreatedById = dekan.Id, CreatedAt = simdi.AddDays(-20)
            };
            foreach (var k in kisiler) t.Assignments.Add(new DocumentAssignment { AssigneeId = k.Id });
            return t;
        }

        var t1 = T("Ders Dosyası (Ders İzlencesi, Sınav Örnekleri, Not Dağılımı)",
            "Yürüttüğünüz her ders için izlence, ara sınav/final soru ve cevap anahtarları, en yüksek-orta-en düşük not alan öğrenci kağıtları ve not dağılımı tek PDF olarak yüklenmelidir.",
            5, simdi.Date.AddDays(14).AddHours(20).AddMinutes(59), [h1, h2, h3, h4]);
        var t2 = T("Program Çıktıları Değerlendirme Anketi Sonuçları",
            "Dönem sonu program çıktıları öz değerlendirme anketinin ders bazlı sonuç tablosu (Excel).",
            3, simdi.Date.AddDays(2).AddHours(20).AddMinutes(59), [h1, h2, h4, h5]);
        var t3 = T("Laboratuvar Cihaz Envanteri ve Arıza Tutanakları",
            "Sorumlu olduğunuz laboratuvarın güncel demirbaş listesi ve arızalı cihazlar için tutanaklar.",
            7, simdi.Date.AddDays(-5).AddHours(20).AddMinutes(59), [h1, h2, h3, h5]);
        var t4 = T("Öğretim Üyesi Özgeçmişi (MÜDEK Formatında)",
            "Ek-3 formatında güncel akademik özgeçmiş.",
            6, simdi.Date.AddDays(30).AddHours(20).AddMinutes(59), [h1, h2, h3, h4, h5]);
        // Yükleme penceresi henüz açılmamış (gri) talepler
        var t5 = T("Sürekli İyileştirme Toplantı Tutanakları",
            "Bölüm akreditasyon / kalite komisyonu toplantı tutanakları ve alınan iyileştirme kararlarının izlenme tablosu.",
            4, simdi.Date.AddDays(25).AddHours(20).AddMinutes(59), [h1, h4, h5], simdi.Date.AddDays(5).AddHours(5));
        var t6 = T("Mezun ve İşveren Anketi Sonuçları",
            "Program eğitim amaçlarına ulaşma düzeyinin ölçümü için mezun ve işveren anketi analiz raporu.",
            2, simdi.Date.AddDays(40).AddHours(20).AddMinutes(59), [h1, h2, h4], simdi.Date.AddDays(10).AddHours(5));
        db.DocumentRequests.AddRange(t1, t2, t3, t4, t5, t6);
        await db.SaveChangesAsync();

        // Örnek yüklemeler
        async Task Yukle(DocumentRequest t, User u, DateTime zaman, string not, ReviewStatus inceleme = ReviewStatus.Incelenmedi)
        {
            var a = t.Assignments.First(x => x.AssigneeId == u.Id);
            var stored = await OrnekPdfKaydet(storage, $"{t.Title} - {u.FullName}");
            a.Files.Add(new DocumentFile
            {
                Version = 1, OriginalName = $"{Slug(u.FullName)}_{Slug(t.Title)}.pdf", StoredName = stored.StoredName,
                ContentType = "application/pdf", Size = stored.Size, Note = not, UploadedById = u.Id, UploadedAt = zaman
            });
            if (inceleme != ReviewStatus.Incelenmedi)
            {
                a.ReviewStatus = inceleme;
                a.ReviewedById = dekan.Id;
                a.ReviewedAt = zaman.AddDays(1);
                a.ReviewNote = inceleme == ReviewStatus.Onaylandi ? "Uygun." : "Not dağılım tablosu eksik, lütfen ekleyiniz.";
            }
        }
        await Yukle(t1, h1, simdi.AddDays(-3), "BM-304 ve BM-205 ders dosyaları");
        await Yukle(t1, h2, simdi.AddDays(-2), "Ders dosyası", ReviewStatus.RevizyonIstendi);
        await Yukle(t2, h1, simdi.AddDays(-1), "Anket sonuçları");
        await Yukle(t3, h1, simdi.AddDays(-8), "IoT Atölyesi envanteri", ReviewStatus.Onaylandi);
        await Yukle(t3, h2, simdi.AddDays(-7), "Bilgisayar Lab-1 envanteri");
        await Yukle(t4, h4, simdi.AddDays(-1), "Özgeçmiş");
        // h3, t3 için süre uzatımı verilmiş ve geç yüklemiş örneği
        var a33 = t3.Assignments.First(x => x.AssigneeId == h3.Id);
        a33.ExtendedDueDate = simdi.Date.AddDays(3).AddHours(20).AddMinutes(59);
        await Yukle(t3, h3, simdi.AddDays(-1), "Ağ Lab. envanteri (süre uzatımı ile)");
        await db.SaveChangesAsync();

        // ---------- İhtiyaç talepleri ----------
        db.NeedRequests.AddRange(
            new NeedRequest { DepartmentId = bm.Id, RequestedById = h1.Id, FiscalYear = yil, Title = "STM32 ARM Deney Seti", Category = "Donanım/Teçhizat", Quantity = 12, UnitCost = 4200m, Priority = "Kritik (MÜDEK)", CriterionNo = 7, Justification = "BM-304 Mikrodenetleyiciler dersine 60 öğrenci kayıtlıdır. 2 öğrenci/1 set standardı için 30 set gerekmekte, 18 aktif set bulunmaktadır.", Status = NeedStatus.BolumOnayli, AutoGenerated = true, InventoryId = inv1.Id, CreatedAt = simdi.AddDays(-12) },
            new NeedRequest { DepartmentId = bm.Id, RequestedById = h2.Id, FiscalYear = yil, Title = "MATLAB Kampüs Lisansı Yenileme", Category = "Yazılım/Lisans", Quantity = 1, UnitCost = 185000m, Priority = "Yüksek", CriterionNo = 7, Justification = "Sinyal işleme ve kontrol derslerinde modern mühendislik aracı kullanımı (Program Çıktısı 5).", Status = NeedStatus.DekanlikOnayli, DecidedById = dekan.Id, DecidedAt = simdi.AddDays(-4), DecisionNote = "Onaylandı, satın alma birimine iletildi.", CreatedAt = simdi.AddDays(-15) },
            new NeedRequest { DepartmentId = eem.Id, RequestedById = h4.Id, FiscalYear = yil, Title = "Dijital Osiloskop (100 MHz)", Category = "Donanım/Teçhizat", Quantity = 4, UnitCost = 27500m, Priority = "Kritik (MÜDEK)", CriterionNo = 7, Justification = "EEM-203 dersinde 64 öğrenci, 4 öğrenci/1 cihaz standardı için 16 cihaz gerekli.", Status = NeedStatus.Bekliyor, CreatedAt = simdi.AddDays(-3) },
            new NeedRequest { DepartmentId = mak.Id, RequestedById = h5.Id, FiscalYear = yil, Title = "Atölye İş Güvenliği Ekipmanları", Category = "Sarf Malzeme", Quantity = 40, UnitCost = 850m, Priority = "Orta", CriterionNo = 7, Justification = "Atölye uygulamalarında öğrenci güvenliği.", Status = NeedStatus.Tamamlandi, DecidedById = dekan.Id, DecidedAt = simdi.AddDays(-30), CreatedAt = simdi.AddDays(-45) },
            new NeedRequest { DepartmentId = bm.Id, RequestedById = h3.Id, FiscalYear = yil, Title = "Ergonomik Laboratuvar Sandalyesi", Category = "Mobilya/Derslik", Quantity = 30, UnitCost = 3200m, Priority = "Düşük", CriterionNo = 7, Justification = "Lab-1 oturma düzeni yenileme.", Status = NeedStatus.Reddedildi, DecidedById = bbBm.Id, DecidedAt = simdi.AddDays(-6), DecisionNote = "Bu yıl bütçe önceliği cihaz alımında.", CreatedAt = simdi.AddDays(-10) });
        await db.SaveChangesAsync();
        var isGuvenligi = await db.NeedRequests.FirstAsync(n => n.Status == NeedStatus.Tamamlandi);

        // ---------- Bütçe ödenekleri ve giderler ----------
        db.BudgetAllocations.AddRange(
            new BudgetAllocation { FiscalYear = yil, Category = "Donanım/Teçhizat", Amount = 1_500_000m, Description = "Fakülte makine-teçhizat ödeneği" },
            new BudgetAllocation { FiscalYear = yil, Category = "Yazılım/Lisans", Amount = 400_000m },
            new BudgetAllocation { FiscalYear = yil, Category = "Sarf Malzeme", Amount = 250_000m },
            new BudgetAllocation { FiscalYear = yil, Category = "Bakım/Onarım", Amount = 180_000m },
            new BudgetAllocation { FiscalYear = yil, Category = "Eğitim/Personel", Amount = 120_000m, Description = "Konferans ve eğitim katılımları" });
        db.Expenses.AddRange(
            new Expense { FiscalYear = yil, DepartmentId = mak.Id, Title = "İş güvenliği ekipmanları alımı", Category = "Sarf Malzeme", Amount = 34_000m, ExpenseDate = simdi.AddDays(-25), Supplier = "Konya Endüstriyel Ltd.", InvoiceNo = "KE2026-1182", NeedRequestId = isGuvenligi.Id, CreatedById = dekan.Id },
            new Expense { FiscalYear = yil, DepartmentId = bm.Id, Title = "Lab-1 iş istasyonu bakım sözleşmesi", Category = "Bakım/Onarım", Amount = 62_500m, ExpenseDate = simdi.AddDays(-60), Supplier = "Anadolu Bilişim A.Ş.", InvoiceNo = "AB-55821", CreatedById = dekan.Id },
            new Expense { FiscalYear = yil, DepartmentId = eem.Id, Title = "Osiloskop prob ve kablo seti", Category = "Sarf Malzeme", Amount = 18_750m, ExpenseDate = simdi.AddDays(-40), Supplier = "Elektro Market", InvoiceNo = "EM-9012", CreatedById = dekan.Id },
            new Expense { FiscalYear = yil, Title = "Fakülte toplantı salonu projeksiyon cihazı", Category = "Donanım/Teçhizat", Amount = 48_900m, ExpenseDate = simdi.AddDays(-90), Supplier = "Görüntü Sistemleri", InvoiceNo = "GS-3310", CreatedById = dekan.Id },
            new Expense { FiscalYear = yil, DepartmentId = bm.Id, Title = "IEEE konferans katılım ücreti", Category = "Eğitim/Personel", Amount = 21_000m, ExpenseDate = simdi.AddDays(-20), CreatedById = dekan.Id });
        await db.SaveChangesAsync();

        // ---------- Ders programı ----------
        ScheduleEntry D(Department d, string kod, string ad, string tur, User? hoca, string derslik, int gun, string bas, string bit, int sinif) => new()
        {
            DepartmentId = d.Id, Semester = donem, CourseCode = kod, CourseName = ad, CourseType = tur,
            InstructorId = hoca?.Id, Room = derslik, DayOfWeek = gun, StartTime = bas, EndTime = bit, ClassYear = sinif
        };
        db.ScheduleEntries.AddRange(
            D(bm, "BM-304", "Mikrodenetleyiciler", "Teorik", h1, "D-201", 1, "09:00", "11:00", 3),
            D(bm, "BM-304", "Mikrodenetleyiciler (Lab)", "Laboratuvar", h1, "IoT Atölyesi", 2, "13:00", "16:00", 3),
            D(bm, "BM-205", "Nesneye Dayalı Programlama", "Teorik", h2, "D-105", 1, "13:00", "15:00", 2),
            D(bm, "BM-205", "Nesneye Dayalı Programlama (Lab)", "Laboratuvar", h2, "Bilgisayar Lab-1", 3, "09:00", "12:00", 2),
            D(bm, "BM-401", "Bilgisayar Ağları", "Teorik", h3, "D-201", 4, "10:00", "12:00", 4),
            D(bm, "BM-401", "Bilgisayar Ağları (Lab)", "Laboratuvar", h3, "Ağ Laboratuvarı", 5, "13:00", "15:00", 4),
            D(bm, "BM-101", "Programlamaya Giriş", "Teorik", h2, "Amfi-1", 2, "09:00", "11:00", 1),
            D(eem, "EEM-203", "Elektronik Devreler I", "Teorik", h4, "D-302", 1, "10:00", "12:00", 2),
            D(eem, "EEM-203", "Elektronik Devreler I (Lab)", "Laboratuvar", h4, "Elektronik Lab.", 3, "13:00", "16:00", 2),
            D(mak, "MAK-312", "Bilgisayar Destekli İmalat", "Uygulama", h5, "CNC Atölyesi", 4, "13:00", "16:00", 3));

        // ---------- Takvim ----------
        db.CalendarEvents.AddRange(
            new CalendarEvent { Title = "Fakülte Kurulu Toplantısı", Type = "Toplantı", StartDate = simdi.Date.AddDays(4).AddHours(7), Location = "Dekanlık Toplantı Salonu", CreatedById = dekan.Id },
            new CalendarEvent { Title = "MÜDEK Ön Ziyaret (Bilgisayar Müh.)", Type = "MÜDEK Ziyareti", StartDate = simdi.Date.AddDays(45).AddHours(6), EndDate = simdi.Date.AddDays(47).AddHours(14), Location = "Teknoloji Fakültesi", Description = "ÖDR teslimi sonrası değerlendirme takımı ziyareti.", CreatedById = dekan.Id },
            new CalendarEvent { Title = "Ara Sınav Haftası", Type = "Sınav Dönemi", StartDate = simdi.Date.AddDays(10), EndDate = simdi.Date.AddDays(15), CreatedById = dekan.Id },
            new CalendarEvent { Title = "ÖDR Taslak Teslimi", Type = "Son Tarih", StartDate = simdi.Date.AddDays(21).AddHours(14), Description = "Bölümlerin özdeğerlendirme raporu taslaklarını dekanlığa teslimi.", CreatedById = dekan.Id });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Eski sürümle oluşturulmuş veritabanlarına yeni sütunları ekler (veri kaybı olmadan).
    /// StartDate yoksa eklenir ve mevcut taleplerde oluşturulma tarihi açılış tarihi kabul edilir.
    /// </summary>
    private static async Task SemaGuncelle(AppDbContext db)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();

        async Task<bool> SutunVar(string tablo, string sutun)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tablo}') WHERE name = '{sutun}'";
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
        async Task TabloVar(string tablo, string olustur)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{tablo}'";
            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0) await db.Database.ExecuteSqlRawAsync(olustur);
        }

        // Sürüm 1.0 → yükleme açılış tarihi
        if (!await SutunVar("DocumentRequests", "StartDate"))
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE DocumentRequests ADD COLUMN StartDate TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'");
            await db.Database.ExecuteSqlRawAsync("UPDATE DocumentRequests SET StartDate = CreatedAt");
        }
        // Sürüm 1.1 → onarım maliyeti, şube sayısı, bildirimler
        if (!await SutunVar("LabInventories", "UnitRepairCost"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE LabInventories ADD COLUMN UnitRepairCost TEXT NOT NULL DEFAULT '0.0'");
        if (!await SutunVar("CourseRequirements", "SectionCount"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE CourseRequirements ADD COLUMN SectionCount INTEGER NOT NULL DEFAULT 1");
        await TabloVar("Notifications", BildirimTablosuSql);
        // Sürüm 1.1 → oturum damgası ve hesap kilitleme
        if (!await SutunVar("Users", "SecurityStamp"))
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Users ADD COLUMN SecurityStamp TEXT NOT NULL DEFAULT ''");
            await db.Database.ExecuteSqlRawAsync("UPDATE Users SET SecurityStamp = lower(hex(randomblob(16)))");
        }
        if (!await SutunVar("Users", "FailedLoginCount"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Users ADD COLUMN FailedLoginCount INTEGER NOT NULL DEFAULT 0");
        if (!await SutunVar("Users", "LockoutEnd"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Users ADD COLUMN LockoutEnd TEXT NULL");
        // Aynı belgeye eşzamanlı iki yüklemede aynı sürüm numarası oluşmasın
        await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DocumentFiles_AssignmentId_Version\" ON \"DocumentFiles\" (\"AssignmentId\", \"Version\")");
    }

    // EF Core'un yeni veritabanında oluşturduğu şemanın aynısı (eski veritabanlarına eklenir)
    private const string BildirimTablosuSql = """
        CREATE TABLE "Notifications" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Notifications" PRIMARY KEY AUTOINCREMENT,
            "UserId" INTEGER NOT NULL,
            "Title" TEXT NOT NULL,
            "Message" TEXT NOT NULL,
            "Link" TEXT NULL,
            "Key" TEXT NULL,
            "IsRead" INTEGER NOT NULL,
            "CreatedAt" TEXT NOT NULL,
            CONSTRAINT "FK_Notifications_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
        );
        CREATE INDEX "IX_Notifications_UserId_IsRead" ON "Notifications" ("UserId", "IsRead");
        CREATE UNIQUE INDEX "IX_Notifications_UserId_Key" ON "Notifications" ("UserId", "Key");
        """;

    private static string Slug(string s)
    {
        var map = new Dictionary<char, char> { ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u', ['Ç'] = 'C', ['Ğ'] = 'G', ['İ'] = 'I', ['Ö'] = 'O', ['Ş'] = 'S', ['Ü'] = 'U' };
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            var c = map.TryGetValue(ch, out var r) ? r : ch;
            if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
            if (sb.Length >= 40) break;
        }
        return sb.ToString().Trim('_');
    }

    /// <summary>Demo amaçlı tek sayfalık geçerli bir PDF üretip depoya kaydeder.</summary>
    private static async Task<FileStorage.Kayit> OrnekPdfKaydet(FileStorage storage, string baslik)
    {
        var metin = Slug(baslik).Replace('_', ' ');
        var icerik = $"BT /F1 16 Tf 60 760 Td (MUDEK Kanit Belgesi - Demo) Tj 0 -30 Td /F1 11 Tf ({metin}) Tj ET";
        var nesneler = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {icerik.Length} >>\nstream\n{icerik}\nendstream"
        };
        var sb = new StringBuilder("%PDF-1.4\n");
        var ofsetler = new List<int>();
        for (int i = 0; i < nesneler.Count; i++)
        {
            ofsetler.Add(sb.Length);
            sb.Append($"{i + 1} 0 obj\n{nesneler[i]}\nendobj\n");
        }
        int xref = sb.Length;
        sb.Append($"xref\n0 {nesneler.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in ofsetler) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {nesneler.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        var bytes = Encoding.ASCII.GetBytes(sb.ToString());

        using var ms = new MemoryStream(bytes);
        var form = new FormFile(ms, 0, bytes.Length, "file", "ornek.pdf");
        return await storage.KaydetAsync(form, "belgeler");
    }
}
