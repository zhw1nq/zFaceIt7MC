using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using zFaceIt7MC.Configuration;
using zFaceIt7MC.Models;

namespace zFaceIt7MC.Services;

public sealed class ScoreboardService : IScoreboardService
{
    private readonly ISwiftlyCore _core;
    private readonly IOptionsMonitor<FaceitConfig> _configMonitor;
    private readonly IPlayerDataService _dataService;
    private readonly ILogger<ScoreboardService> _logger;

    private readonly ConcurrentDictionary<ulong, string> _runtimeTokenOverrides = new();

    public ScoreboardService(
        ISwiftlyCore core,
        IOptionsMonitor<FaceitConfig> configMonitor,
        IPlayerDataService dataService,
        ILogger<ScoreboardService> logger)
    {
        _core = core;
        _configMonitor = configMonitor;
        _dataService = dataService;
        _logger = logger;
    }

    public void SetRuntimeToken(ulong steamId, string tokenValue)
    {
        _runtimeTokenOverrides[steamId] = tokenValue.Trim().ToLowerInvariant();
    }

    public void ClearRuntimeToken(ulong steamId)
    {
        _runtimeTokenOverrides.TryRemove(steamId, out _);
    }

    public void ClearAllRuntimeTokens()
    {
        _runtimeTokenOverrides.Clear();
    }

    public string? GetEffectiveToken(ulong steamId)
    {
        if (_runtimeTokenOverrides.TryGetValue(steamId, out var runtimeToken))
            return runtimeToken;

        var config = _configMonitor.CurrentValue;
        if (config.CustomTokenOverrides != null && config.CustomTokenOverrides.TryGetValue(steamId.ToString(), out var configToken))
            return configToken.Trim().ToLowerInvariant();

        return null;
    }

    public string GetTokenDisplayLabel(string tokenKey)
    {
        if (string.IsNullOrWhiteSpace(tokenKey))
            return "Unknown";

        var trimmed = tokenKey.Trim();
        var config = _configMonitor.CurrentValue;

        if (config.CustomTokens != null)
        {
            foreach (var kvp in config.CustomTokens)
            {
                if (string.Equals(kvp.Key, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kvp.Value.Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return !string.IsNullOrWhiteSpace(kvp.Value.Name) ? kvp.Value.Name : kvp.Key;
                }
            }
        }

        if (string.Equals(trimmed, "ban", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "banned", StringComparison.OrdinalIgnoreCase))
        {
            return "Banned";
        }

        if (string.Equals(trimmed, "challenger", StringComparison.OrdinalIgnoreCase))
        {
            return "Challenger";
        }

        if (string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "unranked", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
        {
            return "Unranked";
        }

        if (int.TryParse(trimmed, out var lvl) && lvl >= 1 && lvl <= 10)
        {
            return $"Level {lvl}";
        }

        return trimmed;
    }

    public int ResolveCoinId(PlayerFaceitRecord record)
    {
        var config = _configMonitor.CurrentValue;

        if (!record.ShowFaceitLevel)
            return 0;

        // Check if there is a custom token override (command or config)
        var customToken = GetEffectiveToken(record.SteamId);
        if (!string.IsNullOrEmpty(customToken))
        {
            if (customToken == "ban" || customToken == "banned")
                return config.BannedCoinId;

            if (customToken == "challenger")
                return config.ChallengerCoinId;

            if (customToken == "null" || customToken == "unranked" || customToken == "none")
                return config.NullCoinId;

            if (config.LevelCoins.TryGetValue(customToken, out var tokenLevelCoin))
                return tokenLevelCoin;

            if (config.CustomTokens != null)
            {
                foreach (var kvp in config.CustomTokens)
                {
                    if (string.Equals(kvp.Key, customToken, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(kvp.Value.Name, customToken, StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value.Id;
                    }
                }
            }

            if (int.TryParse(customToken, out var directCoinId) && directCoinId > 0)
                return directCoinId;

            return config.NullCoinId;
        }

        // Real API data resolution
        if (record.IsBanned)
            return config.BannedCoinId;

        if (record.IsChallenger)
            return config.ChallengerCoinId;

        if (record.HasFaceitAccount && record.FaceitLevel > 0)
        {
            if (config.LevelCoins.TryGetValue(record.FaceitLevel.ToString(), out var coinId))
                return coinId;

            return 0;
        }

        return config.NullCoinId;
    }

    public void ApplyCoin(IPlayer player, int coinId)
    {
        try
        {
            if (!player.IsValid || player.IsFakeClient)
                return;

            var controller = player.Controller;
            if (!controller.IsValid)
                return;

            var inventoryServices = controller.InventoryServices;
            if (inventoryServices == null || !inventoryServices.IsValid)
                return;

            // Dirty Check: If slot 5 already has the target coin ID, DO NOTHING!
            var currentCoin = (uint)inventoryServices.Rank[5];
            if (currentCoin == (uint)coinId)
                return;

            for (var i = 0; i < 6; i++)
            {
                inventoryServices.Rank[i] = (MedalRank_t)0;
            }

            inventoryServices.Rank[5] = (MedalRank_t)(uint)coinId;
            inventoryServices.RankUpdated();
            controller!.InventoryServicesUpdated();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[FaceIT] Error applying coin {CoinId} to player {PlayerName}", coinId, player.Name);
        }
    }

    public void RemoveCoin(IPlayer player)
    {
        try
        {
            if (!player.IsValid || player.IsFakeClient)
                return;

            var controller = player.Controller;
            if (!controller.IsValid)
                return;

            var inventoryServices = controller.InventoryServices;
            if (inventoryServices == null || !inventoryServices.IsValid)
                return;

            if ((uint)inventoryServices.Rank[5] == 0)
                return;

            inventoryServices.Rank[5] = (MedalRank_t)0;
            inventoryServices.RankUpdated();
            controller!.InventoryServicesUpdated();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[FaceIT] Error removing coin from player {PlayerName}", player.Name);
        }
    }

    public void RefreshPlayer(IPlayer player)
    {
        if (!player.IsValid || player.IsFakeClient)
            return;

        if (_dataService.TryGetPlayer(player.SteamID, out var record) && record != null)
        {
            var coinId = ResolveCoinId(record);
            ApplyCoin(player, coinId);
        }
    }

    public void RefreshAllPlayers()
    {
        foreach (var player in _core.PlayerManager.GetAllPlayers())
        {
            RefreshPlayer(player);
        }
    }
}
