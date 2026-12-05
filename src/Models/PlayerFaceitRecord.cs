using System.Text.Json.Serialization;

namespace zFaceIt7MC.Models;

public sealed class PlayerFaceitRecord
{
    [JsonPropertyName("steamId")]
    public ulong SteamId { get; set; }

    [JsonPropertyName("show")]
    public bool ShowFaceitLevel { get; set; } = true;

    [JsonPropertyName("hasAccount")]
    public bool HasFaceitAccount { get; set; }

    [JsonPropertyName("faceitId")]
    public string? FaceitId { get; set; }

    [JsonPropertyName("level")]
    public int FaceitLevel { get; set; }

    [JsonPropertyName("elo")]
    public int FaceitElo { get; set; }

    [JsonPropertyName("banned")]
    public bool IsBanned { get; set; }

    [JsonPropertyName("challenger")]
    public bool IsChallenger { get; set; }

    [JsonPropertyName("nickname")]
    public string? Nickname { get; set; }

    [JsonPropertyName("avatar")]
    public string? Avatar { get; set; }

    [JsonPropertyName("kd")]
    public double? Kd { get; set; }

    [JsonPropertyName("winRate")]
    public double? WinRate { get; set; }

    [JsonPropertyName("matches")]
    public int? Matches { get; set; }

    [JsonPropertyName("adr")]
    public string? Adr { get; set; }

    [JsonPropertyName("recentResults")]
    public List<string>? RecentResults { get; set; }

    [JsonPropertyName("lastFetch")]
    public DateTime LastFetch { get; set; } = DateTime.MinValue;
}
