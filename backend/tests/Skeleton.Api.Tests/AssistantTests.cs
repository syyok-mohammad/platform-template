namespace Skeleton.Api.Tests;

public sealed class AssistantTests
{
    [Fact]
    public async Task Assistant_answers_with_the_fake_model()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        client.UseToken(await TestClient.SignInAsAdminAsync(client));
        var answer = await client.PostJsonAsync("/api/v1/assistant/chat", new { message = "Hello" });
        Assert.Contains("fake model", answer["answer"]!.GetValue<string>(), StringComparison.Ordinal);
    }
}
