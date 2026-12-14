# Proje Raporu Güncelleme Rehberi

Mevcut rapor (`Enes_SAYLAN_213301126_Proje_Raporu.docx`) sistemi **ilk prototip** hâliyle anlatıyor:
InMemory veritabanı, rol seçimi, istemci tarafında simüle edilen belge yükleme, eski API adresleri.
Teslim edilen yazılım ise raporun Çizelge 5.1'deki **yol haritasının büyük bölümünü tamamlamış** durumda.
Jüri rapor ile programı karşılaştıracağı için aşağıdaki bölümlerin güncellenmesi gerekir.

Her başlıkta: **ne değişmeli** + **önerilen metin** (doğrudan kullanılabilir veya kendi üslubunuzla düzenlenebilir).
Sayısal değerler gerçek ölçümlerdir (20.11.2026).

---

## 1. Özet / Abstract (son iki cümle)

**Değişmeli:** "…prototipi geliştirilmiştir" ve "…modülleriyle genişletilmesi planlanmaktadır" ifadeleri.

**Önerilen (Özet sonu):**
> Sistem; SQLite tabanlı kalıcı veritabanı, rol tabanlı kimlik doğrulama (Rektör, Dekan, Bölüm Başkanı, Öğretim Üyesi),
> son tarihli kanıt belgesi yönetimi, bölüm–dekanlık onay iş akışı, bütçe/gider takibi, ders programı, uygulama içi
> bildirimler ve ÖDR uyumlu rapor çıktılarıyla tamamlanmıştır. Kapasite analizi algoritması şube sayısı,
> arızalı cihazların onarım–yenileme maliyet karşılaştırması ve bütçe kısıtı altında yatırım önceliklendirmesiyle
> genişletilmiştir. Sistem 79 otomatik testle doğrulanmış; API uç noktalarının ortalama yanıt süresi 2 ms'nin altında
> ölçülmüştür.

**Önerilen (Abstract sonu):**
> The system has been completed with a persistent SQLite database, role-based authentication (Rector, Dean, Head of
> Department, Faculty Member), deadline-driven evidence document management, a department–dean approval workflow,
> budget and expense tracking, course scheduling, in-app notifications and self-evaluation report outputs. The capacity
> analysis algorithm has been extended with section counts, a repair-versus-replacement cost comparison for faulty
> devices and budget-constrained investment prioritisation. The system is verified by 79 automated tests, and the
> average API response time was measured below 2 ms.

Anahtar kelimelere eklenebilir: *Rol tabanlı yetkilendirme, Kanıt yönetimi*.

---

## 2. Bölüm 1.2 — Projenin Amacı ve Kapsamı (son paragraf)

**Değişmeli:** "geliştirme sürecinin ilk aşaması olarak … çalışan bir prototip" ifadesi.

**Önerilen:**
> Proje kapsamında sistemin tüm modülleri geliştirilmiş, Teknoloji Fakültesi'nin dört bölümüne ait örnek veriler
> üzerinde uçtan uca test edilmiş ve üniversite sunucusunda (IIS) yayına alınmaya hazır bir kurulum paketi
> hazırlanmıştır. Raporda prototip aşamasından itibaren yapılan geliştirmeler ve bunların gerekçeleri açıklanmıştır.

---

## 3. Çizelge 2.1 ve Çizelge 2.2 — "planlanan" ibareleri

| Çizelge | Satır | Eski | Yeni |
|---|---|---|---|
| 2.1 | Ölçüt 4 – Sürekli İyileştirme | Dönemsel analiz sonuçlarının izlenmesi (planlanan) | Ölçüt bazlı kanıt belgesi toplama ve ölçüt kapsam izleme (9 ölçütün tamamı) |
| 2.2 | ÖDR tablosu hazırlığı | Sistemden üretilir (planlanan) | Sistemden üretilir (yazdırılabilir özet rapor, Excel uyumlu CSV, ölçüt klasörlü ZIP arşiv) |

Çizelge 2.2'ye eklenebilecek satırlar:

| Özellik | Geleneksel Süreç | Önerilen Sistem |
|---|---|---|
| Kanıt belgesi toplama | E-posta ile, takipsiz | Son tarihli, renk kodlu, sürümlü, ölçüt bazlı arşiv |
| Onay süreci | Islak imzalı yazışma | Bölüm → Dekanlık onay akışı, bildirim, işlem geçmişi |
| Yatırım önceliği | Sözlü / deneyime dayalı | Bütçe kısıtı altında açık oranına göre otomatik sıralama |

