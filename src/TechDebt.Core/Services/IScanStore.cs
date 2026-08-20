using TechDebt.Core.Models;

namespace TechDebt.Core.Services;

public interface IScanStore
{
    Task<DebtScan> SaveAsync(DebtScan scan, CancellationToken cancellationToken);
    Task<DebtScan?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ScanSummary>> ListAsync(CancellationToken cancellationToken);
}
