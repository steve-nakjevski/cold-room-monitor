using System.Text.Json;

namespace ColdRoom.Contracts;

public static class MessageJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
