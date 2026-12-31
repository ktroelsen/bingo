using System.Text.Json;
using System.Text.Json.Serialization;

namespace NytaarsBingo.Api.Storage;

// How everything in App_Data and every API answer is written: camelCase, enums as strings.
public static class AppJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