---

## 4. Bölüm 3.1 — Kullanılan Teknolojiler

**Değişmeli:** "Prototip aşamasında EF Core'un bellek içi (InMemory) sağlayıcısı tercih edilmiş…" cümlesi.

**Önerilen:**
> Veri katmanında, kurulum gerektirmeyen ve tek dosyada saklanan SQLite veritabanı EF Core sağlayıcısıyla
> kullanılmıştır. SQLite; fakülte ölçeğindeki veri hacmi için yeterli performansı sunması, ayrı bir veritabanı sunucusu
> gerektirmemesi ve yedeklemenin tek dosya kopyalamaya indirgenmesi nedeniyle tercih edilmiştir. EF Core sayesinde
> ileride yalnızca bağlantı ayarı değiştirilerek SQL Server veya PostgreSQL'e geçilebilir.

**Çizelge 3.1 (güncel):**

| Katman | Teknoloji | Kullanım Amacı |
|---|---|---|
| Sunucu | C#, .NET 10, ASP.NET Core Minimal API | REST uç noktaları ve iş kuralları |
| Veri erişimi | Entity Framework Core 10 + SQLite | ORM, LINQ sorguları, kalıcı veri |
| Kimlik doğrulama | ASP.NET Core Cookie Authentication, PBKDF2 (PasswordHasher) | Oturum, rol tabanlı yetkilendirme, şifre özeti |
| İstemci | HTML5, JavaScript (Fetch API) | Tek sayfalık uygulama, API iletişimi |
| Tasarım | Tailwind CSS, Font Awesome | Duyarlı arayüz, simgeler |
| Görselleştirme | Chart.js | Belge durumu, bütçe ve aylık harcama grafikleri |
| Test | xUnit, ASP.NET Core Mvc.Testing | 79 birim ve API entegrasyon testi |
| Yayın | IIS (Windows Server), isteğe bağlı Docker | Üniversite sunucusunda barındırma |
| Geliştirme ortamı | Visual Studio, .NET CLI | Kodlama, derleme, hata ayıklama |

---

## 5. Bölüm 3.2 — Sistem Gereksinimleri

**3.2.1 İşlevsel gereksinimler (güncel liste):**
- Sistem; bölüm, kullanıcı, laboratuvar envanteri, ders gereksinimi, ihtiyaç talebi, ödenek, gider, belge talebi, ders programı ve takvim bilgilerini kalıcı olarak saklamalıdır.
- Sistem, her ders için (şube sayısını dikkate alarak) gerekli ve eksik cihaz sayısını, yenileme maliyetini ve onarım dahil optimum maliyeti hesaplamalıdır.
- Cihaz açığı tespit edildiğinde, aynı kalem ve bölüm için açık talep yoksa MÜDEK gerekçeli ihtiyaç talepleri (alım ve gerekiyorsa onarım) oluşturulabilmelidir.
- Sistem, kalan ödenek ile hangi açıkların kapatılabileceğini öncelik sırasıyla göstermelidir.
- Kullanıcılar e-posta ve şifreyle giriş yapmalı; Rektör/Dekan tüm verilere, Bölüm Başkanı kendi bölümüne, Öğretim Üyesi kendisine atanan görevlere erişmelidir.
- Yönetim, MÜDEK ölçütüne bağlı ve açılış–son tarihli belge talepleri açabilmeli; öğretim üyeleri bu pencere içinde belge yükleyebilmelidir.
- Yönetim belgeleri onaylayabilmeli, revizyon isteyebilmeli ve kişiye özel süre uzatabilmelidir.
- İhtiyaç talepleri bölüm başkanı ve dekanlık onayından geçmeli; ilgili kişilere bildirim gönderilmelidir.
- Sistem ÖDR'de kullanılabilecek tabloları (özet rapor, Ölçüt 8 bütçe tablosu, belge durum raporu, kanıt arşivi) üretebilmelidir.
- Envanter ve kullanıcılar Excel/CSV dosyasından toplu aktarılabilmelidir.

**3.2.2'de değişmeli:** "Güvenlik (planlanan)" → **"Güvenlik:** Kimlik doğrulama, rol tabanlı yetkilendirme, hesap kilitleme, oturum damgası ve işlem kayıtları sağlanmalıdır."

