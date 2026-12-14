# MÜDEK Otomasyonu - Bilgi İşlem teslim paketi oluşturur
# Kullanım (proje klasöründe):  powershell -ExecutionPolicy Bypass -File deploy\yayin-paketi-olustur.ps1
# Çıktı: ..\yayin\BilgiIslem_Teslim\  ve  ..\yayin\MUDEK_BilgiIslem_Teslim_v1.0.0.zip
#   - MudekOtomasyonu-v1.0.0.zip  : uygulama (IIS'e kurulacak dosyalar)
#   - iis-kurulum.ps1             : tek komutla kurulum / güncelleme
#   - kurulum-dogrula.ps1         : kurulum sonrası kontrol
#   - CANLIYA_ALMA.md             : rehber,  BILGI_ISLEM_TALEP.md : talep yazısı

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Compress-Archive (PS 5.1) ZIP içinde '\' kullanır; standart '/' ayırıcı için .NET ZipFile kullanılır
function Ziple([string]$kaynak, [string]$hedef) { if (Test-Path $hedef) { Remove-Item $hedef -Force }; [IO.Compression.ZipFile]::CreateFromDirectory($kaynak, $hedef, [IO.Compression.CompressionLevel]::Optimal, $false) }
$proje = Split-Path $PSScriptRoot -Parent
$kok = Split-Path $proje -Parent
$cikis = Join-Path $kok 'yayin'
$klasor = Join-Path $cikis 'MudekOtomasyonu'
$teslim = Join-Path $cikis 'BilgiIslem_Teslim'

foreach ($k in $klasor, $teslim) { if (Test-Path $k) { Remove-Item $k -Recurse -Force } }
New-Item -ItemType Directory -Force $cikis, $teslim | Out-Null

Write-Host 'Testler çalıştırılıyor...'
dotnet test (Join-Path $kok 'MudekOtomasyonu.slnx') --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Testler başarısız; paket oluşturulmadı.' }

Write-Host 'Yayın derlemesi alınıyor (Release)...'
dotnet publish (Join-Path $proje 'MudekOtomasyonu.csproj') -c Release -o $klasor --nologo
if ($LASTEXITCODE -ne 0) { throw 'Yayın derlemesi başarısız.' }
if (Test-Path (Join-Path $klasor 'appsettings.Development.json')) { throw 'Geliştirme ayarları pakete girmiş!' }

New-Item -ItemType Directory -Force (Join-Path $klasor 'App_Data') | Out-Null
$uygulamaZip = Join-Path $teslim 'MudekOtomasyonu-v1.0.0.zip'
$uygulamaZipGecici = Join-Path $cikis 'MudekOtomasyonu-v1.0.0.zip'
Ziple $klasor $uygulamaZipGecici
Copy-Item $uygulamaZipGecici $uygulamaZip
Copy-Item (Join-Path $PSScriptRoot 'iis-kurulum.ps1'), (Join-Path $PSScriptRoot 'kurulum-dogrula.ps1'), (Join-Path $PSScriptRoot 'BILGI_ISLEM_TALEP.md') $teslim
Copy-Item (Join-Path $kok 'CANLIYA_ALMA.md') $teslim

$teslimZip = Join-Path $cikis 'MUDEK_BilgiIslem_Teslim_v1.0.0.zip'
Ziple $teslim $teslimZip
Write-Host "Hazır: $teslimZip"
