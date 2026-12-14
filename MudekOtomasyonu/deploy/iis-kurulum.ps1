<#
.SYNOPSIS
    MÜDEK Otomasyonu - Windows Server / IIS kurulum, güncelleme ve bakım betiği.

.DESCRIPTION
    Sunucuda YÖNETİCİ olarak çalıştırılır. Üç kullanım şekli vardır:

    1) İLK KURULUM
       .\iis-kurulum.ps1 -AlanAdi mudek.tf.selcuk.edu.tr -YoneticiEposta dekan@selcuk.edu.tr -SertifikaParmakIzi <thumbprint>
       (İlk yönetici için geçici şifre güvenli şekilde sorulur; komut geçmişine yazılmaz.)

    2) GÜNCELLEME (yeni sürüm paketi)
       .\iis-kurulum.ps1 -Guncelle
       (Site durdurulur, mevcut sürüm ve veriler yedeklenir, App_Data korunarak yeni dosyalar kopyalanır.)

    3) İLK GİRİŞTEN SONRA TEMİZLİK
       .\iis-kurulum.ps1 -IlkYoneticiTemizle
       (İlk yönetici e-posta/şifresini web.config'den siler.)

    -Prova anahtarı ile hiçbir değişiklik yapılmaz; yapılacak işlemler ve oluşacak web.config ekrana yazılır.

.NOTES
    Gereksinimler: IIS 10, ".NET 10 Hosting Bundle", IIS Yönetim Betikleri (WebAdministration modülü).
    © 2026 Enes Saylan
#>
[CmdletBinding(DefaultParameterSetName = 'Kurulum')]
param(
    [Parameter(ParameterSetName = 'Kurulum', Mandatory = $true)]
    [string]$AlanAdi,

    [Parameter(ParameterSetName = 'Kurulum', Mandatory = $true)]
    [string]$YoneticiEposta,

    [Parameter(ParameterSetName = 'Kurulum')]
    [string]$SertifikaParmakIzi,

    [Parameter(ParameterSetName = 'Guncelle', Mandatory = $true)]
    [switch]$Guncelle,

    [Parameter(ParameterSetName = 'Temizle', Mandatory = $true)]
    [switch]$IlkYoneticiTemizle,

    [string]$PaketZip,
    [string]$HedefKlasor = $(if (Test-Path 'D:\') { 'D:\Siteler\MudekOtomasyonu' } else { 'C:\inetpub\MudekOtomasyonu' }),
    [string]$SiteAdi = 'MudekOtomasyonu',
    [switch]$Prova
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1'de parametre varsayılanlarında betik klasörü boş olduğundan burada çözülür
$betikKlasoru = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $PaketZip) { $PaketZip = Join-Path $betikKlasoru 'MudekOtomasyonu-v1.0.0.zip' }
$HavuzAdi = $SiteAdi
$sorunlar = New-Object System.Collections.Generic.List[string]

function Bilgi($m) { Write-Host "  $m" }
function Adim($m) { Write-Host "`n==> $m" -ForegroundColor Cyan }
function Tamam($m) { Write-Host "  [TAMAM] $m" -ForegroundColor Green }
function Uyari($m) { Write-Host "  [UYARI] $m" -ForegroundColor Yellow }
function Hata($m) { Write-Host "  [HATA]  $m" -ForegroundColor Red; $script:sorunlar.Add($m) }
function Yap([string]$aciklama, [scriptblock]$is) {
    if ($Prova) { Write-Host "  (prova) $aciklama" -ForegroundColor DarkGray }
    else { & $is; Tamam $aciklama }
}

# web.config içindeki <environmentVariables> düğümünü ayarlar / siler
function OrtamDegiskeni([xml]$xml, [string]$ad, [string]$deger) {
    $anc = $xml.SelectSingleNode('//aspNetCore')
    if ($null -eq $anc) { throw 'web.config içinde <aspNetCore> bulunamadı.' }
    $env = $anc.SelectSingleNode('environmentVariables')
    if ($null -eq $env) { $env = $xml.CreateElement('environmentVariables'); [void]$anc.AppendChild($env) }
    $mevcut = $env.SelectSingleNode("environmentVariable[@name='$ad']")
    if ($null -eq $deger) { if ($mevcut) { [void]$env.RemoveChild($mevcut) }; return }
    if ($null -eq $mevcut) { $mevcut = $xml.CreateElement('environmentVariable'); $mevcut.SetAttribute('name', $ad); [void]$env.AppendChild($mevcut) }
    $mevcut.SetAttribute('value', $deger)
}

Write-Host "MÜDEK Otomasyonu - IIS betiği ($($PSCmdlet.ParameterSetName))$(if ($Prova) { ' [PROVA - değişiklik yapılmaz]' })" -ForegroundColor White

# ------------------------------------------------------------------ Ön kontroller
Adim 'Ön kontroller'
$yonetici = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if ($yonetici) { Tamam 'Yönetici yetkisi var' } else { Hata 'Betik yönetici olarak çalıştırılmalı (PowerShell > Yönetici olarak çalıştır).' }

$iis = Get-Service W3SVC -ErrorAction SilentlyContinue
if ($iis) { Tamam "IIS kurulu ($($iis.Status))" } else { Hata 'IIS kurulu değil (Sunucu Yöneticisi > Rol ekle > Web Sunucusu (IIS)).' }

$ancm = Test-Path "$env:windir\System32\inetsrv\aspnetcorev2.dll"
if ($ancm) { Tamam 'ASP.NET Core Modülü (Hosting Bundle) kurulu' } else { Hata '.NET 10 Hosting Bundle kurulu değil (kurduktan sonra "iisreset" çalıştırın).' }

$runtime = $false
try { $runtime = [bool]((& dotnet --list-runtimes 2>$null) -match '^Microsoft\.AspNetCore\.App 10\.') } catch { }
if ($runtime) { Tamam 'ASP.NET Core 10 çalışma zamanı bulundu' } else { Hata 'ASP.NET Core 10 çalışma zamanı bulunamadı (Hosting Bundle ile gelir).' }

$webAdmin = $null -ne (Get-Module -ListAvailable WebAdministration)
if ($webAdmin) { Tamam 'WebAdministration modülü mevcut' } else { Hata 'IIS Yönetim Betikleri eksik (Web Sunucusu > Yönetim Araçları > IIS Yönetim Betikleri ve Araçları).' }

if ($PSCmdlet.ParameterSetName -ne 'Temizle') {
    if (Test-Path $PaketZip) { Tamam "Paket bulundu: $PaketZip" } else { Hata "Yayın paketi bulunamadı: $PaketZip" }
}
if ($SertifikaParmakIzi) {
    $SertifikaParmakIzi = ($SertifikaParmakIzi -replace '[^0-9A-Fa-f]', '').ToUpper()
    $sert = Get-ChildItem Cert:\LocalMachine\My -ErrorAction SilentlyContinue | Where-Object Thumbprint -eq $SertifikaParmakIzi
    if ($sert) { Tamam "SSL sertifikası bulundu: $($sert.Subject) (bitiş: $($sert.NotAfter.ToString('dd.MM.yyyy')))" }
    else { Hata "SSL sertifikası LocalMachine\My deposunda bulunamadı: $SertifikaParmakIzi" }
} elseif ($PSCmdlet.ParameterSetName -eq 'Kurulum') {
    Uyari 'Sertifika verilmedi: site yalnızca HTTP ile açılacak. Canlı kullanım için HTTPS zorunlu tutulmalıdır.'
}

if ($sorunlar.Count -gt 0 -and -not $Prova) {
    Write-Host "`nKurulum durduruldu: $($sorunlar.Count) sorun giderilmeli." -ForegroundColor Red
    exit 1
}
if ($webAdmin -and -not $Prova) { Import-Module WebAdministration }
$webConfig = Join-Path $HedefKlasor 'web.config'
$appData = Join-Path $HedefKlasor 'App_Data'

# ------------------------------------------------------------------ İlk yönetici temizliği
if ($PSCmdlet.ParameterSetName -eq 'Temizle') {
    Adim 'İlk yönetici bilgileri web.config dosyasından siliniyor'
    if (-not (Test-Path $webConfig)) { Hata "web.config bulunamadı: $webConfig"; exit 1 }
    [xml]$xml = Get-Content $webConfig -Raw -Encoding UTF8
    OrtamDegiskeni $xml 'Seed__AdminEmail' $null
    OrtamDegiskeni $xml 'Seed__AdminPassword' $null
    Yap 'web.config güncellendi (uygulama otomatik yeniden başlar)' { $xml.Save($webConfig) }
    Write-Host "`nTamamlandı." -ForegroundColor Green
    exit 0
}

# ------------------------------------------------------------------ Dosyalar
$gecici = Join-Path $env:TEMP ("mudek-paket-" + [guid]::NewGuid().ToString('N'))
if (Test-Path $PaketZip) { Expand-Archive $PaketZip $gecici -Force }

if ($PSCmdlet.ParameterSetName -eq 'Guncelle') {
    Adim 'Güncelleme: site durduruluyor ve yedek alınıyor'
    if (-not (Test-Path $webConfig)) { Hata "Mevcut kurulum bulunamadı: $HedefKlasor (önce ilk kurulumu yapın)"; exit 1 }
    $yedek = Join-Path (Split-Path $HedefKlasor -Parent) ("MudekOtomasyonu_yedek_" + (Get-Date -Format 'yyyyMMdd_HHmm'))
    Yap "Site ve uygulama havuzu durduruldu" { Stop-Website $SiteAdi; Stop-WebAppPool $HavuzAdi -ErrorAction SilentlyContinue; Start-Sleep 3 }
    Yap "Mevcut sürüm ve veriler yedeklendi: $yedek" { robocopy $HedefKlasor $yedek /E /NFL /NDL /NJH /NJS /NP | Out-Null; if ($LASTEXITCODE -ge 8) { throw 'Yedekleme başarısız' } }

    # Mevcut ortam değişkenleri (ör. yönlendirme ayarları) yeni web.config'e taşınır
    [xml]$eski = Get-Content $webConfig -Raw -Encoding UTF8
    [xml]$yeni = Get-Content (Join-Path $gecici 'web.config') -Raw -Encoding UTF8
    foreach ($d in $eski.SelectNodes('//aspNetCore/environmentVariables/environmentVariable')) { OrtamDegiskeni $yeni $d.name $d.value }

    Yap 'Yeni dosyalar kopyalandı (App_Data korundu)' {
        robocopy $gecici $HedefKlasor /E /XD (Join-Path $gecici 'App_Data') /XF web.config /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw 'Dosya kopyalama başarısız' }
        $yeni.Save($webConfig)
    }
    Yap 'Uygulama havuzu ve site başlatıldı' { Start-WebAppPool $HavuzAdi; Start-Website $SiteAdi }
}
else {
    Adim "Dosyalar kopyalanıyor: $HedefKlasor"
    if ((Test-Path $webConfig) -and -not $Prova) {
        Hata "Bu klasörde zaten kurulum var. Yeni sürüm için -Guncelle kullanın: $HedefKlasor"; exit 1
    }
    $sifreGuvenli = $null
    if (-not $Prova) {
        $sifreGuvenli = Read-Host 'İlk yönetici için GEÇİCİ şifre (en az 8 karakter, harf ve rakam)' -AsSecureString
        $s1 = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sifreGuvenli))
        if ($s1.Length -lt 8 -or $s1 -notmatch '[A-Za-zÇĞİÖŞÜçğıöşü]' -or $s1 -notmatch '\d') { Hata 'Şifre en az 8 karakter olmalı, harf ve rakam içermelidir.'; exit 1 }
    }
    Yap 'Uygulama dosyaları kopyalandı' {
        New-Item -ItemType Directory -Force $HedefKlasor | Out-Null
        robocopy $gecici $HedefKlasor /E /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw 'Dosya kopyalama başarısız' }
        New-Item -ItemType Directory -Force $appData, (Join-Path $HedefKlasor 'logs') | Out-Null
    }

    Adim 'web.config ortam değişkenleri'
    $kaynakConfig = if (Test-Path (Join-Path $gecici 'web.config')) { Join-Path $gecici 'web.config' } else { $null }
    if ($kaynakConfig) {
        [xml]$xml = Get-Content $kaynakConfig -Raw -Encoding UTF8
        OrtamDegiskeni $xml 'ASPNETCORE_ENVIRONMENT' 'Production'
        OrtamDegiskeni $xml 'Seed__AdminEmail' $YoneticiEposta
        OrtamDegiskeni $xml 'Seed__AdminPassword' $(if ($Prova) { '********' } else { $s1 })
        if ($SertifikaParmakIzi) { OrtamDegiskeni $xml 'Https__Redirect' 'true'; OrtamDegiskeni $xml 'ASPNETCORE_HTTPS_PORT' '443' }
        else {
            # Oturum çerezi canlı ortamda yalnızca HTTPS ile gönderilir; sertifika yoksa yalnızca deneme amaçlı HTTP girişine izin verilir
            OrtamDegiskeni $xml 'Security__AllowHttpCookies' 'true'
            Uyari 'HTTPS olmadan çalışacak (yalnızca deneme). Sertifika bağlandığında betiği -Guncelle ile değil, web.config içindeki Security__AllowHttpCookies satırını silerek kapatın.'
        }
        if ($Prova) {
            Write-Host '  (prova) oluşacak web.config:' -ForegroundColor DarkGray
            $sw = New-Object IO.StringWriter; $xml.Save($sw); Write-Host $sw.ToString() -ForegroundColor DarkGray
        } else { $xml.Save($webConfig); Tamam 'web.config yazıldı (Production, ilk yönetici, HTTPS yönlendirme)' }
    }

    Adim 'IIS uygulama havuzu ve site'
    Yap "Uygulama havuzu '$HavuzAdi' (No Managed Code, sürekli açık, kullanıcı profili yüklü)" {
        if (-not (Test-Path "IIS:\AppPools\$HavuzAdi")) { New-WebAppPool $HavuzAdi | Out-Null }
        Set-ItemProperty "IIS:\AppPools\$HavuzAdi" managedRuntimeVersion ''
        Set-ItemProperty "IIS:\AppPools\$HavuzAdi" startMode 'AlwaysRunning'
        Set-ItemProperty "IIS:\AppPools\$HavuzAdi" processModel.loadUserProfile $true
        Set-ItemProperty "IIS:\AppPools\$HavuzAdi" processModel.idleTimeout ([TimeSpan]::Zero)
        Set-ItemProperty "IIS:\AppPools\$HavuzAdi" recycling.periodicRestart.time ([TimeSpan]::Zero)
    }
    Yap "Site '$SiteAdi' -> http://$AlanAdi" {
        if (-not (Test-Path "IIS:\Sites\$SiteAdi")) {
            New-Website -Name $SiteAdi -PhysicalPath $HedefKlasor -ApplicationPool $HavuzAdi -HostHeader $AlanAdi -Port 80 | Out-Null
        }
        Set-ItemProperty "IIS:\Sites\$SiteAdi" applicationDefaults.preloadEnabled $true
    }
    if ($SertifikaParmakIzi) {
        Yap "HTTPS bağlaması -> https://$AlanAdi (SNI)" {
            if (-not (Get-WebBinding -Name $SiteAdi -Protocol https -HostHeader $AlanAdi)) {
                New-WebBinding -Name $SiteAdi -Protocol https -Port 443 -HostHeader $AlanAdi -SslFlags 1
            }
            (Get-WebBinding -Name $SiteAdi -Protocol https -HostHeader $AlanAdi).AddSslCertificate($SertifikaParmakIzi, 'My')
        }
    }
    Yap "App_Data yazma izni -> IIS AppPool\$HavuzAdi" {
        icacls $appData /grant "IIS AppPool\${HavuzAdi}:(OI)(CI)M" /T /Q | Out-Null
        icacls (Join-Path $HedefKlasor 'logs') /grant "IIS AppPool\${HavuzAdi}:(OI)(CI)M" /T /Q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'icacls başarısız' }
    }
    Yap 'Uygulama havuzu ve site başlatıldı' { Start-WebAppPool $HavuzAdi -ErrorAction SilentlyContinue; Start-Website $SiteAdi }
}

