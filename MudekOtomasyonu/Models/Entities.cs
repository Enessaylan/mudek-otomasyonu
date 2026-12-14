namespace MudekOtomasyonu.Models;

// =========================================================================
// ROLLER VE SABİTLER
// =========================================================================

/// <summary>Sistem rolleri. Rektör ve Dekan "yönetim" (admin) yetkisine sahiptir.</summary>
public static class Roller
{
    public const string Rektor = "Rektor";
    public const string Dekan = "Dekan";
    public const string BolumBaskani = "BolumBaskani";
    public const string OgretimUyesi = "OgretimUyesi";

    public static readonly string[] Tumu = [Rektor, Dekan, BolumBaskani, OgretimUyesi];

    public static bool YonetimMi(string? rol) => rol is Rektor or Dekan;
    public static bool YoneticiMi(string? rol) => rol is Rektor or Dekan or BolumBaskani;

    public static string Ad(string rol) => rol switch
    {
        Rektor => "Rektör",
        Dekan => "Dekan",
        BolumBaskani => "Bölüm Başkanı",
        OgretimUyesi => "Öğretim Üyesi",
        _ => rol
    };
}

/// <summary>Politika adları (Program.cs içinde tanımlanır).</summary>
public static class Politikalar
{
    public const string Yonetim = "Yonetim";       // Rektör, Dekan
    public const string Yonetici = "Yonetici";     // Rektör, Dekan, Bölüm Başkanı
}

/// <summary>MÜDEK Değerlendirme Ölçütleri (Lisans Programları, güncel numaralandırma).</summary>
public static class MudekOlcutleri
{
    public static readonly IReadOnlyDictionary<int, string> Liste = new Dictionary<int, string>
    {
        [1] = "Ölçüt 1 - Öğrenciler",
        [2] = "Ölçüt 2 - Program Eğitim Amaçları",
        [3] = "Ölçüt 3 - Program Çıktıları",
        [4] = "Ölçüt 4 - Sürekli İyileştirme",
        [5] = "Ölçüt 5 - Eğitim Planı",
        [6] = "Ölçüt 6 - Öğretim Kadrosu",
        [7] = "Ölçüt 7 - Altyapı",
        [8] = "Ölçüt 8 - Kurum Desteği ve Parasal Kaynaklar",
        [9] = "Ölçüt 9 - Organizasyon ve Karar Alma Süreçleri",
    };

    public static bool Gecerli(int no) => Liste.ContainsKey(no);
}

public static class Kategoriler
{
    public static readonly string[] Ihtiyac = ["Donanım/Teçhizat", "Yazılım/Lisans", "Sarf Malzeme", "Bakım/Onarım", "Mobilya/Derslik", "Eğitim/Personel", "Diğer"];
    public static readonly string[] Oncelik = ["Düşük", "Orta", "Yüksek", "Kritik (MÜDEK)"];
    public static readonly string[] Etkinlik = ["Toplantı", "MÜDEK Ziyareti", "Sınav Dönemi", "Son Tarih", "Akademik Takvim", "Diğer"];
    public static readonly string[] DersTuru = ["Teorik", "Uygulama", "Laboratuvar"];
}

// =========================================================================
// VARLIKLAR
// =========================================================================

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int StudentQuota { get; set; }
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;          // Unvan: Prof. Dr., Doç. Dr. ...
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = Roller.OgretimUyesi;
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");   // Şifre değişince yenilenir; eski oturumlar geçersiz olur
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEnd { get; set; }                   // Art arda hatalı girişte geçici kilit (UTC)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Title) ? FullName : $"{Title} {FullName}";
}

// ---------- Belge (kanıt) yönetimi ----------

public class DocumentRequest
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CriterionNo { get; set; }
    public DateTime StartDate { get; set; }                     // Yükleme penceresinin açılışı (UTC)
    public DateTime DueDate { get; set; }                       // Son yükleme tarihi (UTC)
    public string AcademicYear { get; set; } = string.Empty;
    public int CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<DocumentAssignment> Assignments { get; set; } = [];
}

public enum ReviewStatus
{
    Incelenmedi = 0,
    Onaylandi = 1,
    RevizyonIstendi = 2
}

