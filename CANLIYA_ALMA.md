# MÜDEK Otomasyonu – Canlıya Alma Rehberi

Bu rehber uygulamanın **neden** canlıya alınacağını, **nasıl** kurulacağını ve kurulduktan **sonra neler yapılacağını** anlatır.
Yayın paketi hazırdır: `yayin\MudekOtomasyonu-v1.0.0.zip`
(yeniden oluşturmak için: `MudekOtomasyonu` klasöründe `powershell -ExecutionPolicy Bypass -File deploy\yayin-paketi-olustur.ps1`).

---

## 1. Canlıya alma nedir, neden gerekir?

Şu an uygulama yalnızca senin bilgisayarında (`localhost`) çalışıyor. Bu durumda:

- Dekan, rektör ve öğretim üyeleri sisteme **kendi bilgisayarlarından ulaşamaz**.
- Bilgisayarın kapanınca sistem de kapanır; belge son tarihleri işlemez.
- Veriler tek bir dizüstü bilgisayarda durur; arıza veya kayıpta **her şey gider**.
- Demo hesaplar ve herkesçe bilinen demo şifresi kullanılıyor; gerçek veri için güvenli değil.

**Canlıya almak**, uygulamayı 7/24 açık bir sunucuya kurup fakültedeki herkesin bir web adresinden
(ör. `https://mudek.tf.selcuk.edu.tr`) güvenli şekilde kullanmasını sağlamaktır. Canlı ortamda:

| Yerel (şu an) | Canlı ortam |
|---|---|
| `localhost:5164`, yalnızca senin bilgisayarın | Kurumsal adres, fakülte ağından / internetten erişim |
| Demo veriler ve demo şifreler | Boş veritabanı, gerçek kullanıcılar, her kullanıcıya kişisel şifre |
| HTTP (şifrelenmemiş) | HTTPS (şifreli bağlantı) |
| Yedek yok | Düzenli yedek |
| Bilgisayar kapanınca durur | Sunucu açıldığında otomatik başlar |

> Uygulama **Production** ortamında başlatıldığında demo verileri, demo giriş listesi ve demo şifresi otomatik olarak kapanır
> (yayın paketinde demo şifresini içeren `appsettings.Development.json` dosyası bulunmaz).

---

## 2. Nereye kurulmalı? (Öneri)

| Seçenek | Ne zaman uygun | Artı | Eksi |
|---|---|---|---|
| **A. Üniversite sunucusu – Windows / IIS** ✅ *Önerilen* | Bilgi İşlem Daire Başkanlığı Windows sunucu sağlıyorsa | Kişisel veriler kurum içinde kalır (KVKK), ücretsiz, kurumsal alan adı ve SSL kolay | Bilgi İşlem onayı ve yetkili kişi gerekir |
| **B. Üniversite sunucusu – Linux / Docker** | Bilgi İşlem Linux sunucu sağlıyorsa | Aynı avantajlar, kolay güncelleme | Docker bilgisi gerekir |
| **C. Bulut (Azure, vb.)** | Kurum sunucusu yoksa / demo amaçlı | Hızlı kurulum | Aylık ücret; personel verileri kurum dışına çıkar, KVKK açısından kurum onayı gerekir |

**Neden A/B öneriliyor:** Sistemde öğretim üyelerinin ad, e-posta, unvan bilgileri ve kurum içi belgeler bulunuyor.
Bu veriler **6698 sayılı KVKK** kapsamında kişisel veridir; üniversitenin kendi sunucusunda tutulması hem hukuken hem de
kurum politikası açısından en güvenli yoldur.

### Bilgi İşlem'den istenecekler (dilekçe/e-posta için hazır liste)

