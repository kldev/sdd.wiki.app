using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace SddWiki.Api.Tests;

/// <summary>Real S3 storage for the backup tests: RustFS, the same image as docker compose. Started once for the class.</summary>
public sealed class RustFsFixture : IAsyncLifetime
{
    public const string AccessKey = "backup-tests";
    public const string SecretKey = "backup-tests-secret";

    private readonly IContainer _rustfs = new ContainerBuilder("rustfs/rustfs:1.0.7")
        .WithEnvironment("RUSTFS_ACCESS_KEY", AccessKey)
        .WithEnvironment("RUSTFS_SECRET_KEY", SecretKey)
        .WithEnvironment("RUSTFS_ADDRESS", ":9000")
        .WithEnvironment("RUSTFS_VOLUMES", "/data")
        .WithPortBinding(9000, assignRandomHostPort: true)
        // S3 without a signature answers 403: enough to know it listens
        .WithWaitStrategy(
            Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request =>
                    request.ForPort(9000).ForPath("/").ForStatusCode(System.Net.HttpStatusCode.Forbidden)
                )
        )
        .Build();

    public string Endpoint => $"http://{_rustfs.Hostname}:{_rustfs.GetMappedPublicPort(9000)}";

    public ValueTask InitializeAsync() => new(_rustfs.StartAsync());

    public ValueTask DisposeAsync() => _rustfs.DisposeAsync();
}
