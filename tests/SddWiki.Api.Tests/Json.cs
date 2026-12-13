using System.Text.Json;
using System.Text.Json.Serialization;

namespace SddWiki.Api.Tests;

/// <summary>The API's JSON settings on the client side: web defaults and enums as names.</summary>
internal static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
