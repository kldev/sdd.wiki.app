using SddWiki.Api.Common.Endpoints;
using SddWiki.Api.Health;

namespace SddWiki.Api.Startup.Pipeline;

public static class EndpointsMapping
{
    extension(WebApplication app)
    {
        /// <summary>Authentication, health checks, the OpenAPI document and every feature area's endpoints (<see cref="IEndpointGroup"/>).</summary>
        public void MapWikiEndpoints()
        {
            app.UseStatusCodePages();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapHealthEndpoints();
            app.MapOpenApi(ApiEndpoints.OpenApi);
            app.MapEndpoints();
        }
    }
}