public class DocumentAssignment
{
    public int Id { get; set; }
    public int DocumentRequestId { get; set; }
    public DocumentRequest? DocumentRequest { get; set; }
    public int AssigneeId { get; set; }
    public User? Assignee { get; set; }
    public DateTime? ExtendedDueDate { get; set; }              // Kişiye özel süre uzatımı (UTC)
    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Incelenmedi;
    public string? ReviewNote { get; set; }
    public int? ReviewedById { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public List<DocumentFile> Files { get; set; } = [];

    // Kişiye özel uzatma asıl son tarihi asla kısaltamaz: geçerli son tarih ikisinden geç olanıdır
    public DateTime EffectiveDueDate
    {
        get
        {
            var asil = DocumentRequest?.DueDate ?? DateTime.MaxValue;
            return ExtendedDueDate is { } u && u > asil ? u : asil;
        }
    }
}

public class DocumentFile
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public DocumentAssignment? Assignment { get; set; }
    public int Version { get; set; }
    public string OriginalName { get; set; } = string.Empty;
    public string StoredName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    public string? Note { get; set; }
    public int UploadedById { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Laboratuvar / Altyapı (Ölçüt 7) ----------

public class LabInventory
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public string LabName { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int ActiveCount { get; set; }
    public int FaultyCount { get; set; }
    public bool IsSharedFaculty { get; set; }
    public decimal UnitReplacementCost { get; set; }
    public decimal UnitRepairCost { get; set; }                // Arızalı bir cihazın birim onarım maliyeti (0 = bilinmiyor)
}

public class CourseRequirement
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int EnrolledStudents { get; set; }
    public int StudentsPerGroup { get; set; } = 2;
    public int SectionCount { get; set; } = 1;                  // Şube / oturum sayısı (öğrenciler farklı saatlerde gruplara bölünür)
    public int InventoryId { get; set; }
    public LabInventory? Inventory { get; set; }
}

// ---------- İhtiyaç talepleri ve bütçe (Ölçüt 8) ----------

public enum NeedStatus
{
    Bekliyor = 0,
    BolumOnayli = 1,
    DekanlikOnayli = 2,
    Reddedildi = 3,
    Tamamlandi = 4
}

public class NeedRequest
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int RequestedById { get; set; }
    public User? RequestedBy { get; set; }
    public int FiscalYear { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public string Priority { get; set; } = "Orta";
    public int CriterionNo { get; set; } = 7;
    public string Justification { get; set; } = string.Empty;
    public NeedStatus Status { get; set; } = NeedStatus.Bekliyor;
    public string? DecisionNote { get; set; }
    public int? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public bool AutoGenerated { get; set; }
    public int? InventoryId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public decimal Total => Quantity * UnitCost;
}

public class BudgetAllocation
{
    public int Id { get; set; }
    public int FiscalYear { get; set; }
    public int? DepartmentId { get; set; }                      // null => Fakülte geneli
    public Department? Department { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}

public class Expense
{
    public int Id { get; set; }
    public int FiscalYear { get; set; }
    public int? DepartmentId { get; set; }                      // null => Fakülte geneli
    public Department? Department { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; }
    public string? Supplier { get; set; }
    public string? InvoiceNo { get; set; }
    public string? Description { get; set; }
    public int? NeedRequestId { get; set; }
    public NeedRequest? NeedRequest { get; set; }
    public string? InvoiceOriginalName { get; set; }
    public string? InvoiceStoredName { get; set; }
    public string? InvoiceContentType { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Program ve takvim ----------

public class ScheduleEntry
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public string Semester { get; set; } = string.Empty;        // ör. 2026-2027 Güz
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string CourseType { get; set; } = "Teorik";
    public int? InstructorId { get; set; }
    public User? Instructor { get; set; }
    public string Room { get; set; } = string.Empty;
    public int DayOfWeek { get; set; }                          // 1=Pazartesi ... 5=Cuma
    public string StartTime { get; set; } = "09:00";            // HH:mm
    public string EndTime { get; set; } = "10:00";
    public int ClassYear { get; set; } = 1;                     // Sınıf (1-4)
}

public class CalendarEvent
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = "Diğer";
    public DateTime StartDate { get; set; }                     // UTC
    public DateTime? EndDate { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Bildirimler ----------

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Link { get; set; }                           // Arayüzde açılacak sayfa (ör. "belgelerim")
    public string? Key { get; set; }                            // Aynı olay için mükerrer bildirimi önleyen anahtar
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- İşlem geçmişi ----------

public class AuditLog
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
