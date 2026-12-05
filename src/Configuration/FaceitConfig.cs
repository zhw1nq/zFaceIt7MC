using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace zFaceIt7MC.Configuration;

public sealed class FaceitConfig
{
    [JsonPropertyName("FaceitApiKey")]
    public string FaceitApiKey { get; set; } = "";

    [JsonPropertyName("FaceitApiBaseUrl")]
    public string FaceitApiBaseUrl { get; set; } = "https://open.faceit.com/data/v4";

    [ConfigurationKeyName("7mc-api")]
    [JsonPropertyName("7mc-api")]
    public SevenMcApiConfig SevenMcApi { get; set; } = new();

    [JsonPropertyName("RequestTimeoutSeconds")]
    public int RequestTimeoutSeconds { get; set; } = 8;

    [JsonPropertyName("MaxConcurrentRequests")]
    public int MaxConcurrentRequests { get; set; } = 4;

    [JsonPropertyName("LevelCoins")]
    public Dictionary<string, int> LevelCoins { get; set; } = new()
    {
        ["1"] = 1061,
        ["2"] = 1032,
        ["3"] = 1041,
        ["4"] = 1074,
        ["5"] = 1067,
        ["6"] = 1088,
        ["7"] = 1039,
        ["8"] = 1055,
        ["9"] = 1087,
        ["10"] = 1017
    };

    [JsonPropertyName("ChallengerCoinId")]
    public int ChallengerCoinId { get; set; } = 1089;

    [JsonPropertyName("BannedCoinId")]
    public int BannedCoinId { get; set; } = 1018;

    [JsonPropertyName("NullCoinId")]
    public int NullCoinId { get; set; } = 5138;

    [JsonPropertyName("CustomTokens")]
    public Dictionary<string, CustomTokenConfig> CustomTokens { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["lycaon"] = new CustomTokenConfig { Id = 1016, Name = "Lycaon PIN" },
        ["ellen"] = new CustomTokenConfig { Id = 1069, Name = "Ellen PIN" },
        ["thuys"] = new CustomTokenConfig { Id = 1083, Name = "Thuys PIN" },
        ["tnim"] = new CustomTokenConfig { Id = 1070, Name = "tniM PIN" }
    };

    [JsonPropertyName("EnableToggleCommand")]
    public bool EnableToggleCommand { get; set; } = false;

    [JsonPropertyName("EnableLookupCommand")]
    public bool EnableLookupCommand { get; set; } = true;

    [JsonPropertyName("LookupPermission")]
    public string LookupPermission { get; set; } = "";

    [JsonPropertyName("LookupMenuMaxVisibleItems")]
    public int LookupMenuMaxVisibleItems { get; set; } = 5;

    [JsonPropertyName("LookupMenuPlaySound")]
    public bool LookupMenuPlaySound { get; set; } = true;

    [JsonPropertyName("LookupRefreshCooldownSeconds")]
    public int LookupRefreshCooldownSeconds { get; set; } = 900;

    [JsonPropertyName("LookupColors")]
    public LookupColorsConfig LookupColors { get; set; } = new();

    [JsonPropertyName("CustomTokenPermission")]
    public string CustomTokenPermission { get; set; } = "admin.faceit.customtoken";

    [JsonPropertyName("CustomTokenOverrides")]
    public Dictionary<string, string> CustomTokenOverrides { get; set; } = new();

    [JsonPropertyName("CacheExpiryHours")]
    public int CacheExpiryHours { get; set; } = 24;

    [JsonPropertyName("RetryDelayMinutes")]
    public int RetryDelayMinutes { get; set; } = 5;

    [JsonPropertyName("AutoSaveIntervalSeconds")]
    public int AutoSaveIntervalSeconds { get; set; } = 120;

    [JsonPropertyName("SafetyCheckIntervalSeconds")]
    public float SafetyCheckIntervalSeconds { get; set; } = 3.0f;
}
