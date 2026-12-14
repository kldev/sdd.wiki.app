using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol;
using ModelContextProtocol.AspNetCore;
using SddWiki.Api.Features.Mcp;

namespace SddWiki.Api.Startup.Services;

public static class McpServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// The MCP server at /mcp for agents (Claude Code, Claude Desktop): streamable HTTP without sessions, signed in with
        /// a personal access token; the tools call the same commands as the screen.
        /// </summary>
        public void AddWikiMcp()
        {
            // enums as names ("Design", "InProgress"), as in the REST API
            var json = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions);
            json.Converters.Add(new JsonStringEnumConverter());
            builder
                .Services.AddMcpServer(options =>
                    options.ServerInstructions =
                        "SDD Wiki: specs (requirements with EARS acceptance criteria, design, tasks) and wiki pages. "
                        + "Read with list_spaces, list_specs, get_spec, search_pages, read_page. Every change sends the spec's "
                        + "revision; on spec.stale read the spec again and repeat. Codes (SPEC-07, R3, R3.2, T5) are given by "
                        + "the server. Phases, approvals and deleting a spec are left to people."
                )
                .WithHttpTransport(options => options.Stateless = true)
                .WithTools<SpecTools>(json)
                .WithTools<PageTools>(json);
        }
    }
}