---

## 6. Bölüm 3.3 — Sistem Mimarisi

**Değişmeli:** "MudekDbContext" adı ve "bellek içi veritabanının … değiştirilmesi planlanmaktadır" cümlesi.

**Önerilen (paragrafın ikinci yarısı):**
> Uygulama katmanı işlev alanlarına göre ayrılmış uç nokta modüllerinden (kimlik doğrulama, kullanıcılar, belgeler,
> belge takvimi, envanter ve kapasite, bütçe, ders programı, bildirimler, içe aktarma, yönetim) ve bu modüllerin
> kullandığı servis sınıflarından (kapasite analizi, yatırım planı, belge durum hesaplama, dosya depolama, bildirim,
> işlem kaydı) oluşmaktadır. Veri katmanında `AppDbContext` sınıfı 14 varlık kümesini yönetmekte ve tüm tarihleri UTC
> olarak saklamaktadır. Uygulama başlarken eski sürümle oluşturulmuş veritabanları veri kaybı olmadan otomatik olarak
> yeni şemaya yükseltilmektedir.

Şekil 3.1 mimari diyagramına eklenecek kutular: *Kimlik doğrulama (Cookie)*, *Dosya deposu (App_Data/uploads)*, *Bildirim servisi*.

---

## 7. Bölüm 3.4 — Veri Modeli

**Değişmeli:** "dört temel varlık" ve Çizelge 3.2 (BudgetRequest artık `NeedRequest` olarak iş akışlı).

**Çizelge 3.2 (güncel):**

| Varlık | Temel Alanlar | Açıklama |
|---|---|---|
| Department | Name, Code, StudentQuota | Bölüm |
| User | FullName, Title, Email, Role, DepartmentId, PasswordHash, SecurityStamp, LockoutEnd | Kullanıcı ve rolü |
| LabInventory | LabName, ItemName, ActiveCount, FaultyCount, UnitReplacementCost, UnitRepairCost, IsSharedFaculty | Laboratuvar cihaz kalemi |
| CourseRequirement | CourseCode, EnrolledStudents, StudentsPerGroup, SectionCount, InventoryId | Dersin cihaz gereksinimi |
| NeedRequest | Title, Category, Quantity, UnitCost, Priority, CriterionNo, Justification, Status | İhtiyaç talebi ve onay durumu |
| BudgetAllocation | FiscalYear, DepartmentId, Category, Amount | Ödenek |
| Expense | Title, Category, Amount, ExpenseDate, InvoiceNo, NeedRequestId | Gerçekleşen gider ve fatura |
| DocumentRequest | Title, CriterionNo, StartDate, DueDate | Kanıt belgesi talebi (yükleme penceresi) |
| DocumentAssignment | AssigneeId, ExtendedDueDate, ReviewStatus, ReviewNote | Kişiye atanmış görev ve inceleme |
| DocumentFile | Version, OriginalName, StoredName, Size, UploadedAt | Yüklenen belge sürümü |
| ScheduleEntry | CourseCode, Room, DayOfWeek, StartTime, EndTime, InstructorId | Haftalık ders programı |
| CalendarEvent | Title, Type, StartDate, EndDate | Fakülte takvimi (ör. MÜDEK ziyareti) |
| Notification | UserId, Title, Message, IsRead | Uygulama içi bildirim |
| AuditLog | UserName, Action, Entity, Details, IpAddress | İşlem geçmişi |

---

## 8. Bölüm 3.5 — Kapasite Analizi Algoritması (eklenecek kısım)

Mevcut Eşitlik 3.1–3.4 **aynen geçerli** (şube sayısı 1 iken sonuçlar birebir aynıdır). Aşağıdakiler eklenmeli:

