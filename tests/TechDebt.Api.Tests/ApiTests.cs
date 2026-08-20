using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TechDebt.Api.Tests;

public sealed class ApiTests : IClassFixture<TestingFactory>
{
    private readonly HttpClient _client;
    public ApiTests(TestingFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Sample_scan_is_persisted()
    {
        var response = await _client.PostAsync("/api/scans/sample", null);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("findings").GetArrayLength() >= 1);
        (await _client.GetAsync("/api/scans")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Local_scan_requires_directory()
    {
        var response = await _client.PostAsJsonAsync("/api/scans/local", new { path = "C:\\missing-debt-path" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Health_ok() =>
        Assert.Contains("technical-debt-tracker", await (await _client.GetAsync("/api/health")).Content.ReadAsStringAsync());
}

public sealed class TestingFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:App", "Data Source=" + Path.Combine(Path.GetTempPath(), "debt-" + Guid.NewGuid().ToString("N") + ".db"));
}
