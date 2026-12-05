using System.Text.Json.Serialization;

namespace zFaceIt7MC.Configuration;

public sealed class CustomTokenConfig
{
    [JsonPropertyName("Id")]
    public int Id { get; set; }

    [JsonPropertyName("Name")]
    public string Name { get; set; } = "";
}

