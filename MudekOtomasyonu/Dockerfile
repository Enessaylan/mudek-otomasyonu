# MÜDEK Otomasyonu - Linux sunucu / bulut için konteyner imajı
# Derleme:  docker build -t mudek-otomasyonu .
# Çalıştırma: docker compose up -d   (bkz. docker-compose.yml)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MudekOtomasyonu.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Türkçe tarih/sayı biçimleri ve İstanbul saat dilimi için gerekli paketler
RUN apt-get update && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*
ENV TZ=Europe/Istanbul \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
COPY --from=build /app/publish .
# Veritabanı, yüklenen dosyalar ve oturum anahtarları bu klasörde kalıcı tutulur (volume)
RUN mkdir -p /app/App_Data && chown -R app:app /app/App_Data
VOLUME ["/app/App_Data"]
USER app
EXPOSE 8080
# Sağlık kontrolü adresi: http://<sunucu>/saglik (izleme aracından kontrol edilir)
ENTRYPOINT ["dotnet", "MudekOtomasyonu.dll"]
