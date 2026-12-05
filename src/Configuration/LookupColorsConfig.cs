using System.Text.Json.Serialization;

namespace zFaceIt7MC.Configuration;

public sealed class LookupColorsConfig
{
    [JsonPropertyName("Level1")]
    public string Level1 { get; set; } = "#CCCCCC";

    [JsonPropertyName("Level2")]
    public string Level2 { get; set; } = "#1CE400";

    [JsonPropertyName("Level3")]
    public string Level3 { get; set; } = "#1CE400";

    [JsonPropertyName("Level4")]
    public string Level4 { get; set; } = "#FFC800";

    [JsonPropertyName("Level5")]
    public string Level5 { get; set; } = "#FFC800";

    [JsonPropertyName("Level6")]
    public string Level6 { get; set; } = "#FFC800";

    [JsonPropertyName("Level7")]
    public string Level7 { get; set; } = "#FFC800";

    [JsonPropertyName("Level8")]
    public string Level8 { get; set; } = "#FF6309";

    [JsonPropertyName("Level9")]
    public string Level9 { get; set; } = "#FF6309";

    [JsonPropertyName("Level10")]
    public string Level10 { get; set; } = "#FE1F00";

    [JsonPropertyName("Challenger")]
    public string Challenger { get; set; } = "#FFD700";

    [JsonPropertyName("Banned")]
    public string Banned { get; set; } = "#FE1F00";

    [JsonPropertyName("Unranked")]
    public string Unranked { get; set; } = "#808080";
}
