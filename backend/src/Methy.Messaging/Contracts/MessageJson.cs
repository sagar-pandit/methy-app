using System.Text.Json;
using System.Text.Json.Serialization;

namespace Methy.Messaging.Contracts;

/// <summary>How message bodies are written and read.</summary>
public static class MessageJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        // A missing value is refused, not read as zero or nothing.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };
}
