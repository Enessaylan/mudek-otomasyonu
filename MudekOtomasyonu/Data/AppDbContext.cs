using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using MudekOtomasyonu.Models;

namespace MudekOtomasyonu.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<DocumentRequest> DocumentRequests => Set<DocumentRequest>();
    public DbSet<DocumentAssignment> DocumentAssignments => Set<DocumentAssignment>();
    public DbSet<DocumentFile> DocumentFiles => Set<DocumentFile>();
    public DbSet<LabInventory> LabInventories => Set<LabInventory>();
    public DbSet<CourseRequirement> CourseRequirements => Set<CourseRequirement>();
    public DbSet<NeedRequest> NeedRequests => Set<NeedRequest>();
    public DbSet<BudgetAllocation> BudgetAllocations => Set<BudgetAllocation>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Tüm tarihler UTC olarak saklanır ve okunurken Kind=Utc işaretlenir
        // (JSON çıktısında "Z" eki olur, tarayıcı yerel saate doğru çevirir).
        b.Properties<DateTime>().HaveConversion<UtcConverter>();
        b.Properties<DateTime?>().HaveConversion<UtcNullableConverter>();
        // SQLite decimal'i TEXT olarak saklar; hassasiyet kaybı olmaz.
        b.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Ignore(x => x.DisplayName);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.SetNull);
        });

        m.Entity<Department>().HasIndex(x => x.Code).IsUnique();

        m.Entity<DocumentRequest>(e =>
        {
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Assignments).WithOne(x => x.DocumentRequest!).HasForeignKey(x => x.DocumentRequestId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<DocumentFile>().HasIndex(x => new { x.AssignmentId, x.Version }).IsUnique();

        m.Entity<DocumentAssignment>(e =>
        {
            e.HasIndex(x => new { x.DocumentRequestId, x.AssigneeId }).IsUnique();
            e.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Files).WithOne(x => x.Assignment!).HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.EffectiveDueDate);
        });

        m.Entity<LabInventory>().HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CourseRequirement>(e =>
        {
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Inventory).WithMany().HasForeignKey(x => x.InventoryId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<NeedRequest>(e =>
        {
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.Total);
        });

        m.Entity<BudgetAllocation>().HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Expense>(e =>
        {
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NeedRequest).WithMany().HasForeignKey(x => x.NeedRequestId).OnDelete(DeleteBehavior.SetNull);
        });

        m.Entity<ScheduleEntry>(e =>
        {
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Instructor).WithMany().HasForeignKey(x => x.InstructorId).OnDelete(DeleteBehavior.SetNull);
        });

        m.Entity<Notification>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.IsRead });
            e.HasIndex(x => new { x.UserId, x.Key }).IsUnique();
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Message).HasMaxLength(1000);
        });

        m.Entity<AuditLog>().HasIndex(x => x.CreatedAt);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class UtcNullableConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue ? (v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)) : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
}
