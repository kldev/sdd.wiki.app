namespace SddWiki.Api.Startup.Pipeline;

public static class SpaHosting
{
    extension(WebApplication app)
    {
        /// <summary>
        /// The React SPA built by Vite into wwwroot: static files, and index.html for every other path so the
        /// client router handles it. Unknown /api paths stay a JSON 404 instead of returning the page.
        /// </summary>
        public void MapWikiSpa()
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
            app.Map(ApiEndpoints.Prefix + "/{**rest}", () => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound));
            app.MapFallbackToFile("index.html");
            // page addresses end in .md (/docs/ord/README.md), which the fallback above skips as "a file"
            app.MapFallbackToFile("/docs/{**path}", "index.html");
        }
    }
}
