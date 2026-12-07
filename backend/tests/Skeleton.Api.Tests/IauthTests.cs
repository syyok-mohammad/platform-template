namespace Skeleton.Api.Tests;

/// <summary>iauth in Mock mode (in-process engine, personas, OTP 123456).</summary>
public sealed class IauthTests
{
    [Fact]
    public async Task Iauth_sign_in_with_email_otp()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var login = await client.PostJsonAsync("/api/v1/auth/login", new { provider = "iauth", userName = "dev.user", password = "any" });
        Assert.Equal("CodeRequired", login["status"]!.GetValue<string>());
        var done = await client.PostJsonAsync("/api/v1/auth/otp/verify", new { stepToken = login["stepToken"]!.GetValue<string>(), code = "123456" });
        Assert.Equal("Succeeded", done["status"]!.GetValue<string>());
        Assert.Equal("iauth", done["user"]!["provider"]!.GetValue<string>());
    }

    [Fact]
    public async Task Iauth_otp_can_be_disabled()
    {
        await using var factory = new ApiFactory().With("Identity:Iauth:Otp", "Disabled");
        var client = factory.CreateClient();
        var login = await client.PostJsonAsync("/api/v1/auth/login", new { provider = "iauth", userName = "dev.user", password = "any" });
        Assert.Equal("Succeeded", login["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task Iauth_can_be_disabled()
    {
        await using var factory = new ApiFactory().With("Identity:Iauth:Enabled", "false");
        var client = factory.CreateClient();
        var providers = await client.GetJsonAsync("/api/v1/auth/providers");
        Assert.DoesNotContain("iauth", providers["providers"]!.AsArray().Select(p => p!["name"]!.GetValue<string>()));
        Assert.Equal("local", providers["defaultProvider"]!.GetValue<string>());
    }
}