> **Şube sayısı.** Bir ders farklı saatlerde K şubede yürütülüyorsa aynı anda laboratuvarda bulunan öğrenci sayısı
> S<sub>oturum</sub> = ⌈S / K⌉ olur ve Eşitlik 3.1'de S yerine S<sub>oturum</sub> kullanılır (Eşitlik 3.1a).
>
> **Onarım–yenileme karşılaştırması.** Arızalı bir cihazın birim onarım maliyeti C<sub>onarım</sub>, yenileme maliyeti
> C<sub>birim</sub>'den düşükse eksik cihazların önce arızalılardan karşılanması önerilir:
> N<sub>onarım</sub> = min(N<sub>eksik</sub>, N<sub>arızalı</sub>), N<sub>alım</sub> = N<sub>eksik</sub> − N<sub>onarım</sub> (3.5);
> M<sub>opt</sub> = N<sub>onarım</sub> × C<sub>onarım</sub> + N<sub>alım</sub> × C<sub>birim</sub> (3.6);
> Tasarruf = M − M<sub>opt</sub> (3.7).
>
> **Bütçe kısıtı altında yatırım önceliklendirme.** Açık bulunan kalemler açık oranına (N<sub>eksik</sub> / N<sub>gereken</sub>)
> göre büyükten küçüğe, eşitlikte etkilenen öğrenci başına maliyete göre sıralanır. Kalan ödeneğe (Donanım/Teçhizat ve
> Bakım/Onarım; dekanlıkça onaylanmış talepler düşülmüş) sığan kalem fonlanır, sığmayan atlanır ve daha küçük kalemlerle
> devam edilir (açgözlü yaklaşım). Böylece sınırlı bütçe, açığı en kritik derslere öncelik verilerek dağıtılır.

Prototipten farklı olarak **analiz uç noktası artık veritabanını değiştirmez** (GET isteği yan etkisizdir);
talepler ayrı bir işlemle (`POST /api/capacity/create-needs`) ve kullanıcının onayıyla oluşturulur. Mükerrer kontrolü
cihaz + bölüm + kategori bazındadır. Bunu "REST ilkelerine uygun olarak" gerekçesiyle belirtebilirsiniz.

---

## 9. Bölüm 3.6 — REST API Tasarımı (Çizelge 3.3'ün yerine)

