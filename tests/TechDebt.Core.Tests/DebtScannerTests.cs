using TechDebt.Core.Models;
using TechDebt.Core.Scanning;

namespace TechDebt.Core.Tests;

public sealed class DebtScannerTests
{
    private readonly DebtScanner _scanner = new();

    [Fact]
    public void Flags_missing_ci_backup_secrets_and_preview_packages()
    {
        var files = new Dictionary<string, string>
        {
            ["src/App/App.csproj"] = """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Foo" Version="1.0.0-preview.1" /></ItemGroup></Project>""",
            ["src/App/Config.cs"] = """var password = "supersecretvalue";""",
            ["Dockerfile"] = "FROM alpine\nCOPY . ."
        };

        var scan = _scanner.Scan("acme", files);

        Assert.Contains(scan.Findings, item => item.CheckId == "NO_CI");
        Assert.Contains(scan.Findings, item => item.CheckId == "NO_BACKUP");
        Assert.Contains(scan.Findings, item => item.CheckId == "SECRET");
        Assert.Contains(scan.Findings, item => item.CheckId == "PREVIEW_PACKAGE");
        Assert.Contains(scan.Findings, item => item.CheckId == "DOCKER_ROOT");
        Assert.True(scan.Score < 80);
    }

    [Fact]
    public void Healthy_repo_scores_high()
    {
        var files = new Dictionary<string, string>
        {
            ["README.md"] = "Backup nightly to S3. Restore drill quarterly.",
            [".gitignore"] = "bin/\nobj/",
            [".github/workflows/ci.yml"] = "on: push",
            [".github/dependabot.yml"] = "version: 2",
            ["src/App/App.csproj"] = "<Project />",
            ["tests/App.Tests/MathTests.cs"] = "public class MathTests {}",
            ["Dockerfile"] = "FROM alpine\nUSER app"
        };

        var scan = _scanner.Scan("healthy", files);
        Assert.DoesNotContain(scan.Findings, item => item.Severity is DebtSeverity.High or DebtSeverity.Critical);
        Assert.True(scan.Score >= 90);
    }
}
