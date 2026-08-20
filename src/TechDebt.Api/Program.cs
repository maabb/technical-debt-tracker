using TechDebt.Core.Scanning;
using TechDebt.Core.Services;
using TechDebt.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddSingleton<DebtScanner>();
builder.Services.AddDbContext<ScanDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("App") ?? "Data Source=App_Data/debt.db"));
builder.Services.AddScoped<IScanStore, SqliteScanStore>();

var app = builder.Build();
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "App_Data"));
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ScanDbContext>().Database.EnsureCreatedAsync();
}

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "technical-debt-tracker", storage = "sqlite" }));
app.MapGet("/api/scans", (IScanStore store, CancellationToken ct) => store.ListAsync(ct));
app.MapGet("/api/scans/{id:guid}", async (Guid id, IScanStore store, CancellationToken ct) =>
{
    var scan = await store.GetAsync(id, ct);
    return scan is null ? Results.NotFound() : Results.Ok(scan);
});
app.MapPost("/api/scans/local", async (LocalScanRequest request, DebtScanner scanner, IScanStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Path) || !Directory.Exists(request.Path))
    {
        return Results.BadRequest(new { error = "A readable directory path is required." });
    }

    var scan = scanner.Scan(request.Path, DebtScanner.ReadTree(request.Path));
    return Results.Ok(await store.SaveAsync(scan, ct));
});
app.MapPost("/api/scans/sample", async (DebtScanner scanner, IScanStore store, CancellationToken ct) =>
{
    var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["src/App/App.csproj"] = """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Newtonsoft.Json" Version="13.0.3-beta1" /></ItemGroup></Project>""",
        ["src/App/Secrets.cs"] = """var apiKey = "sk-live-super-secret";""",
        ["Dockerfile"] = "FROM mcr.microsoft.com/dotnet/aspnet:10.0\nCOPY . /app"
    };
    var scan = scanner.Scan("sample-startup", files);
    return Results.Ok(await store.SaveAsync(scan, ct));
});
app.MapPost("/api/scans/host-cert", async (CertRequest request, IScanStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Host))
    {
        return Results.BadRequest(new { error = "Host is required." });
    }

    var scan = await CertificateProbe.ProbeAsync(request.Host, ct);
    return Results.Ok(await store.SaveAsync(scan, ct));
});

app.Run();
public partial class Program;

public sealed class LocalScanRequest { public string Path { get; set; } = string.Empty; }
public sealed class CertRequest { public string Host { get; set; } = string.Empty; }
