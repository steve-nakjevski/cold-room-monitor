using System.Text.Json;

namespace ColdRoom.Contracts;

public static class MessageJson
{
    /// <summary>A message without its room, time or temperature is refused, not read as zero.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };
}
