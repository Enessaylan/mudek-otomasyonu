namespace MudekOtomasyonu.Services;

/// <summary>
/// Yüklenen dosyaları wwwroot DIŞINDA, rastgele adlarla saklar. Dosyalar yalnızca
/// yetki kontrolü yapılan indirme uç noktalarından erişilebilir.
/// </summary>
public class FileStorage
{
    public const long MaxBoyut = 25 * 1024 * 1024; // 25 MB

    public static readonly HashSet<string> IzinliUzantilar = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods",
        ".txt", ".csv", ".jpg", ".jpeg", ".png", ".zip", ".rar", ".7z"
    };

    private readonly string _kok;

    /// <summary>Yüklenen dosyaların kök klasörü (yedekleme için).</summary>
    public string Kok => _kok;

    public FileStorage(IConfiguration config, IWebHostEnvironment env)
    {
        var yol = config["Storage:UploadPath"];
        _kok = string.IsNullOrWhiteSpace(yol)
            ? Path.Combine(env.ContentRootPath, "App_Data", "uploads")
            : Path.GetFullPath(yol, env.ContentRootPath);
        Directory.CreateDirectory(_kok);
    }

    public record Kayit(string StoredName, string OriginalName, string ContentType, long Size);

    /// <summary>Dosyayı doğrular; hata varsa mesaj döner, yoksa null.</summary>
    public static string? Dogrula(IFormFile? dosya)
    {
        if (dosya is null || dosya.Length == 0) return "Lütfen bir dosya seçin.";
        if (dosya.Length > MaxBoyut) return "Dosya boyutu en fazla 25 MB olabilir.";
        var uzanti = Path.GetExtension(dosya.FileName);
        if (string.IsNullOrEmpty(uzanti) || !IzinliUzantilar.Contains(uzanti))
            return "Bu dosya türüne izin verilmiyor. İzin verilenler: " + string.Join(", ", IzinliUzantilar.Order());
        return null;
    }

    public async Task<Kayit> KaydetAsync(IFormFile dosya, string altKlasor, CancellationToken ct = default)
    {
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var klasor = Path.Combine(_kok, altKlasor);
        Directory.CreateDirectory(klasor);
        var ad = $"{Guid.NewGuid():N}{uzanti}";
        var tamYol = Path.Combine(klasor, ad);
        try
        {
            await using var hedef = new FileStream(tamYol, FileMode.CreateNew, FileAccess.Write);
            await dosya.CopyToAsync(hedef, ct);
        }
        catch
        {
            // Yarım kalan (iptal edilen / hata veren) yükleme diskte yetim dosya bırakmasın
            try { File.Delete(tamYol); } catch { /* yok sayılır */ }
            throw;
        }
        var orijinal = Path.GetFileName(dosya.FileName);
        if (orijinal.Length > 200) orijinal = orijinal[^200..];
        return new Kayit(Path.Combine(altKlasor, ad).Replace('\\', '/'), orijinal, IcerikTuru(uzanti), dosya.Length);
    }

    /// <summary>Bir belge görevi için saklanacak en fazla sürüm sayısı (disk kotası).</summary>
    public const int EnFazlaSurum = 20;

    public string? TamYol(string storedName)
    {
        var yol = Path.GetFullPath(Path.Combine(_kok, storedName));
        // Dizin dışına çıkma (path traversal) koruması
        var kok = Path.GetFullPath(_kok).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!yol.StartsWith(kok, StringComparison.OrdinalIgnoreCase)) return null;
        return File.Exists(yol) ? yol : null;
    }

    public void Sil(string? storedName)
    {
        if (string.IsNullOrEmpty(storedName)) return;
        var yol = TamYol(storedName);
        // Veritabanı kaydı zaten silindiğinden, dosya o an kilitliyse işlem başarısız sayılmaz
        try { if (yol != null) File.Delete(yol); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static string IcerikTuru(string uzanti) => uzanti.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".ppt" => "application/vnd.ms-powerpoint",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".odt" => "application/vnd.oasis.opendocument.text",
        ".ods" => "application/vnd.oasis.opendocument.spreadsheet",
        ".txt" => "text/plain",
        ".csv" => "text/csv",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".zip" => "application/zip",
        _ => "application/octet-stream"
    };
}
