<#
.SYNOPSIS
    MÜDEK Otomasyonu - canlı kurulum doğrulaması. Herhangi bir bilgisayardan çalıştırılabilir (yönetici gerekmez).

.EXAMPLE
    .\kurulum-dogrula.ps1 -Adres https://mudek.tf.selcuk.edu.tr

.NOTES
    © 2026 Enes Saylan
#>
param([Parameter(Mandatory = $true)][string]$Adres)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$Adres = $Adres.TrimEnd('/')
$gecen = 0; $kalan = 0
function Sonuc([bool]$ok, [string]$ad, [string]$ayrinti) {
    if ($ok) { $script:gecen++; Write-Host "  [GEÇTİ] $ad" -ForegroundColor Green }
    else { $script:kalan++; Write-Host "  [KALDI] $ad" -ForegroundColor Red }
    if ($ayrinti) { Write-Host "          $ayrinti" -ForegroundColor DarkGray }
}
function Iste([string]$url, [int]$yonlendirme = 5) {
    try { return Invoke-WebRequest $url -UseBasicParsing -MaximumRedirection $yonlendirme -TimeoutSec 20 }
    catch { if ($_.Exception.Response) { return $_.Exception.Response } else { throw } }
}

Write-Host "MÜDEK Otomasyonu kurulum doğrulaması: $Adres`n"

# 1) Sağlık
try {
    $sure = Measure-Command { $r = Iste "$Adres/saglik" }
    $j = $r.Content | ConvertFrom-Json
    Sonuc ($r.StatusCode -eq 200 -and $j.durum -eq 'çalışıyor') 'Uygulama çalışıyor (/saglik)' "Sürüm $($j.surum), yanıt süresi $([int]$sure.TotalMilliseconds) ms"
} catch { Sonuc $false 'Uygulama çalışıyor (/saglik)' $_.Exception.Message }

# 2) HTTPS
$https = $Adres.StartsWith('https://')
Sonuc $https 'Adres HTTPS kullanıyor' $(if (-not $https) { 'Canlı ortamda kişisel veriler şifresiz iletilir; SSL sertifikası bağlanmalı.' })

# 3) HTTP -> HTTPS yönlendirme
if ($https) {
    try {
        $httpAdres = 'http://' + $Adres.Substring(8)
        $r = Iste "$httpAdres/saglik" 0
        $kod = [int]$r.StatusCode
        $hedef = "$($r.Headers['Location'])"
        Sonuc ($kod -in 301, 302, 307, 308 -and $hedef.StartsWith('https://')) 'HTTP istekleri HTTPS e yönlendiriliyor' "HTTP $kod -> $hedef"
    } catch { Sonuc $false 'HTTP istekleri HTTPS e yönlendiriliyor' $_.Exception.Message }
}

# 4) Üretim modu: demo hesaplar kapalı olmalı
try {
    $d = (Iste "$Adres/api/auth/demo-accounts").Content | ConvertFrom-Json
    Sonuc (-not $d.aktif) 'Demo hesaplar ve demo şifresi kapalı (Production modu)' $(if ($d.aktif) { 'ASPNETCORE_ENVIRONMENT=Production olmalı!' })
} catch { Sonuc $false 'Demo hesaplar kapalı' $_.Exception.Message }

# 5) Oturum gerektiren adres korunuyor
try { $r = Iste "$Adres/api/dashboard"; Sonuc ([int]$r.StatusCode -eq 401) 'Yetkisiz erişim engelleniyor' "HTTP $([int]$r.StatusCode)" }
catch { Sonuc $false 'Yetkisiz erişim engelleniyor' $_.Exception.Message }

# 6) Güvenlik başlıkları ve arayüz
try {
    $r = Iste "$Adres/"
    Sonuc ($r.StatusCode -eq 200 -and $r.Content -match 'id="loginScreen"') 'Arayüz yükleniyor' ''
    $eksik = @('X-Content-Type-Options', 'X-Frame-Options', 'Referrer-Policy') | Where-Object { -not $r.Headers[$_] }
    Sonuc ($eksik.Count -eq 0) 'Güvenlik başlıkları mevcut' $(if ($eksik) { 'Eksik: ' + ($eksik -join ', ') })
    if ($https) { Sonuc ([bool]$r.Headers['Strict-Transport-Security']) 'HSTS etkin' '' }
} catch { Sonuc $false 'Arayüz yükleniyor' $_.Exception.Message }

Write-Host "`nSonuç: $gecen geçti, $kalan kaldı." -ForegroundColor $(if ($kalan -eq 0) { 'Green' } else { 'Yellow' })
if ($kalan -gt 0) { exit 1 }