1. Windows Server (IIS 10) **veya** Linux (Ubuntu 22.04+, Docker) sanal sunucu – 2 vCPU, 4 GB RAM, 40 GB disk yeterlidir.
2. Bir alt alan adı: ör. `mudek.tf.selcuk.edu.tr`
3. Bu alan adı için **SSL sertifikası** (üniversitenin joker sertifikası veya Let's Encrypt).
4. Sunucuya **.NET 10 ASP.NET Core Hosting Bundle** kurulumu (Windows için) veya Docker (Linux için).
5. Erişim kapsamı kararı: yalnızca kampüs ağı / VPN mi, yoksa internete açık mı? (Öneri: kampüs + VPN)
6. Sunucunun günlük yedeklemeye (snapshot) dahil edilmesi.

---

## 3. Kurulum

### A) Windows Server + IIS (önerilen)

1. **Hosting Bundle'ı kurun:** Microsoft'un ".NET 10 Hosting Bundle" paketi sunucuya kurulur, ardından IIS yeniden başlatılır (`iisreset`).
2. **Dosyaları kopyalayın:** `MudekOtomasyonu-v1.0.0.zip` içeriğini örn. `D:\Siteler\MudekOtomasyonu` klasörüne açın.
3. **Uygulama havuzu:** IIS Yöneticisi → *Application Pools* → *Add*: ad `MudekOtomasyonu`, *.NET CLR version* = **No Managed Code**.
   Gelişmiş ayarlarda **Load User Profile = True**, **Start Mode = AlwaysRunning** (belge takvimi için sürekli açık kalsın).
4. **Site:** *Sites* → *Add Website*: fiziksel yol `D:\Siteler\MudekOtomasyonu`, havuz `MudekOtomasyonu`,
   bağlama `https`, ana bilgisayar adı `mudek.tf.selcuk.edu.tr`, SSL sertifikasını seçin. 80 portunu da ekleyip HTTPS'e yönlendirin.
5. **Yazma izni:** `App_Data` klasörüne `IIS AppPool\MudekOtomasyonu` kullanıcısı için **Değiştir (Modify)** izni verin
   (veritabanı, yüklenen belgeler ve oturum anahtarları burada tutulur).
6. **İlk yönetici hesabı:** IIS'te siteyi seçin → *Configuration Editor* → `system.webServer/aspNetCore` → `environmentVariables` bölümüne ekleyin:
   - `Seed__AdminEmail` = `dekan@selcuk.edu.tr` (gerçek e-posta)
   - `Seed__AdminPassword` = geçici güçlü bir şifre
   *(Bu hesap yalnızca veritabanı boşken bir kez oluşturulur; ilk girişte şifre değişikliği zorunludur.
   İlk girişten sonra bu iki değişkeni silin.)*
7. Siteyi başlatın ve `https://mudek.tf.selcuk.edu.tr/saglik` adresini açın → `"durum":"çalışıyor"` görmelisiniz.

### B) Linux + Docker

```bash
# Proje klasörünü (MudekOtomasyonu) sunucuya kopyalayın, sonra:
cp .env.ornek .env          # ilk yönetici e-posta ve geçici şifresini yazın
docker compose up -d --build
curl http://127.0.0.1:8080/saglik
```

Ardından `deploy/nginx.conf` örneğiyle Nginx'i HTTPS ters vekil olarak yapılandırın
(**önemli:** `client_max_body_size 30m;` satırı olmadan 1 MB'tan büyük belgeler yüklenemez).
Veriler `mudek-veri` Docker birimindedir; konteyner silinse de kaybolmaz.

### Ayarlar (gerekirse ortam değişkeniyle değiştirilir)

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `ConnectionStrings__Default` | `Data Source=App_Data/mudek.db` | Veritabanı dosyası |
| `Storage__UploadPath` | `App_Data/uploads` | Yüklenen belgelerin klasörü |
| `Belge__YaklasmaGunu` | `7` | Son tarihe kaç gün kala sarı uyarı |
| `Security__LoginAttemptsPerMinute` | `10` | IP başına dakikada giriş denemesi |
| `ReverseProxy__Enabled` | `false` | Nginx/yük dengeleyici arkasındaysa `true` (Docker'da açık) |

---

### E-posta bildirimleri

Sistem; yeni belge talebi, revizyon isteği, onay, süre uzatma, ihtiyaç talebi kararları ve son tarihi yaklaşan
belgeler için uygulama içi bildirimin yanında **e-posta** da gönderir (son tarih hatırlatmaları saatte bir kontrol
edilir). E-posta varsayılan olarak kapalıdır; açmak için SMTP ayarları verilir.

| Ayar | Üniversite e-posta sunucusu | Gmail (deneme / küçük ölçek) |
|---|---|---|
| `Eposta__Etkin` | `true` | `true` |
| `Eposta__SmtpSunucu` | Bilgi İşlem'den alınır (ör. `smtp.selcuk.edu.tr`) | `smtp.gmail.com` |
| `Eposta__Port` | Genellikle `587` | `587` |
| `Eposta__KullaniciAdi` | Gönderen hesap (ör. `mudek@selcuk.edu.tr`) | Gmail adresi |
| `Eposta__Sifre` | Hesabın şifresi | **16 haneli Uygulama Şifresi** (normal Gmail şifresi çalışmaz) |
| `Eposta__GonderenAdres` | `mudek@selcuk.edu.tr` | Gmail adresi |
| `Eposta__UygulamaAdresi` | `https://mudek.tf.selcuk.edu.tr` (e-postadaki "Sisteme git" bağlantısı) | `http://localhost:5164` |

- **Şifre hiçbir dosyaya yazılmamalıdır.** Geliştirme bilgisayarında `dotnet user-secrets` ile
  (`MudekOtomasyonu` klasöründe: `dotnet user-secrets set "Eposta:Sifre" "<şifre>"`), sunucuda ortam değişkeniyle verilir.
  IIS'te en güvenlisi uygulama havuzunun ortam değişkeni olarak tanımlamaktır (IIS Yöneticisi → Configuration Editor →
  `system.applicationHost/applicationPools` → havuz → `environmentVariables`).
- **Gmail uygulama şifresi:** Google hesabında 2 Adımlı Doğrulama açık olmalıdır. https://myaccount.google.com/apppasswords
  adresinden "MÜDEK" adıyla bir uygulama şifresi oluşturulur; boşluksuz 16 karakter olarak girilir. Gmail günde yaklaşık
  500 e-posta sınırı uygular; fakülte genelinde kurumsal SMTP sunucusu kullanılmalıdır.
- **Kontrol:** *Kullanıcılar & Bölümler → Sistem ve Yedekleme* kartında e-posta durumu görünür; "Kendime test e-postası
  gönder" düğmesi yöneticinin adresine anında bir test e-postası yollar ve hata olursa nedenini gösterir.
- E-posta gönderilemezse işlem yine tamamlanır; gönderim 3 kez denenir, uygulama içi bildirim her durumda oluşur.

## 4. Canlıya aldıktan sonra yapılacaklar

### İlk gün – kurulum kontrol listesi

- [ ] `https://…/saglik` çalışıyor, tarayıcıda kilit simgesi (HTTPS) görünüyor.
- [ ] Giriş ekranında **demo hesaplar listesi görünmüyor** (görünüyorsa ortam Production değildir!).
- [ ] İlk yönetici hesabıyla giriş yapıldı, **şifre değiştirildi**; `Seed__AdminPassword` ortam değişkeni silindi.
- [ ] *Kullanıcılar & Bölümler* sayfasından yönetici hesabının adı/unvanı düzeltildi.
- [ ] **Bölümler** tanımlandı (BM, EEM, MAK, MKT …) – kullanıcılardan önce yapılmalı.
- [ ] **Rektör, Dekan, bölüm başkanları ve öğretim üyeleri** eklendi; her birine geçici şifre verildi
      (kullanıcılar ilk girişte kendi şifrelerini belirler).
- [ ] Bir test belgesi talebi açılıp bir hoca hesabıyla dosya yüklendi, ardından talep silindi.
- [ ] *Kullanıcılar & Bölümler → Tam Yedek İndir* ile **ilk yedek** alındı.

### İlk hafta – veri girişi

- [ ] Laboratuvar envanteri ve ders gereksinimleri girildi (*Laboratuvar & Kapasite*).
- [ ] Mali yıl ödenekleri girildi (*Bütçe & Giderler → Ödenekleri Yönet*).
- [ ] Dönemin ders programı girildi; çakışma kontrolü sayesinde hatalı kayıtlar engellenir.
- [ ] Fakülte takvimine **MÜDEK ziyareti** ve **ÖDR teslim** tarihleri eklendi
      (belge son tarihleri ziyaretten sonraya düşerse sistem uyarır).
- [ ] *Belge Takvimi → MÜDEK Ölçüt Kanıt Kapsamı* bölümünde "kanıt talebi yok" görünen her ölçüt için talep açıldı.
- [ ] Öğretim üyelerine kısa bir duyuru: adres, ilk giriş, renk kodlarının anlamı.

### Düzenli işler

| Sıklık | İş | Nerede |
|---|---|---|
| Her hafta | **Tam yedek indirip** güvenli bir yere (kurumsal bulut / harici disk) koyun. 7 günden eski yedek varsa sistem kırmızı uyarı gösterir. | Kullanıcılar & Bölümler |
| Her hafta | Süresi dolan (kırmızı) belgeleri kontrol edin; gerekirse kişiye özel süre uzatın. | Gösterge Paneli / Belge Talepleri |
| Her ay | İşlem geçmişinde başarısız giriş denemelerini gözden geçirin. | İşlem Geçmişi |
| Her ay | Sunucu disk alanı (yüklenen belgeler büyüdükçe). | Kullanıcılar & Bölümler → depolama |
| Dönem başı | Ayrılan personeli **pasif** yapın (silmeyin; geçmiş kayıtları korunur), yeni gelenleri ekleyin. | Kullanıcılar |
| Dönem başı | Yeni dönemin ders programı ve belge talepleri. | Ders Programı / Belge Talepleri |
| Yılda bir | Yeni mali yılın ödenekleri. | Bütçe & Giderler |

### Güncelleme (yeni sürüm yükleme)

1. Önce **tam yedek** alın.
2. Yeni paketi oluşturun (`deploy\yayin-paketi-olustur.ps1` testleri de çalıştırır; test geçmezse paket oluşmaz).
3. IIS: siteyi durdurun → yeni dosyaları kopyalayın (**`App_Data` klasörünün üzerine yazmayın**) → siteyi başlatın.
   Docker: `docker compose up -d --build` (veriler birimde kalır).
4. `/saglik` adresinde yeni sürüm numarasını kontrol edin.

Veritabanı şeması gerekirse uygulama açılırken otomatik güncellenir; mevcut veriler korunur.

### Yedekten geri dönme

1. Uygulamayı durdurun.
2. Yedek ZIP'teki `veritabani/mudek.db` dosyasını `App_Data/mudek.db` olarak kopyalayın
   (varsa `mudek.db-wal` ve `mudek.db-shm` dosyalarını silin).
3. `yuklenen-dosyalar` klasörünün içeriğini `App_Data/uploads` altına kopyalayın.
4. Uygulamayı başlatın.

---

## 5. Sık karşılaşılan sorunlar

| Belirti | Neden / Çözüm |
|---|---|
| Sayfa açılıyor ama giriş yapılamıyor, "Sunucuya ulaşılamıyor" | Sayfa dosyadan açılmış veya uygulama durmuş. Adresi sunucu üzerinden açın, `/saglik` kontrol edin. |
| HTTP 500.30 / site açılmıyor (IIS) | Hosting Bundle kurulu değil veya `App_Data` yazma izni yok (Bölüm 3-A, adım 1 ve 5). |
| Büyük belgeler yüklenmiyor | Nginx `client_max_body_size 30m` eksik. IIS'te varsayılan sınır (30 MB) yeterlidir. Uygulama sınırı 25 MB'tır. |
| Sunucu yeniden başlayınca herkes çıkış yapıyor | `App_Data/keys` klasörü yazılamıyor veya her seferinde siliniyor. |
| Giriş ekranında demo hesaplar görünüyor | Ortam **Development**. `ASPNETCORE_ENVIRONMENT` değişkenini kaldırın veya `Production` yapın. |
| "Çok fazla deneme" uyarısı | Aynı IP'den dakikada 10'dan fazla hatalı giriş; 1 dakika bekleyin. Nginx arkasında herkes aynı IP görünüyorsa `ReverseProxy__Enabled=true` olmalı. |
| Tarih/saatler 3 saat kaymış | Sunucu saati yanlış. Sistem tüm tarihleri UTC saklar ve tarayıcıda yerel saate çevirir; sunucu saatini NTP ile eşitleyin. |
| Doğru şifreyle giriş yapılıyor ama hemen çıkış ekranına dönülüyor | Site HTTP ile açılmış. Canlı ortamda oturum çerezi yalnızca **HTTPS** ile gönderilir; SSL sertifikasını bağlayın. Yalnızca deneme için `Security__AllowHttpCookies=true` ortam değişkeni eklenebilir (kurulum betiği sertifika verilmezse bunu kendisi ekler). |
| "Hesap geçici olarak kilitlendi" | Art arda 5 hatalı şifre girildi; 15 dakika sonra tekrar denenebilir ya da yönetim *Kullanıcılar → Şifre sıfırla* ile kilidi hemen kaldırabilir. |
| Toplu kullanıcı/envanter aktarımında "başlık satırı uyuşmuyor" | Excel'de şablon sütunları silinmiş veya sırası değişmiş. *Excel'den Aktar → Şablonu indirin* ile yeni şablon kullanın. |

---

## 6. Güvenlik özeti (canlı ortamda etkin)

- Şifreler PBKDF2 ile özetlenir, düz metin saklanmaz. Şifre politikası: en az 8 karakter, harf ve rakam
  (rektör/dekan hesaplarında en az 10); kolay tahmin edilen şifreler reddedilir.
- Geçici şifreyle oluşturulan hesap, şifresini değiştirene kadar sunucu tarafında başka hiçbir işlem yapamaz.
- 5 hatalı denemede hesap 15 dakika kilitlenir; ayrıca IP başına dakikada 10 giriş denemesi sınırı vardır.
- Şifre değişince / sıfırlanınca / hesap pasif edilince diğer cihazlardaki oturumlar anında sonlanır; bir oturum en fazla 12 saat sürer.
- Oturum çerezi HttpOnly + SameSite=Strict + Secure (yalnızca HTTPS).
- Durum değiştiren isteklerde CSRF koruması; API yanıtları tarayıcı önbelleğine alınmaz (ortak bilgisayarlar).
- Belgeler web klasörü dışında, rastgele adlarla saklanır; yalnızca yetkili roller indirebilir; belge başına en fazla 20 sürüm.
- Tüm önemli işlemler (giriş, başarısız giriş, hesap kilidi, yükleme, onay, silme, içe aktarma, yedek) İşlem Geçmişi'ne kaydedilir.
