using System.Net;

namespace Skeleton.Api.Tests;

public sealed class PlatformTests
{
    [Fact]
    public async Task Health_and_features_are_anonymous()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        var features = await client.GetJsonAsync("/api/v1/platform/features");
        Assert.True(features["features"]!["localAccounts"]!["enabled"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Api_requires_a_token_by_default()
    {
        await using var factory = new ApiFactory();
        var response = await factory.CreateClient().GetAsync("/api/v1/sample/requests");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Local_admin_changes_password_enrols_totp_and_manages_users()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var signedIn = await TestClient.SignInAsAdminAsync(client);
        client.UseToken(signedIn);

        var me = await client.GetJsonAsync("/api/v1/me");
        Assert.Equal("admin", me["userName"]!.GetValue<string>());
        Assert.Contains("otp", me["amr"]!.AsArray().Select(a => a!.GetValue<string>()));

        var created = await client.PostJsonAsync("/api/v1/platform/users", new { userName = "jane.doe", displayName = "Jane Doe", roles = new[] { "Member" } }, 201);
        Assert.False(string.IsNullOrEmpty(created["temporaryPassword"]!.GetValue<string>()));
        var users = await client.GetJsonAsync("/api/v1/platform/users");
        Assert.Equal(2, users["total"]!.GetValue<int>());
        Assert.Equal("admin", users["items"]![0]!["userName"]!.GetValue<string>());
        await client.GetJsonAsync("/api/v1/platform/users?sort=password", 400);
    }

    [Fact]
    public async Task Totp_can_be_switched_off()
    {
        await using var factory = new ApiFactory().With("Identity:Local:TwoFactor:Enabled", "false");
        var client = factory.CreateClient();
        var signedIn = await TestClient.SignInAsAdminAsync(client);
        Assert.Null(signedIn["recoveryCodes"]);
        client.UseToken(signedIn);
        var setup = await client.PostAsync("/api/v1/me/two-factor/setup", null);
        Assert.Equal(HttpStatusCode.BadRequest, setup.StatusCode);
    }

    [Fact]
    public async Task Local_accounts_can_be_switched_off()
    {
        await using var factory = new ApiFactory().With("Identity:Local:Enabled", "false");
        var client = factory.CreateClient();
        var providers = await client.GetJsonAsync("/api/v1/auth/providers");
        Assert.DoesNotContain("local", providers["providers"]!.AsArray().Select(p => p!["name"]!.GetValue<string>()));
        await client.PostJsonAsync("/api/v1/auth/login", new { provider = "local", userName = "admin", password = TestClient.DevAdminPassword }, 400);
    }

    [Fact]
    public async Task Wrong_passwords_lock_the_account()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        for (var i = 0; i < 4; i++)
            await client.PostJsonAsync("/api/v1/auth/login", new { provider = "local", userName = "admin", password = "wrong-password" }, 401);
        await client.PostJsonAsync("/api/v1/auth/login", new { provider = "local", userName = "admin", password = "wrong-password" }, 423);
        await client.PostJsonAsync("/api/v1/auth/login", new { provider = "local", userName = "admin", password = TestClient.DevAdminPassword }, 423);
    }
}
