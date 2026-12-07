using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Skeleton.Modules.Platform.Identity;

namespace Skeleton.Api.Tests;

internal static class TestClient
{
    public const string DevAdminPassword = "Change-Me-Dev-2026!";
    public const string NewAdminPassword = "Brand-New-Secret-77";

    public static async Task<JsonObject> PostJsonAsync(this HttpClient client, string url, object body, int expectedStatus = 200)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expectedStatus == (int)response.StatusCode, $"{url}: expected {expectedStatus}, got {(int)response.StatusCode}: {text}");
        return text.Length == 0 ? [] : JsonNode.Parse(text)!.AsObject();
    }

    public static async Task<JsonNode> GetJsonAsync(this HttpClient client, string url, int expectedStatus = 200)
    {
        var response = await client.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expectedStatus == (int)response.StatusCode, $"{url}: expected {expectedStatus}, got {(int)response.StatusCode}: {text}");
        return text.Length == 0 ? new JsonObject() : JsonNode.Parse(text)!;
    }

    public static void UseToken(this HttpClient client, JsonObject signIn) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", signIn["accessToken"]!.GetValue<string>());

    /// <summary>Dev admin: password change, then TOTP enrolment (PlatformAdmin requires it by default), returns the signed-in response.</summary>
    public static async Task<JsonObject> SignInAsAdminAsync(HttpClient client)
    {
        var login = await client.PostJsonAsync("/api/v1/auth/login", new { provider = "local", userName = "admin", password = DevAdminPassword });
        Assert.Equal(SignInSteps.PasswordChange, login["status"]!.GetValue<string>());
        var changed = await client.PostJsonAsync("/api/v1/auth/password",
            new { stepToken = login["stepToken"]!.GetValue<string>(), currentPassword = DevAdminPassword, newPassword = NewAdminPassword });
        if (changed["status"]!.GetValue<string>() == SignInSteps.Succeeded) return changed;

        Assert.Equal(SignInSteps.TwoFactorEnrollment, changed["status"]!.GetValue<string>());
        var key = Base32.Decode(changed["authenticatorKey"]!.GetValue<string>());
        var code = Totp.Code(key, Totp.StepAt(DateTimeOffset.UtcNow));
        var done = await client.PostJsonAsync("/api/v1/auth/otp/verify", new { stepToken = changed["stepToken"]!.GetValue<string>(), code });
        Assert.Equal(SignInSteps.Succeeded, done["status"]!.GetValue<string>());
        Assert.Equal(10, done["recoveryCodes"]!.AsArray().Count);
        return done;
    }

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web);
}
