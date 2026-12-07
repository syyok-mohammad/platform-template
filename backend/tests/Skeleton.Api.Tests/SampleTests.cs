namespace Skeleton.Api.Tests;

public sealed class SampleTests
{
    [Fact]
    public async Task Sample_request_is_validated_created_and_counted()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        client.UseToken(await TestClient.SignInAsAdminAsync(client));

        var invalid = await client.PostJsonAsync("/api/v1/sample/requests", new { title = "", notifyByEmail = true }, 400);
        Assert.NotNull(invalid["errors"]!["title"]);
        Assert.NotNull(invalid["errors"]!["contactEmail"]);

        var created = await client.PostJsonAsync("/api/v1/sample/requests", new
        {
            title = "New laptop", category = "Hardware", priority = "High", tags = new[] { "it" }, estimatedCost = 4500.5m, progress = 10,
            dueDate = "2027-01-31", notifyByEmail = true, contactEmail = "jane@example.org"
        }, 201);
        Assert.StartsWith("SR-", created["reference"]!.GetValue<string>(), StringComparison.Ordinal);

        var stats = await client.GetJsonAsync("/api/v1/sample/requests/stats");
        Assert.Equal(1, stats["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task Sample_list_is_paged_and_sorted_on_the_server()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        client.UseToken(await TestClient.SignInAsAdminAsync(client));
        foreach (var title in new[] { "Bravo", "Alpha", "Charlie" })
            await client.PostJsonAsync("/api/v1/sample/requests", new { title, category = "Data", priority = "Low", progress = 0 }, 201);

        var page = await client.GetJsonAsync("/api/v1/sample/requests?page=1&pageSize=2&sort=title");
        Assert.Equal(3, page["total"]!.GetValue<int>());
        Assert.Equal(2, page["pageSize"]!.GetValue<int>());
        Assert.Equal(["Alpha", "Bravo"], page["items"]!.AsArray().Select(i => i!["title"]!.GetValue<string>()));

        var second = await client.GetJsonAsync("/api/v1/sample/requests?page=2&pageSize=2&sort=-title");
        Assert.Equal("Alpha", second["items"]![0]!["title"]!.GetValue<string>());

        var capped = await client.GetJsonAsync("/api/v1/sample/requests?pageSize=100000");
        Assert.Equal(100, capped["pageSize"]!.GetValue<int>());

        var bad = await client.GetJsonAsync("/api/v1/sample/requests?sort=secret", 400);
        Assert.Equal("common.invalid_sort", bad["code"]!.GetValue<string>());
    }
}
