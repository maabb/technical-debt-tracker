using TechDebt.Core.Models;

namespace TechDebt.Core.Scanning;

public sealed class DebtScanner
{
    private readonly IReadOnlyList<IDebtCheck> _checks;

    public DebtScanner() : this(
    [
        new MissingCiCheck(),
        new MissingTestsCheck(),
        new MissingReadmeCheck(),
        new SecretScanCheck(),
        new BackupStrategyCheck(),
        new DependabotCheck(),
        new DockerfileRootCheck(),
        new PreviewPackageCheck(),
        new GitignoreCheck()
    ])
    {
    }

    public DebtScanner(IReadOnlyList<IDebtCheck> checks) => _checks = checks;

    public DebtScan Scan(string target, IReadOnlyDictionary<string, string> files)
    {
        var context = new ScanContext(target, files);
        var findings = _checks.SelectMany(check => check.Run(context))
            .OrderByDescending(item => item.Severity)
            .ThenBy(item => item.CheckId)
            .ToList();
        var score = Math.Max(0, 100
                                - findings.Count(item => item.Severity == DebtSeverity.Critical) * 25
                                - findings.Count(item => item.Severity == DebtSeverity.High) * 12
                                - findings.Count(item => item.Severity == DebtSeverity.Medium) * 6
                                - findings.Count(item => item.Severity == DebtSeverity.Low) * 2);
        var narrative = findings.Count == 0
            ? $"{target} looks operationally healthy."
            : $"{target} scored {score}/100. Top risk: {findings[0].Title}.";
        return new DebtScan(Guid.NewGuid(), target, DateTimeOffset.UtcNow, score, findings, narrative);
    }

    public static IReadOnlyDictionary<string, string> ReadTree(string root)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || relative.Contains("/.git/", StringComparison.OrdinalIgnoreCase)
                || relative.Contains("/node_modules/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (new FileInfo(path).Length > 512_000)
            {
                continue;
            }

            files[relative] = File.ReadAllText(path);
        }

        return files;
    }
}
