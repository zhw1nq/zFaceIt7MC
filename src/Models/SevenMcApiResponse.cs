using System.Text.Json.Serialization;

namespace zFaceIt7MC.Models;

public sealed class SevenMcApiResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("statusCode")]
    public int StatusCode { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("data")]
    public SevenMcPlayerData? Data { get; set; }
}

public sealed class SevenMcPlayerData
{
    [JsonPropertyName("steamId64")]
    public string? SteamId64 { get; set; }

    [JsonPropertyName("faceitId")]
    public string? FaceitId { get; set; }

    [JsonPropertyName("nickname")]
    public string? Nickname { get; set; }

    [JsonPropertyName("level")]
    public int? Level { get; set; }

    [JsonPropertyName("elo")]
    public int? Elo { get; set; }

    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }

    [JsonPropertyName("kd")]
    public double? Kd { get; set; }

    [JsonPropertyName("winRate")]
    public double? WinRate { get; set; }

    [JsonPropertyName("matches")]
    public int? Matches { get; set; }

    [JsonPropertyName("banned")]
    public bool Banned { get; set; }

    [JsonPropertyName("challenger")]
    public bool Challenger { get; set; }

    [JsonPropertyName("adr")]
    public string? Adr { get; set; }

    [JsonPropertyName("recentResults")]
    public List<string>? RecentResults { get; set; }
}
