using SddWiki.Api.Common.Messaging;

namespace SddWiki.Api.Startup.Services;

public static class ApplicationServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Handlers through Mediator with one transaction per command, and the clock.</summary>
        public void AddWikiApplication()
        {
            builder.Services.AddSingleton(TimeProvider.System);

            // Scoped: handlers take the DbContext. The source generator reads these options at compile time - keep them literal.
            builder.Services.AddMediator(options =>
            {
                options.ServiceLifetime = ServiceLifetime.Scoped;
                options.PipelineBehaviors = [typeof(TransactionBehavior<,>)];
            });
        }
    }
}
