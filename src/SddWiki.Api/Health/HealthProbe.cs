namespace SddWiki.Api.Health;

/// <summary>
/// `dotnet SddWiki.Api.dll --health-check` asks the running app for /health/ready and exits 0 or 1.
/// The Docker HEALTHCHECK uses it: the aspnet image has neither curl nor wget.
/// </summary>
internal static class HealthProbe
{
    public const string Argument = "--health-check";

    // one request per process run: a static client, nothing to dispose before the process exits
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(3) };

    public static async Task<int> RunAsync()
    {
        // ASPNETCORE_HTTP_PORTS is set in the aspnet image (8080); the first port is enough
        var port = (Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080").Split(';', ',')[0];
        try
        {
            using var response = await Client.GetAsync(new Uri($"http://127.0.0.1:{port}{ApiEndpoints.Health.Ready}"));
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (HttpRequestException)
        {
            return 1;
        }
        catch (TaskCanceledException)
        {
            return 1;
        }
    }
}
