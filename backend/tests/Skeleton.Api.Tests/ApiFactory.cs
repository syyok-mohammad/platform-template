using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Skeleton.Api.Tests;

/// <summary>
/// The real host in Development with the in-memory database (one per factory) and the fake model. Settings go through
/// <c>UseSetting</c>, which Program.cs sees before it registers services.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _settings = new()
    {
        ["Database:Provider"] = "InMemory",
        ["Database:ConnectionString"] = "tests-" + Guid.NewGuid().ToString("N"),
        ["Llm:Provider"] = "Fake",
        // Tests exercise every feature, whatever defaults the project was created with; single tests switch them off.
        ["Identity:Local:Enabled"] = "true",
        ["Identity:Local:TwoFactor:Enabled"] = "true",
        ["Identity:Iauth:Enabled"] = "true",
        ["Identity:Iauth:Otp"] = "Server",
        ["InternalAuthClient:Mode"] = "Mock",
        ["Modules:assistant:Enabled"] = "true",
        ["DataProtection:KeysPath"] = Path.Combine(Path.GetTempPath(), "skeleton-tests-keys")
    };

    public ApiFactory With(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
    }
}
