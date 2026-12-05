using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using zFaceIt7MC.Configuration;
using zFaceIt7MC.Models;

namespace zFaceIt7MC.Services;

public sealed class FaceitApiService : IFaceitApiService
{
    private readonly IOptionsMonitor<FaceitConfig> _configMonitor;
    private readonly ILogger<FaceitApiService> _logger;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _rateLimiter;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public FaceitApiService(
        IOptionsMonitor<FaceitConfig> configMonitor,
        ILogger<FaceitApiService> logger)
    {
        _configMonitor = configMonitor;
        _logger = logger;

        var config = _configMonitor.CurrentValue;
        var maxConcurrent = Math.Max(1, config.MaxConcurrentRequests);
        _rateLimiter = new SemaphoreSlim(maxConcurrent, maxConcurrent);

        _httpClient = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 10
        })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(3, config.RequestTimeoutSeconds))
        };
    }

    public async Task<PlayerFaceitRecord?> FetchPlayerDataAsync(ulong steamId, bool defaultShowStatus, CancellationToken ct = default)
    {
        var record = new PlayerFaceitRecord
        {
            SteamId = steamId,
            ShowFaceitLevel = defaultShowStatus,
            LastFetch = DateTime.UtcNow
        };

        if (!await _rateLimiter.WaitAsync(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false))
        {
            _logger.LogWarning("[FaceIT] Rate limit semaphore timeout for SteamID {SteamId}", steamId);
            return null;
        }

        try
        {
            var config = _configMonitor.CurrentValue;
            var sevenMc = config.SevenMcApi;
            var hasFaceitKey = !string.IsNullOrWhiteSpace(config.FaceitApiKey);

            // 1. If 7mc-api is enabled, always try 7mc-api first; fallback to Official FaceIT API on failure.
            if (sevenMc != null && sevenMc.Enabled)
            {
                _logger.LogDebug("[FaceIT] 7mc-api enabled. Querying 7mc-api for SteamID {SteamId}", steamId);
                var success = await TryFetchFrom7mcApiAsync(steamId, sevenMc, record, ct).ConfigureAwait(false);
                if (success)
                {
                    return record;
                }

                if (hasFaceitKey)
                {
                    _logger.LogWarning("[FaceIT] 7mc-api failed for SteamID {SteamId}. Falling back to Official FaceIT API.", steamId);
                    var fallbackSuccess = await TryFetchFromOfficialFaceitAsync(steamId, config.FaceitApiBaseUrl, config.FaceitApiKey, record, ct).ConfigureAwait(false);
                    if (fallbackSuccess)
                    {
                        return record;
                    }
                }

                _logger.LogWarning("[FaceIT] Failed to retrieve data from 7mc-api (and fallback) for SteamID {SteamId}", steamId);
                return null;
            }

            // 2. Default provider: Official FaceIT API v4
            if (hasFaceitKey)
            {
                var success = await TryFetchFromOfficialFaceitAsync(steamId, config.FaceitApiBaseUrl, config.FaceitApiKey, record, ct).ConfigureAwait(false);
                if (success)
                {
                    return record;
                }

                _logger.LogWarning("[FaceIT] Official FaceIT API failed to retrieve data for SteamID {SteamId}", steamId);
                return null;
            }

            _logger.LogWarning("[FaceIT] FaceitApiKey is not configured and 7mc-api is disabled! Cannot fetch stats.");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FaceIT] Unexpected error while fetching player data for SteamID {SteamId}", steamId);
            return null;
        }
        finally
        {
            _rateLimiter.Release();
        }
    }

    private async Task<bool> TryFetchFrom7mcApiAsync(
        ulong steamId,
        SevenMcApiConfig sevenMc,
        PlayerFaceitRecord record,
        CancellationToken ct)
    {
        try
        {
            var baseUrl = string.IsNullOrWhiteSpace(sevenMc.Url)
                ? "https://server.vhming.com"
                : sevenMc.Url.Trim().TrimEnd('/');

            var url = $"{baseUrl}/server/faceit/player/{steamId}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            if (!string.IsNullOrWhiteSpace(sevenMc.ApiKey))
            {
                var headerName = string.IsNullOrWhiteSpace(sevenMc.ApiKeyHeader)
                    ? "API-SERVER-KEY"
                    : sevenMc.ApiKeyHeader.Trim();
                request.Headers.TryAddWithoutValidation(headerName, sevenMc.ApiKey);
            }

            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[FaceIT] 7mc-api returned status code {StatusCode} for SteamID {SteamId}", response.StatusCode, steamId);
                return false;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var apiResult = await JsonSerializer.DeserializeAsync<SevenMcApiResponse>(contentStream, JsonOptions, ct).ConfigureAwait(false);

            if (apiResult?.Success != true || apiResult.Data == null)
            {
                _logger.LogWarning("[FaceIT] 7mc-api returned unsuccessful payload for SteamID {SteamId}: {Message}", steamId, apiResult?.Message);
                return false;
            }

            var data = apiResult.Data;
            record.IsBanned = data.Banned;
            record.IsChallenger = data.Challenger;
            record.Nickname = data.Nickname;
            record.FaceitId = data.FaceitId;
            record.Avatar = data.Avatar;
            record.Kd = data.Kd;
            record.WinRate = data.WinRate;
            record.Matches = data.Matches;
            record.Adr = data.Adr;
            record.RecentResults = data.RecentResults;

            if (!string.IsNullOrEmpty(data.FaceitId) && data.Level.HasValue && data.Level.Value > 0)
            {
                record.HasFaceitAccount = true;
                record.FaceitLevel = data.Level.Value;
                record.FaceitElo = data.Elo ?? 0;
            }
            else
            {
                record.HasFaceitAccount = false;
                record.FaceitLevel = 0;
                record.FaceitElo = 0;
            }

            record.LastFetch = DateTime.UtcNow;
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("[FaceIT] 7mc-api request failed for SteamID {SteamId}: {Message}", steamId, ex.Message);
            return false;
        }
    }

    private async Task<bool> TryFetchFromOfficialFaceitAsync(
        ulong steamId,
        string? configuredBaseUrl,
        string apiKey,
        PlayerFaceitRecord record,
        CancellationToken ct)
    {
        try
        {
            var baseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl)
                ? "https://open.faceit.com/data/v4"
                : configuredBaseUrl.Trim().TrimEnd('/');

            var url = $"{baseUrl}/players?game=cs2&game_player_id={steamId}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                ResetNoAccount(record);
                return true;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[FaceIT] Official API returned status code {StatusCode} for SteamID {SteamId}", response.StatusCode, steamId);
                return false;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var apiResult = await JsonSerializer.DeserializeAsync<OfficialFaceitResponse>(contentStream, JsonOptions, ct).ConfigureAwait(false);

            if (apiResult == null)
            {
                return false;
            }

            record.Nickname = apiResult.Nickname;
            record.FaceitId = apiResult.PlayerId;
            record.Avatar = apiResult.Avatar;
            var playerId = apiResult.PlayerId;

            if (apiResult.Games != null && apiResult.Games.TryGetValue("cs2", out var gameData))
            {
                record.HasFaceitAccount = true;
                record.FaceitLevel = gameData.SkillLevel;
                record.FaceitElo = gameData.FaceitElo;

                if (!string.IsNullOrWhiteSpace(playerId))
                {
                    var banTask = CheckOfficialFaceitBannedAsync(baseUrl, playerId, apiKey, ct);
                    var challengerTask = (gameData.SkillLevel >= 10 && !string.IsNullOrWhiteSpace(gameData.Region))
                        ? CheckOfficialFaceitChallengerAsync(baseUrl, playerId, gameData.Region, apiKey, ct)
                        : Task.FromResult(false);
                    var statsTask = FetchOfficialFaceitStatsAsync(baseUrl, playerId, apiKey, ct);

                    await Task.WhenAll(banTask, challengerTask, statsTask).ConfigureAwait(false);

                    record.IsBanned = await banTask;
                    record.IsChallenger = !record.IsBanned && await challengerTask;

                    var stats = await statsTask;
                    if (stats != null)
                    {
                        record.Matches = stats.Matches;
                        record.WinRate = stats.WinRate;
                        record.Kd = stats.Kd;
                        record.Adr = stats.Adr;
                        record.RecentResults = stats.RecentResults;
                    }
                }
                else
                {
                    record.IsBanned = false;
                    record.IsChallenger = false;
                }
            }
            else
            {
                ResetNoAccount(record);
            }

            record.LastFetch = DateTime.UtcNow;
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("[FaceIT] Official API request failed for SteamID {SteamId}: {Message}", steamId, ex.Message);
            return false;
        }
    }

    private static void ResetNoAccount(PlayerFaceitRecord record)
    {
        record.HasFaceitAccount = false;
        record.FaceitId = null;
        record.FaceitLevel = 0;
        record.FaceitElo = 0;
        record.IsBanned = false;
        record.IsChallenger = false;
        record.Kd = null;
        record.WinRate = null;
        record.Matches = null;
        record.Adr = null;
        record.RecentResults = null;
        record.LastFetch = DateTime.UtcNow;
    }

    private async Task<bool> CheckOfficialFaceitBannedAsync(string baseUrl, string playerId, string apiKey, CancellationToken ct)
    {
        try
        {
            var bansUrl = $"{baseUrl}/players/{playerId}/bans?offset=0&limit=10";
            using var request = new HttpRequestMessage(HttpMethod.Get, bansUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var bansData = await JsonSerializer.DeserializeAsync<OfficialFaceitBansResponse>(contentStream, JsonOptions, ct).ConfigureAwait(false);

            if (bansData?.Items == null || bansData.Items.Count == 0)
            {
                return false;
            }

            foreach (var ban in bansData.Items)
            {
                if (ban.IsActive())
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(ex, "[FaceIT] Failed to query bans for FaceIT player {PlayerId}", playerId);
            return false;
        }
    }

    private async Task<bool> CheckOfficialFaceitChallengerAsync(string baseUrl, string playerId, string region, string apiKey, CancellationToken ct)
    {
        try
        {
            var rankingUrl = $"{baseUrl}/rankings/games/cs2/regions/{region}/players/{playerId}";
            using var request = new HttpRequestMessage(HttpMethod.Get, rankingUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var rankingData = await JsonSerializer.DeserializeAsync<OfficialFaceitRankingResponse>(contentStream, JsonOptions, ct).ConfigureAwait(false);

            return rankingData != null && rankingData.Position > 0 && rankingData.Position <= 1000;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(ex, "[FaceIT] Failed to query regional rankings for FaceIT player {PlayerId} in region {Region}", playerId, region);
            return false;
        }
    }

    private async Task<OfficialLifetimeStats?> FetchOfficialFaceitStatsAsync(string baseUrl, string playerId, string apiKey, CancellationToken ct)
    {
        try
        {
            var statsUrl = $"{baseUrl}/players/{playerId}/stats/cs2";
            using var request = new HttpRequestMessage(HttpMethod.Get, statsUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var statsResponse = await JsonSerializer.DeserializeAsync<OfficialFaceitStatsResponse>(contentStream, JsonOptions, ct).ConfigureAwait(false);
            var lifetime = statsResponse?.Lifetime;
            if (lifetime == null)
            {
                return null;
            }

            var result = new OfficialLifetimeStats
            {
                Matches = TryParseInt(lifetime, "Matches"),
                WinRate = TryParseDouble(lifetime, "Win Rate %"),
                Kd = TryParseDouble(lifetime, "Average K/D Ratio"),
                Adr = TryGetString(lifetime, "ADR"),
                RecentResults = TryParseRecentResults(lifetime, "Recent Results")
            };

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogDebug(ex, "[FaceIT] Failed to query CS2 lifetime stats for FaceIT player {PlayerId}", playerId);
            return null;
        }
    }

    private static int? TryParseInt(Dictionary<string, JsonElement> dict, string key)
    {
        if (!dict.TryGetValue(key, out var element))
            return null;

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var num))
            return num;

        if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        return null;
    }

    private static double? TryParseDouble(Dictionary<string, JsonElement> dict, string key)
    {
        if (!dict.TryGetValue(key, out var element))
            return null;

        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var num))
            return num;

        if (element.ValueKind == JsonValueKind.String && double.TryParse(element.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        return null;
    }

    private static string? TryGetString(Dictionary<string, JsonElement> dict, string key)
    {
        if (!dict.TryGetValue(key, out var element))
            return null;

        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null
        };
    }

    private static List<string>? TryParseRecentResults(Dictionary<string, JsonElement> dict, string key)
    {
        if (!dict.TryGetValue(key, out var element) || element.ValueKind != JsonValueKind.Array)
            return null;

        var results = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            var raw = item.ValueKind == JsonValueKind.String ? item.GetString() : item.GetRawText();
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var normalized = raw.Trim() switch
            {
                "1" => "W",
                "0" => "L",
                var other => other.ToUpperInvariant()
            };
            results.Add(normalized);
        }

        return results.Count > 0 ? results : null;
    }

    public void Dispose()
    {
        _rateLimiter.Dispose();
        _httpClient.Dispose();
    }

    private sealed class OfficialLifetimeStats
    {
        public int? Matches { get; set; }
        public double? WinRate { get; set; }
        public double? Kd { get; set; }
        public string? Adr { get; set; }
        public List<string>? RecentResults { get; set; }
    }
}
