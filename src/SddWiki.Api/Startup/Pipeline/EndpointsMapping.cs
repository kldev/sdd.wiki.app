using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Health;
using SddWiki.Api.Security;
using SddWiki.Api.Security.Oidc;
using SddWiki.Domain.Specs;

namespace SddWiki.Api.Startup.Pipeline;

public static class EndpointsMapping
{
    extension(WebApplication app)
    {
        /// <summary>Authentication, health checks, the OpenAPI document and every feature area's endpoints (<see cref="IEndpointGroup"/>).</summary>
        public void MapWikiEndpoints()
        {
            app.UseStatusCodePages();
            // the OIDC options are read from the database; a failed read (database not ready) is retried here
            app.Use(
                (context, next) =>
                {
                    context.RequestServices.GetRequiredService<OidcOptionsSetup>().RetryIfLoadFailed();
                    return next(context);
                }
            );
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapHealthEndpoints();
            app.MapOpenApi(ApiEndpoints.OpenApi);
            app.MapEndpoints();
            // changes made through MCP are recorded as such in the history of a spec
            app.UseWhen(
                context => context.Request.Path.StartsWithSegments(ApiEndpoints.Mcp),
                branch =>
                    branch.Use(
                        (context, next) =>
                        {
                            ChangeOrigin.Set(ChangeSource.Mcp);
                            return next(context);
                        }
                    )
            );
            app.MapMcp(ApiEndpoints.Mcp).RequireAuthorization(WikiPolicies.Agent);
        }
    }
}