if (Test-Path $gecici) { Remove-Item $gecici -Recurse -Force }

# ------------------------------------------------------------------ Doğrulama
Adim 'Sağlık kontrolü'
if ($Prova) { Bilgi "(prova) http://localhost/saglik adresi Host: $AlanAdi başlığıyla kontrol edilecek" }
else {
    $basarili = $false
    for ($i = 0; $i -lt 15 -and -not $basarili; $i++) {
        try {
            $r = Invoke-WebRequest "http://localhost/saglik" -Headers @{ Host = $(if ($AlanAdi) { $AlanAdi } else { (Get-WebBinding -Name $SiteAdi -Protocol http | Select-Object -First 1).bindingInformation.Split(':')[2] }) } -UseBasicParsing -MaximumRedirection 0 -ErrorAction Stop
            $basarili = $r.StatusCode -eq 200
        } catch {
            if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -in 301, 302, 307, 308) { $basarili = $true } else { Start-Sleep 2 }
        }
    }
    if ($basarili) { Tamam 'Uygulama yanıt veriyor' }
    else { Hata "Uygulama yanıt vermedi. Ayrıntı için web.config'te stdoutLogEnabled=`"true`" yapıp $HedefKlasor\logs klasörüne bakın." }
}

Write-Host ''
if ($sorunlar.Count -gt 0) { Write-Host "Bitti, ancak $($sorunlar.Count) sorun var (yukarıda [HATA] satırları)." -ForegroundColor Yellow; if (-not $Prova) { exit 1 } }
elseif (-not $Prova) {
    Write-Host 'Kurulum tamamlandı.' -ForegroundColor Green
    if ($PSCmdlet.ParameterSetName -eq 'Kurulum') {
        Write-Host @"
Sonraki adımlar:
  1) https://$AlanAdi adresinde "Rektör / Dekan" girişini seçip $YoneticiEposta ve geçici şifreyle girin; yeni şifre belirleyin.
  2) Ardından bu betiği -IlkYoneticiTemizle ile çalıştırın (geçici şifre web.config'ten silinir).
  3) Doğrulama: .\kurulum-dogrula.ps1 -Adres https://$AlanAdi
"@
    }
}
