// =========================================================================
//  MÜDEK Akreditasyon Karar Destek Otomasyonu
//  Geliştiren : Enes Saylan (213301126)
//  Kurum      : Selçuk Üniversitesi Teknoloji Fakültesi, Bilgisayar Mühendisliği
//  Danışman   : Doç. Dr. Gül Nihal Güğül
//  © 2026 Enes Saylan. Tüm hakları saklıdır.
// =========================================================================

using System.Reflection;

namespace MudekOtomasyonu.Services;

/// <summary>Uygulamanın geliştirici imzası ve sürüm bilgisi (tek kaynak).</summary>
public static class Imza
{
    public const string Gelistirici = "Enes Saylan";
    public const string OgrenciNo = "213301126";
    public const string Kurum = "Selçuk Üniversitesi Teknoloji Fakültesi - Bilgisayar Mühendisliği";
    public const string Danisman = "Doç. Dr. Gül Nihal Güğül";
    public const int Yil = 2026;

    public static string Surum { get; } =
        typeof(Imza).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0";

    /// <summary>Raporların altına eklenen kısa imza satırı.</summary>
    public static string RaporSatiri => $"MÜDEK Otomasyonu v{Surum} · Geliştiren: {Gelistirici}";
}
