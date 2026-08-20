namespace TechDebt.Core.Models;

public enum DebtSeverity { Info, Low, Medium, High, Critical }
public enum DebtCategory { Dependency, Backup, Certificate, CiCd, Testing, Security, Documentation, Cloud }

public sealed record DebtFinding(
    string CheckId,
    DebtCategory Category,
    DebtSeverity Severity,
    string Title,
    string Details,
    string? Path,
    string? Remediation);

public sealed record DebtScan(
    Guid Id,
    string Target,
    DateTimeOffset GeneratedAt,
    int Score,
    IReadOnlyList<DebtFinding> Findings,
    string Narrative);

public sealed record ScanSummary(Guid Id, string Target, DateTimeOffset GeneratedAt, int Score, int Findings);
