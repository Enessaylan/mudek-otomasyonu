using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MudekOtomasyonu.Services;

/// <summary>
/// Excel'den kaydedilmiş CSV dosyalarını okur.
/// - Kodlama: UTF-8 (BOM'lu/BOM'suz) veya Türkçe Excel'in varsayılanı Windows-1254
/// - Ayırıcı: ';' (Türkçe Excel) veya ',' — başlık satırından otomatik algılanır
/// - Tırnaklı alanlar ve alan içinde ayırıcı/tırnak desteklenir
/// </summary>
public static partial class CsvOkuyucu
{
    static CsvOkuyucu() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static string Coz(byte[] veri)
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(veri).TrimStart('﻿'); }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(1254).GetString(veri); }
    }

    /// <summary>Başlık dahil tüm satırları alan listeleri olarak döner (boş satırlar atlanır).</summary>
    public static List<string[]> Oku(string metin)
    {
        var ilkSatir = metin.Split('\n', 2)[0];
        char ayirici = ilkSatir.Count(c => c == ';') >= ilkSatir.Count(c => c == ',') ? ';' : ',';
        var satirlar = new List<string[]>();
        var alanlar = new List<string>();
        var alan = new StringBuilder();
        bool tirnakta = false;
        for (int i = 0; i < metin.Length; i++)
        {
            char c = metin[i];
            if (tirnakta)
            {
                if (c == '"' && i + 1 < metin.Length && metin[i + 1] == '"') { alan.Append('"'); i++; }
                else if (c == '"') tirnakta = false;
                else alan.Append(c);
            }
            else if (c == '"') tirnakta = true;
            else if (c == ayirici) { alanlar.Add(alan.ToString().Trim()); alan.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < metin.Length && metin[i + 1] == '\n') i++;
                alanlar.Add(alan.ToString().Trim()); alan.Clear();
                if (alanlar.Any(a => a.Length > 0)) satirlar.Add([.. alanlar]);
                alanlar.Clear();
            }
            else alan.Append(c);
        }
        alanlar.Add(alan.ToString().Trim());
        if (alanlar.Any(a => a.Length > 0)) satirlar.Add([.. alanlar]);
        return satirlar;
    }

    /// <summary>"4.200,50" (Türkçe), "4200.50" veya "4200" biçimindeki tutarı okur.</summary>
    public static bool TutarOku(string? s, out decimal deger)
    {
        deger = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Replace("₺", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Replace(" ", "").Trim();
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        if (s.Contains(',') || BinlikNoktali().IsMatch(s))
            return decimal.TryParse(s, NumberStyles.Number, tr, out deger);
        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out deger);
    }

    public static bool EvetMi(string? s) => Metin.Katla(s) is "evet" or "e" or "1" or "true" or "x" or "var";

    [GeneratedRegex(@"^\d{1,3}(\.\d{3})+$")]
    private static partial Regex BinlikNoktali();
}
