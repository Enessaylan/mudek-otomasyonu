# Bilgi İşlem Daire Başkanlığı'na Sunucu Talebi (Taslak)

> Bu metin e-posta veya resmi yazı olarak kullanılabilir. Resmi yazının **Dekanlık** üzerinden gönderilmesi
> önerilir; danışman onayıyla e-posta olarak da iletilebilir. Köşeli parantezli yerleri doldurun.

---

**Konu:** MÜDEK Akreditasyon Karar Destek Otomasyonu için sunucu ve alan adı talebi

Sayın Bilgi İşlem Daire Başkanlığı,

Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümü öğrencisi Enes Saylan (213301126) tarafından,
Doç. Dr. Gül Nihal Güğül danışmanlığında geliştirilen **"MÜDEK Akreditasyon Karar Destek Otomasyonu"**,
fakültemizin MÜDEK akreditasyon sürecinde kanıt belgelerinin toplanması, laboratuvar altyapısının
izlenmesi ve bütçe/gider takibi amacıyla Dekanlığımızca kullanılmak üzere hazırlanmıştır.

Sistem fakülte personeline ait kişisel verileri (ad-soyad, unvan, kurumsal e-posta) ve kurum içi belgeleri
içerdiğinden, 6698 sayılı KVKK kapsamında üniversitemiz sunucularında barındırılması uygun görülmektedir.
Bu doğrultuda aşağıdaki kaynakların tahsis edilmesini arz ederiz.

**Talep edilen kaynaklar**

| # | Kaynak | Ayrıntı |
|---|---|---|
| 1 | Sanal sunucu | Windows Server 2019/2022, 2 vCPU, 4 GB RAM, 40 GB disk |
| 2 | Web sunucusu | IIS 10 + "IIS Yönetim Betikleri ve Araçları" bileşeni |
| 3 | Çalışma zamanı | Microsoft **.NET 10 ASP.NET Core Hosting Bundle** |
| 4 | Alan adı | `mudek.tf.selcuk.edu.tr` (veya uygun görülecek bir alt alan adı) |
| 5 | SSL sertifikası | Üniversitenin joker sertifikası veya alan adına özel sertifika |
| 6 | Erişim | Kampüs ağı ve VPN üzerinden erişim (önerilen) |
| 7 | Yedekleme | Sunucunun günlük yedekleme (snapshot) planına dahil edilmesi |

**Kurulum**

Uygulama, kurulumu otomatikleştiren bir betikle birlikte teslim edilmektedir
(`iis-kurulum.ps1`). Sunucu hazır olduğunda yönetici yetkisiyle tek komutla kurulum yapılabilir;
kurulum sonrası kontrol için `kurulum-dogrula.ps1` betiği de pakete eklenmiştir. Ayrıntılı adımlar
`CANLIYA_ALMA.md` dosyasında yer almaktadır. Uygulama veritabanı olarak dosya tabanlı SQLite
kullandığından ayrıca bir veritabanı sunucusu gerekmemektedir.

**Teknik özet**

- ASP.NET Core 10 web uygulaması, IIS üzerinde "in-process" çalışır; ek port açılması gerekmez (yalnızca 80/443).
- Veriler (veritabanı, yüklenen belgeler) uygulama klasöründeki `App_Data` altında tutulur.
- Belge yükleme sınırı 25 MB'tır.
- Rol tabanlı yetkilendirme (Rektör, Dekan, Bölüm Başkanı, Öğretim Üyesi), şifreli parola saklama,
  giriş deneme sınırı ve işlem kaydı (audit log) bulunmaktadır.

Kurulum ve teknik sorular için iletişim: Enes Saylan – [öğrenci e-posta adresi] – [telefon]

Gereğini bilgilerinize arz ederiz.

[Tarih]

Doç. Dr. Gül Nihal Güğül (Danışman)  
[Dekanlık onayı / imza]
