using System.Text.RegularExpressions;
using System.Xml.Linq;
using TechDebt.Core.Models;

namespace TechDebt.Core.Scanning;

public sealed class MissingCiCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        if (context.Files.Keys.Any(path => path.Contains(".github/workflows/", StringComparison.OrdinalIgnoreCase)
                                           || path.Contains("azure-pipelines", StringComparison.OrdinalIgnoreCase)))
        {
            yield break;
        }

        yield return new DebtFinding("NO_CI", DebtCategory.CiCd, DebtSeverity.High, "No CI pipeline",
            "Repository has no GitHub Actions or Azure Pipelines definition.", null,
            "Add .github/workflows/ci.yml with restore, build, and test.");
    }
}

public sealed class MissingTestsCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        var hasProd = context.Matching(".csproj").Any(item => !item.Key.Contains("test", StringComparison.OrdinalIgnoreCase));
        var hasTests = context.Files.Keys.Any(path =>
            path.Contains(".Tests/", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("Tests.cs", StringComparison.OrdinalIgnoreCase));
        if (!hasProd || hasTests)
        {
            yield break;
        }

        yield return new DebtFinding("NO_TESTS", DebtCategory.Testing, DebtSeverity.High, "No automated tests",
            "Production projects exist but no test project or *Tests.cs files were found.", null,
            "Add an xUnit project covering domain logic.");
    }
}

public sealed class MissingReadmeCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        if (context.Files.Keys.Any(path => Path.GetFileName(path).StartsWith("README", StringComparison.OrdinalIgnoreCase)))
        {
            yield break;
        }

        yield return new DebtFinding("NO_README", DebtCategory.Documentation, DebtSeverity.Medium, "Missing README",
            "Founders and new hires have no root README.", "README.md", "Document how to run, test, and deploy.");
    }
}

public sealed class SecretScanCheck : IDebtCheck
{
    private static readonly Regex Secret = new(
        "(api[_-]?key|secret|password|connectionstring)\\s*=\\s*[\"'][^\"']{8,}[\"']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        foreach (var file in context.Files.Where(item =>
                     item.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                     || item.Key.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                     || item.Key.EndsWith(".env", StringComparison.OrdinalIgnoreCase)))
        {
            if (!Secret.IsMatch(file.Value))
            {
                continue;
            }

            yield return new DebtFinding("SECRET", DebtCategory.Security, DebtSeverity.Critical, "Hardcoded secret",
                "A secret-like assignment was found in source.", file.Key,
                "Move secrets to environment variables, user-secrets, or a vault.");
        }
    }
}

public sealed class BackupStrategyCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        var docs = string.Join('\n', context.Files.Where(item =>
            item.Key.EndsWith(".md", StringComparison.OrdinalIgnoreCase)).Select(item => item.Value));
        if (docs.Contains("backup", StringComparison.OrdinalIgnoreCase)
            || context.Files.Keys.Any(path => path.Contains("backup", StringComparison.OrdinalIgnoreCase)))
        {
            yield break;
        }

        yield return new DebtFinding("NO_BACKUP", DebtCategory.Backup, DebtSeverity.High, "No backup strategy",
            "No backup runbook or backup configuration was found.", null,
            "Document restore RPO/RTO and automate datastore backups.");
    }
}

public sealed class DependabotCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        if (context.Files.Keys.Any(path => path.Contains("dependabot", StringComparison.OrdinalIgnoreCase)))
        {
            yield break;
        }

        yield return new DebtFinding("NO_DEPENDABOT", DebtCategory.Dependency, DebtSeverity.Medium, "No dependency automation",
            "Dependabot/Renovate config is missing.", ".github/dependabot.yml",
            "Enable Dependabot for NuGet and GitHub Actions.");
    }
}

public sealed class DockerfileRootCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        foreach (var file in context.Matching("Dockerfile"))
        {
            if (file.Value.Contains("USER ", StringComparison.Ordinal))
            {
                continue;
            }

            yield return new DebtFinding("DOCKER_ROOT", DebtCategory.Cloud, DebtSeverity.Medium, "Container runs as root",
                "Dockerfile never switches user.", file.Key, "Add a non-root USER instruction.");
        }
    }
}

public sealed class PreviewPackageCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        foreach (var file in context.Matching(".csproj"))
        {
            XDocument document;
            try
            {
                document = XDocument.Parse(file.Value);
            }
            catch
            {
                continue;
            }

            foreach (var package in document.Descendants("PackageReference"))
            {
                var id = package.Attribute("Include")?.Value ?? "";
                var version = package.Attribute("Version")?.Value ?? "";
                if (version.Contains("preview", StringComparison.OrdinalIgnoreCase)
                    || version.Contains("beta", StringComparison.OrdinalIgnoreCase)
                    || version.Contains("rc", StringComparison.OrdinalIgnoreCase))
                {
                    yield return new DebtFinding("PREVIEW_PACKAGE", DebtCategory.Dependency, DebtSeverity.Medium,
                        $"Preview package {id}", $"{id} {version} is not a stable release.", file.Key,
                        "Pin a stable version before production.");
                }
            }
        }
    }
}

public sealed class GitignoreCheck : IDebtCheck
{
    public IEnumerable<DebtFinding> Run(ScanContext context)
    {
        var ignore = context.Files.FirstOrDefault(item => Path.GetFileName(item.Key).Equals(".gitignore", StringComparison.OrdinalIgnoreCase));
        if (ignore.Key is null)
        {
            yield return new DebtFinding("NO_GITIGNORE", DebtCategory.CiCd, DebtSeverity.Medium, "Missing .gitignore",
                "Build artifacts may be committed.", ".gitignore", "Add the standard .NET gitignore.");
            yield break;
        }

        if (!ignore.Value.Contains("bin/", StringComparison.OrdinalIgnoreCase)
            || !ignore.Value.Contains("obj/", StringComparison.OrdinalIgnoreCase))
        {
            yield return new DebtFinding("WEAK_GITIGNORE", DebtCategory.CiCd, DebtSeverity.Low, "Incomplete .gitignore",
                ".gitignore does not ignore bin/ and obj/.", ignore.Key, "Ignore bin/ and obj/.");
        }
    }
}