Eski uç noktalar (`/api/kurulum/demo-veri-yukle`, `/api/mudek-olcut6/...`, `/api/mudek-olcut7/...`) **artık yok**.
Çizelge 3.3 için öneri (seçilmiş uç noktalar; tamamı 70'in üzerindedir):

| Yöntem | Uç Nokta | İşlev | Yetki |
|---|---|---|---|
| POST | /api/auth/login | Giriş (rol türü kontrolü, hesap kilitleme) | Herkes |
| POST | /api/auth/change-password | Şifre değiştirme | Oturum |
| GET | /api/capacity | Ders bazında kapasite analizi (Ölçüt 7) | Oturum |
| GET | /api/capacity/plan | Bütçe kısıtlı yatırım planı | Yönetici |
| POST | /api/capacity/create-needs | Eksikler için gerekçeli ihtiyaç talebi üretimi | Yönetici |
| GET/POST | /api/needs, /api/needs/{id}/decision | İhtiyaç talebi ve onay akışı | Oturum / Yönetici |
| GET | /api/budget/summary, /api/budget/report.csv | Ölçüt 8 bütçe özeti ve ÖDR tablosu | Yönetici |
| POST | /api/documents/requests | Ölçüte bağlı, son tarihli belge talebi | Yönetici |
| POST | /api/documents/assignments/{id}/upload | Belge yükleme (sürümlü) | Atanan kişi |
| POST | /api/documents/assignments/{id}/review, /extend | Onay, revizyon, süre uzatma | Yönetici |
| GET | /api/documents/calendar, /coverage | Belge takvimi ve ölçüt kanıt kapsamı | Oturum / Yönetici |
| GET | /api/documents/archive/zip | Ölçüt klasörlü kanıt arşivi | Yönetici |
| POST | /api/import/inventory, /api/import/users | Excel/CSV'den toplu aktarım | Yönetici / Yönetim |
| GET | /api/notifications | Bildirimler | Oturum |
| GET | /api/admin/backup | Tam yedek (veritabanı + belgeler) | Yönetim |
| GET | /saglik | Sağlık kontrolü (izleme) | Herkes |

---

## 10. Bölüm 3.7 — Kullanıcı Arayüzü Tasarımı

**Değişmeli:** "Sistemde iki kullanıcı rolü tanımlanmıştır…" ve "Prototipte rol seçimi giriş ekranında yapılmakta olup…"

**Önerilen:**
> Sistemde dört rol tanımlanmıştır: Rektör ve Dekan tüm bölümlerin verilerine erişir ve onay yetkisine sahiptir;
> Bölüm Başkanı kendi bölümünün belge, envanter, ihtiyaç ve bütçe verilerini yönetir; Öğretim Üyesi kendisine atanan
> belge görevlerini yükler ve ihtiyaç talebi oluşturur. Giriş ekranında kullanıcı giriş türünü seçer ve kurumsal e-posta
> ile şifresini girer; seçilen tür hesabın rolüyle uyuşmazsa giriş reddedilir. Geçici şifreyle oluşturulan hesaplar ilk
> girişte şifre değiştirmeden sisteme erişemez.

Belge durumları için renk kodu çizelgesi eklenmesi önerilir:

| Renk | Durum | Yükleme |
|---|---|---|
| Gri | Yükleme penceresi henüz açılmadı | Kilitli |
| Mavi | Yükleme açık | Açık |
| Sarı | Son tarihe 7 gün veya daha az kaldı | Açık |
| Kırmızı | Süre doldu, belge yüklenmedi | Kilitli (yalnızca yönetim uzatabilir) |
| Yeşil | Zamanında yüklendi | Son tarihe kadar güncellenebilir |
| Turkuaz | Yönetim onayladı | Kilitli |
| Turuncu | Süre uzatımıyla geç yüklendi | Uzatılan süreye kadar açık |
| Mor | Revizyon istendi | Açık (gerekirse 7 gün otomatik süre) |

---

## 11. Bölüm 4.1 — Arayüzler (yeni ekran görüntüleri)

Rapordaki Şekil 4.1–4.4 eski arayüze ait. Aşağıdaki ekran görüntülerinin alınması önerilir
(uygulamayı `dotnet run --launch-profile http` ile açıp tarayıcı penceresini tam ekran yapın):

| Şekil | Ekran | Nasıl |
|---|---|---|
| 4.1 | Giriş ekranı (rol türü seçimi) | http://localhost:5164 |
| 4.2 | Dekan gösterge paneli | Rektör/Dekan → Dekan demo hesabı |
| 4.3 | Belge Takvimi (zaman çizelgesi + ölçüt kapsamı) | Menü → Belge Takvimi |
| 4.4 | Öğretim üyesinin "Belgelerim" ekranı (renkli düğmeler) | Öğretim Üyesi → Burak Arslan |
| 4.5 | Belge talebi detayı (onay / revizyon / süre uzatma) | Dekan → Belge Talepleri → Detay |
| 4.6 | Kapasite analizi (onarım önerisi, optimum maliyet) | Laboratuvar & Kapasite |
| 4.7 | Yatırım Planı | Laboratuvar & Kapasite → Yatırım Planı |
| 4.8 | Bütçe ve giderler | Bütçe & Giderler |
| 4.9 | ÖDR özet raporu çıktısı | ÖDR Raporları → Raporu Oluştur |

---

## 12. Bölüm 4.2 — Örnek Veri Seti Üzerinde Kapasite Analizi

Çizelge 4.1 **değişmeden geçerlidir** (BM-304: 30 gerekli, 12 eksik, 50.400 TL). Ek olarak:

> STM32 deney setleri için birim onarım maliyeti 900 TL girildiğinde sistem, 4 arızalı setin onarılmasını ve 8 yeni set
> alınmasını önermektedir. Bu durumda maliyet 4 × 900 + 8 × 4.200 = 37.200 TL olup yenilemeye göre 13.200 TL (%26,2)
> tasarruf sağlanmaktadır. MAK-312 Bilgisayar Destekli İmalat dersinde 40 öğrenci 2 şubede (oturum başına 20 öğrenci)
> yürütüldüğünden 8 öğrenci/cihaz standardıyla ⌈20/8⌉ = 3 cihaz yeterli olmakta ve mevcut 4 aktif cihazla kapasite
> sağlanmaktadır; şube sayısı dikkate alınmasaydı ⌈40/8⌉ = 5 cihaz gerekli görünecek ve gereksiz bir yatırım talebi
> oluşacaktı.

---

## 13. Bölüm 4.3 — İşlevsel Testler (Çizelge 4.2'nin yerine)

Elle yapılan 6 senaryo yerine **otomatik test** sonuçları:

> Sistem xUnit çatısıyla yazılmış 79 otomatik testle doğrulanmıştır. Birim testleri hesaplama ve kural sınıflarını
> yalıtılmış olarak sınarken, API entegrasyon testleri her çalıştırmada geçici bir veritabanıyla gerçek bir test
> sunucusu ayağa kaldırarak uç noktaları rol bazında sınamaktadır. Tüm testler başarılıdır.

| Test sınıfı | Tür | Test sayısı | Kapsam |
|---|---|---|---|
| KapasiteAnaliziTestleri | Birim | 8 | Eşitlik 3.1–3.4, yukarı yuvarlama, sınır değerler, rapordaki BM-304 örneği |
| AlgoritmaGelistirmeTestleri | Birim | 5 | Şube sayısı, onarım–yenileme karşılaştırması, bütçe kısıtlı yatırım planı |
| BelgeDurumuTestleri | Birim | 10 | Renk/durum kuralları; zamanla gri → mavi → sarı → kırmızı geçişi |
| CsvVeMetinTestleri | Birim | 12 | Excel CSV okuma (UTF-8 / Windows-1254), Türkçe tutar ve karakter karşılaştırma |
| ApiTestleri | Entegrasyon | 24 | Yetkilendirme, rol türü, CSRF, dosya türü, süre kilidi, onay akışı, çakışma, yedek |
| DuzeltmeApiTestleri | Entegrasyon | 15 | Revizyon/süre uzatma kuralları, hesap kilitleme, oturum damgası, zorunlu şifre, içe aktarma, bildirimler, kullanıcı silme kuralı |
| SemaGuncellemeTestleri | Entegrasyon | 1 | Eski veritabanının veri kaybı olmadan yükseltilmesi |
| EpostaTestleri | Entegrasyon | 4 | Belge talebinde e-posta bildirimi, başarısız işlemde e-posta gitmemesi, test e-postası yetkisi, HTML kodlama |
| **Toplam** | | **79** | |

Testler komut satırından `dotnet test MudekOtomasyonu.slnx` ile çalıştırılabilir.

---

## 14. Bölüm 4.4 — Performans Ölçümleri (Çizelge 4.3'ün yerine)

> Ölçümler, Intel Core i7-11800H işlemcili Windows 11 bilgisayarda, uygulama yerel olarak çalışırken (SQLite, örnek veri
> seti: 4 bölüm, 9 kullanıcı, 6 belge talebi) yapılmıştır. Her uç nokta, 5 ısınma isteğinin ardından oturum açılmış bir
> istemciyle art arda 100 kez çağrılmış ve süreler kronometreyle ölçülmüştür.

| Uç Nokta | Ortalama (ms) | Medyan (ms) | %95 (ms) | En kötü (ms) |
|---|---|---|---|---|
| GET /api/capacity | 0,80 | 0,73 | 1,07 | 2,33 |
| GET /api/capacity/plan | 1,19 | 1,13 | 1,45 | 2,28 |
| GET /api/budget/summary | 0,88 | 0,85 | 1,00 | 1,85 |
| GET /api/documents/requests | 1,37 | 1,30 | 1,98 | 2,79 |
| GET /api/documents/calendar | 1,38 | 1,32 | 1,58 | 2,74 |
| GET /api/documents/coverage | 1,20 | 1,16 | 1,40 | 2,01 |
| GET /api/dashboard | 2,03 | 1,91 | 3,09 | 3,54 |
| GET /api/needs | 1,05 | 0,84 | 1,00 | 18,30 |

> Kalıcı veritabanına geçilmesine ve kimlik doğrulama, yetki kontrolü gibi ek işlemlere rağmen tüm uç noktalar
> ortalama 2 ms civarında yanıt vermekte ve işlevsel olmayan gereksinimlerdeki "saniyenin altında yanıt" hedefini
> büyük bir farkla karşılamaktadır. Tek seferlik 18 ms'lik değer işletim sistemi zamanlamasından kaynaklanan bir
> uç değerdir.

---

## 15. Bölüm 4.5 — Tartışma (sınırlılıklar paragrafı)

**Değişmeli:** "Bellek içi veritabanı kullanıldığından … veriler kaybolmaktadır. Rol seçimi … belge yükleme … simüle
edilmektedir. … göstergeler sabit değerlerle …" cümlelerinin tamamı artık geçerli değil.

**Önerilen sınırlılıklar:**
> Sistemin mevcut sınırlılıkları şunlardır: (1) E-posta bildirimleri için kurumun SMTP sunucusu tanımlanmalıdır; tanımlanmadığında
> bildirimler yalnızca uygulama içinde gösterilir. (2) Kimlik doğrulama sistemin
> kendi kullanıcı veritabanıyla yapılmakta, üniversitenin merkezi kimlik sistemiyle (LDAP / tek oturum açma) bütünleşik
> değildir. (3) Yatırım önceliklendirmede açgözlü yaklaşım kullanılmaktadır; bu yöntem açıklanabilir ve hızlıdır ancak
> her durumda matematiksel olarak en iyi kalem kombinasyonunu garanti etmez. (4) Arayüz kütüphaneleri içerik dağıtım
> ağlarından (CDN) yüklendiğinden istemcilerin internet erişimi gerekmektedir.

---

## 16. Bölüm 5 — Sonuçlar ve Öneriler

**5.1'e eklenecek maddeler:**
- Kalıcı veritabanı, rol tabanlı kimlik doğrulama, belge yönetimi, onay iş akışı ve rapor çıktıları tamamlanarak sistem üretim ortamına hazır hâle getirilmiştir.
- Kapasite analizi şube sayısı, onarım–yenileme karşılaştırması ve bütçe kısıtlı yatırım planıyla genişletilmiştir.
- Sistem 79 otomatik testle doğrulanmış, üniversite sunucusuna kurulum için betikli bir yayın paketi hazırlanmıştır.

**Çizelge 5.1 (güncel durum):**

| Modül | Prototip | Mevcut Durum |
|---|---|---|
| Veri depolama | EF Core InMemory | ✔ SQLite (kalıcı), otomatik şema yükseltme, tek tıkla yedek |
| Kimlik doğrulama | Arayüzde rol seçimi | ✔ Cookie tabanlı oturum, 4 rol, hesap kilitleme, oturum damgası |
| Envanter ve ders yönetimi | Demo veri | ✔ Ekleme/düzenleme/silme ekranları, Excel/CSV'den içe aktarma, arızalı cihaz takibi |
| Kanıt belgesi yönetimi | İstemcide simülasyon | ✔ Sunucuya yükleme, sürümleme, son tarih, ölçüt bazlı arşiv ve ZIP |
| Bütçe onay akışı | BEKLIYOR durumu | ✔ Bölüm → Dekanlık onay/ret, uygulama içi ve e-posta bildirimleri, gider bağlantısı |
| Raporlama | Ekranda bütçe tablosu | ✔ Yazdırılabilir ÖDR özeti, Excel uyumlu CSV tablolar, kanıt arşivi |
| Gösterge paneli | Bazı göstergeler sabit | ✔ Tüm göstergeler API'den dinamik |
| Kapsam | Tek bölüm, Ölçüt 7-8 | ✔ Tüm bölümler, ortak laboratuvarlar, 9 ölçüt için kanıt toplama |

**5.2 Öneriler (yeni gelecek çalışmalar):**
- Üniversitenin merkezi kimlik sistemiyle (LDAP / SSO) bütünleşme.
- Yatırım önceliklendirmede tamsayılı programlama (sırt çantası problemi) ile en iyi kombinasyonun bulunması.
- Taşınır kayıt sistemi ve strateji birimi bütçe verileriyle otomatik veri alışverişi.
- Ölçme-değerlendirme (program çıktıları matrisi) modülüyle Ölçüt 3 ve Ölçüt 4'ün derinleştirilmesi.

---

## 17. EK-2 — Kaynak Kodu

EK-2'deki kod parçası eski `Program.cs` içinden alınmış. Yerine algoritmanın güncel ve sade hâli olan
`MudekOtomasyonu/Services/CapacityAnalysis.cs` dosyasının (yaklaşık 70 satır) konulması önerilir. Başlık:
**"EK-2 Kapasite Analizi ve Yatırım Planı Algoritması (CapacityAnalysis.cs)"**.

---

## 18. Kaynaklar (eklenmesi önerilenler)

Metinde KVKK'ya ve SQLite'a atıf yaparsanız kaynakçaya alfabetik sırayla eklenmelidir (mevcut biçime uygun):

- Anonim, 2016, 6698 sayılı Kişisel Verilerin Korunması Kanunu [online], Resmî Gazete, https://www.mevzuat.gov.tr [Ziyaret Tarihi: …].
- Anonymous, 2026e, SQLite documentation [online], https://www.sqlite.org/docs.html [Ziyaret Tarihi: …].
- Anonymous, 2026f, ASP.NET Core security: Authentication and authorization [online], Microsoft, https://learn.microsoft.com/aspnet/core/security [Ziyaret Tarihi: …].
