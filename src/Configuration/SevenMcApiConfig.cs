using System.Text.Json.Serialization;

namespace zFaceIt7MC.Configuration;

public sealed class SevenMcApiConfig
{
    [JsonPropertyName("Enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("Url")]
    public string Url { get; set; } = "https://server.vhming.com";

    [JsonPropertyName("ApiKey")]
    public string ApiKey { get; set; } = "";

    [JsonPropertyName("ApiKeyHeader")]
    public string ApiKeyHeader { get; set; } = "API-SERVER-KEY";
}
