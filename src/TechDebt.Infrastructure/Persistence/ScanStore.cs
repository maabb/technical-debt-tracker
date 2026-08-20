using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechDebt.Core.Models;
using TechDebt.Core.Services;

namespace TechDebt.Infrastructure.Persistence;

public sealed class ScanDbContext(DbContextOptions<ScanDbContext> options) : DbContext(options)
{
    public DbSet<StoredScan> Scans => Set<StoredScan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
            value => value.ToUnixTimeMilliseconds(),
            value => DateTimeOffset.FromUnixTimeMilliseconds(value));
        modelBuilder.Entity<StoredScan>().Property(item => item.GeneratedAt).HasConversion(converter);
    }
}

public sealed class StoredScan
{
    public Guid Id { get; set; }
    public string Target { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; set; }
    public int Score { get; set; }
    public int FindingCount { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
}

public sealed class SqliteScanStore(ScanDbContext db) : IScanStore
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<DebtScan> SaveAsync(DebtScan scan, CancellationToken cancellationToken)
    {
        db.Scans.Add(new StoredScan
        {
            Id = scan.Id,
            Target = scan.Target,
            GeneratedAt = scan.GeneratedAt,
            Score = scan.Score,
            FindingCount = scan.Findings.Count,
            PayloadJson = JsonSerializer.Serialize(scan, Json)
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return scan;
    }

    public async Task<DebtScan?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Scans.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            .ConfigureAwait(false);
        return row is null ? null : JsonSerializer.Deserialize<DebtScan>(row.PayloadJson, Json);
    }

    public async Task<IReadOnlyList<ScanSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Scans.AsNoTracking().OrderByDescending(item => item.GeneratedAt).ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(item => new ScanSummary(item.Id, item.Target, item.GeneratedAt, item.Score, item.FindingCount))
            .ToList();
    }
}
