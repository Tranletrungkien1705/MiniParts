using Microsoft.EntityFrameworkCore;
using MiniParts.Data;

namespace MiniParts.Services;

/// <summary>
/// Dọn dẹp định kỳ mỗi 24 giờ các bản ghi MediaAssets mồ côi (không còn được Parts.ImageUrl tham chiếu
/// và đã cũ hơn 24 giờ), giới hạn tối đa 200 bản ghi mỗi chu kỳ.
/// </summary>
public sealed class MediaGarbageCollectorService(
    IServiceScopeFactory scopeFactory,
    ILogger<MediaGarbageCollectorService> logger) : BackgroundService
{
    private const int BatchLimit = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        await RunCleanupCycleAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunCleanupCycleAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown
        }
    }

    private async Task RunCleanupCycleAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var cutoff = DateTime.UtcNow.AddHours(-24);

            var referencedUrls = (await db.Parts
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(p => p.ImageUrl != null && p.ImageUrl != "")
                    .Select(p => p.ImageUrl!)
                    .Distinct()
                    .ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var candidates = await db.MediaAssets
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m => m.UpdatedAtUtc < cutoff && !m.OwnerId.StartsWith("seed-"))
                .Select(m => m.Id)
                .ToListAsync(ct);

            var orphanIds = candidates
                .Where(id =>
                    !id.ToString().StartsWith("seed-", StringComparison.OrdinalIgnoreCase) &&
                    !referencedUrls.Contains($"/api/v1/media/{id}") &&
                    !referencedUrls.Contains($"/api/v1/media/{id:N}"))
                .Take(BatchLimit)
                .ToList();

            if (orphanIds.Count == 0)
            {
                return;
            }

            var deleted = await db.MediaAssets
                .IgnoreQueryFilters()
                .Where(m => orphanIds.Contains(m.Id))
                .ExecuteDeleteAsync(ct);

            logger.LogInformation("MediaGarbageCollector deleted {DeletedCount} orphaned MediaAssets.", deleted);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MediaGarbageCollector cleanup cycle failed.");
        }
    }
}
