using Microsoft.AspNetCore.OpenApi;
using SddWiki.Api.Health;

namespace SddWiki.Api.Startup.Services;

public static class ApiServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Errors as application/problem+json, the OpenAPI document and the health checks.</summary>
        public void AddWikiApi()
        {
            builder.Services.AddProblemDetails();
            builder.Services.AddOpenApi(options =>
            {
                // Slice types are nested (CreatePage.Request): name the schema after the slice, or every slice's Request collapses into one.
                options.CreateSchemaReferenceId = type =>
                    type.Type is { IsNested: true, DeclaringType: { } slice }
                        ? slice.Name + type.Type.Name
                        : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
            });
            builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: [HealthEndpoints.ReadyTag]);
        }
    }
}
