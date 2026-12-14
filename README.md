# MÜDEK Akreditasyon Karar Destek Otomasyonu

Teknoloji Fakültesi dekanlığının MÜDEK akreditasyon sürecinde kullanacağı web tabanlı otomasyon:
kanıt belgesi toplama (son tarihli), laboratuvar kapasite analizi (Ölçüt 7), ihtiyaç / ödenek / gider
takibi (Ölçüt 8), ders programı ve fakülte takvimi.

**Teknolojiler:** ASP.NET Core 10 Minimal API · Entity Framework Core + SQLite · Cookie kimlik doğrulama ·
HTML5 + JavaScript + Tailwind CSS + Chart.js · xUnit (birim + API entegrasyon testleri)

---

## Çalıştırma (yerel)

Gereksinim: [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
cd MudekOtomasyonu
dotnet run --launch-profile http
```

Tarayıcıda **http://localhost:5164** adresini açın. İlk çalıştırmada `App_Data/mudek.db` veritabanı ve
örnek veriler otomatik oluşturulur. Örnek verileri sıfırlamak için uygulamayı kapatıp `MudekOtomasyonu/App_Data`
klasörünü silin.

Testler:

```bash
dotnet test MudekOtomasyonu.slnx
```

### Demo hesaplar (yalnızca Development ortamı)

Giriş ekranındaki "Demo hesaplar" listesinden tek tıkla giriş yapılabilir. Şifre
`MudekOtomasyonu/appsettings.Development.json` içindeki `Seed:DemoPassword` değeridir.

| Rol | E-posta |
|---|---|
| Rektör | rektor@demo.edu.tr |
| Dekan | dekan@demo.edu.tr |
| Bölüm Başkanı (Bilgisayar) | bb.bilgisayar@demo.edu.tr |
| Bölüm Başkanı (Elektrik-Elektronik) | bb.elektrik@demo.edu.tr |
| Öğretim Üyesi | elif.sahin@demo.edu.tr, burak.arslan@demo.edu.tr, zeynep.koc@demo.edu.tr, mustafa.ozturk@demo.edu.tr, fatma.aydin@demo.edu.tr |

---

## Roller ve yetkiler

| Yetki | Rektör / Dekan (admin) | Bölüm Başkanı | Öğretim Üyesi |
|---|---|---|---|
| Tüm bölümlerin belgelerine erişim, ZIP arşiv | ✔ | Kendi bölümü | Kendi belgeleri |
| Belge talebi açma (son tarihli) | ✔ | Kendi bölümüne | – |
| Belge onaylama / revizyon isteme / süre uzatma | ✔ | Kendi bölümü | – |
| Belge yükleme | – | Kendisine atananlar | Kendisine atananlar |
| İhtiyaç talebi oluşturma | ✔ | ✔ | ✔ |
| Bölüm onayı / Dekanlık onayı | ✔ / ✔ | ✔ / – | – |
| Ödenek ve gider girişi | ✔ | Görüntüleme | – |
| Envanter, ders gereksinimi, ders programı düzenleme | ✔ | Kendi bölümü | Görüntüleme |
| Kullanıcı / bölüm yönetimi, işlem geçmişi | ✔ | – | – |

## Belge durum renkleri

Her belge talebinin bir **yükleme penceresi** vardır: açılış tarihi → son tarih. Belge yüklenmediği sürece renk
zamana göre kendiliğinden değişir:

| Renk | Durum | Yükleme |
|---|---|---|
| ⚪ Gri | Yükleme penceresi henüz açılmadı | **Kilitli** (açılış tarihinde açılır) |
| 🔵 Mavi | Yükleme açık, yeterli süre var | Açık |
| 🟡 Sarı | Son tarihe 7 gün veya daha az kaldı (`Belge:YaklasmaGunu` ile ayarlanır) | Açık |
| 🔴 Kırmızı | Süre doldu, belge yüklenmedi | **Kilitli** (yalnızca yönetim süre uzatabilir) |
| 🟢 Yeşil | Zamanında yüklendi (yönetici görünümünde: tüm atananlar teslim etti) | Süre bitene kadar güncellenebilir |
| 🩵 Turkuaz | Yönetim onayladı | Kilitli |
| 🟠 Turuncu | Asıl son tarihten sonra (süre uzatımıyla) yüklendi | Uzatılan süre bitene kadar açık |
| 🟣 Mor | Yönetim revizyon istedi | Açık |

**Kanıt yükleme kuralları:** her talep bir MÜDEK ölçütüne bağlanır · yükleme penceresi en az 3 gündür ·
son tarih planlanmış MÜDEK ziyaretinden sonraya düşerse sistem uyarır · her yükleme yeni **sürüm** olarak saklanır
(arşivde ve ZIP çıktısında en güncel sürüm kullanılır) · tüm işlemler işlem geçmişine kaydedilir.

MÜDEK renk veya gün sayısı belirlemez; 7 günlük uyarı ve 3 günlük en kısa pencere bu sistemin seçtiği
varsayılanlardır ve bölümün iç takvimine göre değiştirilebilir.

## Modüller

- **Gösterge paneli:** role göre teslim oranı, geciken belgeler, lab eksikleri, bütçe kullanımı, yaklaşan etkinlikler.
- **Belge talepleri / Belgelerim / Arşiv:** MÜDEK ölçütüne bağlı, açılış ve son tarihli kanıt toplama; ölçüt klasörlü ZIP indirme.
- **Belge Takvimi:** yükleme pencerelerinin zaman çizelgesi (mavi açık dönem + sarı son günler, bugün çizgisi,
  MÜDEK ziyareti / ÖDR işaretleri), aylık takvim (açılış ve son tarih işaretleri), renk kodları, kurallar ve
  9 MÜDEK ölçütünün kanıt kapsamı. Sayfa açıkken renkler her dakika yeniden hesaplanır.
- **Laboratuvar & Kapasite (Ölçüt 7):** `S_oturum = ⌈S/K⌉` (K: şube), `N_gereken = ⌈S_oturum/G⌉`,
  `N_eksik = max(0, N_gereken − N_aktif)`, `M = N_eksik × C_birim`; onarım yenilemeden ucuzsa önce arızalılar onarılır
  (`M_opt = N_onarım × C_onarım + N_alım × C_birim`). Eksikler tek tıkla gerekçeli ihtiyaç talebine dönüştürülür
  (cihaz + bölüm + kategori bazında mükerrer kontrolü).
- **Yatırım Planı:** kalan ödenekle hangi açıkların kapatılabileceği; açık oranına göre öncelik sırası (bütçe kısıtlı açgözlü yaklaşım).
- **İhtiyaç talepleri:** Öğretim üyesi → Bölüm onayı → Dekanlık onayı → Satın alma → Tamamlandı (bağlı giderler talep tutarına ulaşınca).
- **Bütçe & Giderler (Ölçüt 8):** kategori/bölüm bazında ödenek, harcama, kalan; faturalı gider kaydı; aylık grafik.
- **Ders programı:** haftalık görünüm, derslik ve öğretim üyesi çakışma kontrolü (Türkçe karakterden bağımsız).
- **Fakülte takvimi:** etkinlikler + belge son tarihleri otomatik.
- **Bildirimler:** yeni belge talebi, revizyon, onay, süre uzatma, ihtiyaç kararları ve yaklaşan son tarihler için uygulama içi bildirim ve (SMTP ayarlanmışsa) e-posta; son tarih hatırlatmaları saatte bir kontrol edilir.
- **Excel/CSV'den içe aktarma:** envanter ve kullanıcılar; şablon indir → önizle (satır satır hata) → kaydet (ya hep ya hiç).
- **ÖDR raporları:** yazdırılabilir özet rapor (PDF), Ölçüt 8 tablosu ve belge durum raporu (Excel uyumlu CSV).
- **Güvenlik:** PBKDF2 şifre özeti ve şifre politikası (yönetim hesaplarında en az 10 karakter), 5 hatalı denemede
  15 dakika hesap kilidi, şifre değişince diğer oturumların sonlanması (oturum damgası), 12 saatlik mutlak oturum süresi,
  HttpOnly + SameSite=Strict + (canlıda) Secure çerez, CSRF başlık kontrolü, IP bazlı giriş hız sınırı, dosya türü/boyut
  ve sürüm sınırı, dosyalar `wwwroot` dışında ve yetki kontrollü indirme, işlem geçmişi (audit log), ilk girişte
  sunucu tarafında zorunlu şifre değişikliği.
- **Erişilebilirlik:** klavyeyle kullanım, ekran okuyucu etiketleri, odak yönetimi, yeterli renk kontrastı.

## Testler

`dotnet test MudekOtomasyonu.slnx` — 79 test (birim + gerçek test sunucusuyla API entegrasyon testleri).
Ayrıntılı döküm ve performans ölçümleri: [RAPOR_GUNCELLEME_REHBERI.md](RAPOR_GUNCELLEME_REHBERI.md) (Bölüm 13–14).

---

## Canlıya alma

Ayrıntılı kurulum (IIS / Docker), canlıya aldıktan sonraki kontrol listesi, yedekleme ve güncelleme adımları
[CANLIYA_ALMA.md](CANLIYA_ALMA.md) dosyasındadır. Yayın paketi: `powershell -ExecutionPolicy Bypass -File MudekOtomasyonu\deploy\yayin-paketi-olustur.ps1`
