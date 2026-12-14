using System.Net;
using System.Text.Json;

namespace SddWiki.Api.Tests;

[Collection(ApiTestGroup.Name)]
public sealed class HostingTests(ApiFactory api)
{
    private readonly HttpClient _client = api.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Live_answers_without_the_database()
    {
        var response = await _client.GetAsync(ApiEndpoints.Health.Live, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_answers_on_a_migrated_database()
    {
        var response = await _client.GetAsync(ApiEndpoints.Health.Ready, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_refuses_traffic_until_the_migrator_has_run()
    {
        using var client = await api.CreateClientOnEmptyDatabaseAsync();

        var response = await client.GetAsync(ApiEndpoints.Health.Ready, Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("/docs/ord/notes")]
    [InlineData("/docs/ord/README.md")]
    [InlineData("/specs?spec=8&tab=design")]
    public async Task A_client_route_returns_the_spa_page(string path)
    {
        var response = await _client.GetAsync(path, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ApiFactory.IndexHtml, await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task An_unknown_api_path_is_a_json_404_not_the_page()
    {
        var response = await _client.GetAsync(ApiEndpoints.Prefix + "/nothing-here", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_openapi_document_is_served()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>(ApiEndpoints.OpenApi, Ct);

        Assert.StartsWith("3.", document.GetProperty("openapi").GetString(), StringComparison.Ordinal);
    }
}
