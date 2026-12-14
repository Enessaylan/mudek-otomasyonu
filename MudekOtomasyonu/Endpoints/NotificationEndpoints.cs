using Microsoft.EntityFrameworkCore;
using MudekOtomasyonu.Data;
using MudekOtomasyonu.Services;

namespace MudekOtomasyonu.Endpoints;

/// <summary>Uygulama içi bildirim merkezi (her kullanıcı yalnızca kendi bildirimlerini görür).</summary>
public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/notifications").RequireAuthorization();

        g.MapGet("/", async (HttpContext ctx, AppDbContext db, BildirimServisi bildirim) =>
        {
            var k = ctx.Kullanici();
            await bildirim.YaklasanSonTarihleriKontrolEt(k.Id);
            var son = await db.Notifications.AsNoTracking().Where(n => n.UserId == k.Id)
                .OrderByDescending(n => n.Id).Take(30)
                .Select(n => new { n.Id, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAt }).ToListAsync();
            var okunmamis = await db.Notifications.CountAsync(n => n.UserId == k.Id && !n.IsRead);
            return Results.Ok(new { okunmamis, bildirimler = son });
        });

        g.MapPost("/{id:int}/read", async (int id, HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == k.Id);
            if (n is null) return Hata.Bulunamadi();
            n.IsRead = true;
            await db.SaveChangesAsync();
            return Results.Ok(new { mesaj = "Okundu." });
        });

        g.MapPost("/read-all", async (HttpContext ctx, AppDbContext db) =>
        {
            var k = ctx.Kullanici();
            var sayi = await db.Notifications.Where(n => n.UserId == k.Id && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
            return Results.Ok(new { mesaj = $"{sayi} bildirim okundu olarak işaretlendi." });
        });
    }
}
