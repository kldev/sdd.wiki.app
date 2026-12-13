using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace SddWiki.Api.Tests;

/// <summary>
/// A real OIDC provider for the external sign-in tests: Keycloak with the realm from dev/keycloak (client "sddwiki",
/// fictional people jonas, lena, grace). Started once for the classes that use it.
/// </summary>
public sealed class KeycloakFixture : IAsyncLifetime
{
    public const string ClientId = "sddwiki";
    public const string ClientSecret = "local-test-secret-not-for-production";

    private readonly IContainer _keycloak = new ContainerBuilder("quay.io/keycloak/keycloak:26.8.2")
        .WithCommand("start-dev", "--import-realm")
        .WithResourceMapping(
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "keycloak", "sddwiki-realm.json")),
            FilePath.Of("/opt/keycloak/data/import/sddwiki-realm.json")
        )
        .WithPortBinding(8080, assignRandomHostPort: true)
        .WithWaitStrategy(
            Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(request => request.ForPort(8080).ForPath("/realms/sddwiki/.well-known/openid-configuration"))
        )
        .Build();

    public string Authority => $"http://{_keycloak.Hostname}:{_keycloak.GetMappedPublicPort(8080)}/realms/sddwiki";

    public ValueTask InitializeAsync() => new(_keycloak.StartAsync());

    public ValueTask DisposeAsync() => _keycloak.DisposeAsync();
}
