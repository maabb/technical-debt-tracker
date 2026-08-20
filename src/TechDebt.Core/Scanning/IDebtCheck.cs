using TechDebt.Core.Models;

namespace TechDebt.Core.Scanning;

public sealed class ScanContext
{
    public ScanContext(string rootPath, IReadOnlyDictionary<string, string> files)
    {
        RootPath = rootPath;
        Files = files;
    }

    public string RootPath { get; }
    public IReadOnlyDictionary<string, string> Files { get; }

    public IEnumerable<KeyValuePair<string, string>> Matching(string suffix) =>
        Files.Where(item => item.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
}

public interface IDebtCheck
{
    IEnumerable<DebtFinding> Run(ScanContext context);
}
