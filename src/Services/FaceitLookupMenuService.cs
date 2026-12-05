using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using zFaceIt7MC.Configuration;
using zFaceIt7MC.Models;

namespace zFaceIt7MC.Services;

public sealed class FaceitLookupMenuService : IFaceitLookupMenuService
{
    private readonly ISwiftlyCore _core;
    private readonly IOptionsMonitor<FaceitConfig> _configMonitor;
    private readonly IPlayerDataService _dataService;
    private readonly IFaceitApiService _apiService;
    private readonly IScoreboardService _scoreboardService;
    private readonly ITranslationHelper _translationHelper;
    private readonly ILogger<FaceitLookupMenuService> _logger;

    private readonly ConcurrentDictionary<ulong, byte> _refreshingPlayers = new();
    private readonly ConcurrentDictionary<ulong, DateTime> _lastManualRefreshUtc = new();

    public FaceitLookupMenuService(
        ISwiftlyCore core,
        IOptionsMonitor<FaceitConfig> configMonitor,
        IPlayerDataService dataService,
        IFaceitApiService apiService,
        IScoreboardService scoreboardService,
        ITranslationHelper translationHelper,
        ILogger<FaceitLookupMenuService> logger)
    {
        _core = core;
        _configMonitor = configMonitor;
        _dataService = dataService;
        _apiService = apiService;
        _scoreboardService = scoreboardService;
        _translationHelper = translationHelper;
        _logger = logger;
    }

    public void OpenPlayerListMenu(IPlayer viewer)
    {
        if (!viewer.IsValid || viewer.IsFakeClient)
            return;

        var config = _configMonitor.CurrentValue;
        var players = _core.PlayerManager.GetAllPlayers()
            .Where(p => p.IsValid && !p.IsFakeClient)
            .OrderByDescending(p =>
            {
                if (_dataService.TryGetPlayer(p.SteamID, out var r) && r != null)
                {
                    if (r.IsChallenger) return 100000;
                    if (r.IsBanned) return -1;
                    return r.FaceitElo > 0 ? r.FaceitElo : r.FaceitLevel;
                }
                return 0;
            })
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var builder = _core.Menu.CreateMenu("zfaceit7mc.lookup")
            .WithTitle(_translationHelper.GetPlayerString(viewer, "menu_lookup_title"))
            .WithItemsPerPage(Math.Max(1, config.LookupMenuMaxVisibleItems));

        if (players.Count == 0)
        {
            builder.Add(new TextComponent(_translationHelper.GetPlayerString(viewer, "menu_no_players")));
        }
        else
        {
            foreach (var target in players)
            {
                var targetSteamId = target.SteamID;
                var targetName = target.Name;
                var (summaryText, colorHex) = FormatPlayerSummary(viewer, targetName, targetSteamId, config.LookupColors);

                var submenu = new SubmenuComponent(summaryText, session =>
                    BuildPlayerDetailMenu(session.Player, targetName, targetSteamId))
                {
                    Style = MenuTextStyle.Default.WithColor(colorHex),
                    PlaySound = config.LookupMenuPlaySound
                };

                builder.Add(submenu);
            }
        }

        var menu = builder.Build();
        menu.Open(viewer);
    }

    public void OpenPlayerDetailMenu(IPlayer viewer, IPlayer target)
    {
        if (!viewer.IsValid || viewer.IsFakeClient)
            return;

        var menu = BuildPlayerDetailMenu(viewer, target.Name, target.SteamID);
        menu.Open(viewer);
    }

    private IMenu BuildPlayerDetailMenu(IPlayer viewer, string targetName, ulong targetSteamId)
    {
        var config = _configMonitor.CurrentValue;
        var builder = _core.Menu.CreateMenu("zfaceit7mc.lookup.detail")
            .WithTitle(_translationHelper.GetPlayerString(viewer, "menu_detail_title", targetName))
            .WithItemsPerPage(Math.Max(1, config.LookupMenuMaxVisibleItems));

        var faceitLine = new ColoredSegmentsTextComponent(session =>
            ResolveFaceitSegments(session.Player, targetSteamId));

        var eloLine = new ColoredSegmentsTextComponent(session =>
            ResolveEloSegments(session.Player, targetSteamId))
        {
            VisibleWhen = _ => HasStatsRecord(targetSteamId)
        };

        var matchesLine = new TextComponent(string.Empty)
        {
            TextProvider = session => ResolveMatchesLine(session.Player, targetSteamId),
            VisibleWhen = _ => HasStatsRecord(targetSteamId)
        };

        var performanceLine = new TextComponent(string.Empty)
        {
            TextProvider = session => ResolvePerformanceLine(session.Player, targetSteamId),
            VisibleWhen = _ => HasStatsRecord(targetSteamId)
        };

        var recentLine = new ColoredSegmentsTextComponent(session =>
            ResolveRecentSegments(session.Player, targetSteamId))
        {
            VisibleWhen = _ => HasStatsRecord(targetSteamId)
        };

        var refreshButton = new ButtonComponent(
            _translationHelper.GetPlayerString(viewer, "menu_refresh_button"),
            async ctx => await HandleRefreshClickAsync(ctx.Session, targetName, targetSteamId).ConfigureAwait(false))
        {
            TextProvider = session => ResolveRefreshButtonText(session.Player, targetSteamId),
            PlaySound = config.LookupMenuPlaySound,
            CloseOnSelect = false
        };

        builder
            .Add(faceitLine)
            .Add(eloLine)
            .Add(matchesLine)
            .Add(performanceLine)
            .Add(recentLine)
            .Add(refreshButton);

        return builder.Build();
    }

    private bool HasStatsRecord(ulong targetSteamId)
    {
        return _dataService.TryGetPlayer(targetSteamId, out var record)
            && record != null
            && record.LastFetch != DateTime.MinValue
            && (record.HasFaceitAccount || record.IsBanned);
    }

    private IReadOnlyList<(string Text, string? ColorHex)> ResolveFaceitSegments(IPlayer viewer, ulong targetSteamId)
    {
        var colors = _configMonitor.CurrentValue.LookupColors;

        if (!_dataService.TryGetPlayer(targetSteamId, out var record) || record == null || record.LastFetch == DateTime.MinValue)
        {
            return [(_translationHelper.GetPlayerString(viewer, "menu_no_data"), colors.Unranked)];
        }

        var prefix = _translationHelper.GetPlayerString(viewer, "menu_detail_faceit_prefix");

        if (!record.HasFaceitAccount && !record.IsBanned)
        {
            var unranked = _translationHelper.GetPlayerString(viewer, "menu_status_unranked");
            return
            [
                (prefix, null),
                (unranked, colors.Unranked)
            ];
        }

        var nickname = string.IsNullOrWhiteSpace(record.Nickname) ? "-" : record.Nickname;
        var statusText = GetStatusText(viewer, record);
        var statusColor = ResolveRecordColor(record, colors);

        return
        [
            ($"{prefix}{nickname} | ", null),
            (statusText, statusColor)
        ];
    }

    private IReadOnlyList<(string Text, string? ColorHex)> ResolveEloSegments(IPlayer viewer, ulong targetSteamId)
    {
        if (!_dataService.TryGetPlayer(targetSteamId, out var record) || record == null)
            return [];

        var colors = _configMonitor.CurrentValue.LookupColors;
        var prefix = _translationHelper.GetPlayerString(viewer, "menu_detail_elo_prefix");
        var eloColor = ResolveEloColor(record, colors);

        return
        [
            (prefix, null),
            (record.FaceitElo.ToString(CultureInfo.InvariantCulture), eloColor)
        ];
    }

    private string ResolveMatchesLine(IPlayer viewer, ulong targetSteamId)
    {
        if (!_dataService.TryGetPlayer(targetSteamId, out var record) || record == null)
            return string.Empty;

        var matchesStr = record.Matches.HasValue ? record.Matches.Value.ToString(CultureInfo.InvariantCulture) : "N/A";
        var winRateStr = record.WinRate.HasValue ? $"{record.WinRate.Value.ToString("0.#", CultureInfo.InvariantCulture)}%" : "N/A";
        return _translationHelper.GetPlayerString(viewer, "menu_detail_matches_wr", matchesStr, winRateStr);
    }

    private string ResolvePerformanceLine(IPlayer viewer, ulong targetSteamId)
    {
        if (!_dataService.TryGetPlayer(targetSteamId, out var record) || record == null)
            return string.Empty;

        var kdStr = record.Kd.HasValue ? record.Kd.Value.ToString("0.00", CultureInfo.InvariantCulture) : "N/A";
        var adrStr = !string.IsNullOrWhiteSpace(record.Adr) ? record.Adr : "N/A";
        return _translationHelper.GetPlayerString(viewer, "menu_detail_kd_adr", kdStr, adrStr);
    }

    private IReadOnlyList<(string Text, string? ColorHex)> ResolveRecentSegments(IPlayer viewer, ulong targetSteamId)
    {
        if (!_dataService.TryGetPlayer(targetSteamId, out var record) || record == null)
            return [];

        var colors = _configMonitor.CurrentValue.LookupColors;
        var prefix = _translationHelper.GetPlayerString(viewer, "menu_detail_recent_prefix");
        var segments = new List<(string Text, string? ColorHex)> { (prefix, null) };

        if (record.RecentResults == null || record.RecentResults.Count == 0)
        {
            segments.Add(("N/A", colors.Unranked));
            return segments;
        }

        for (var i = 0; i < record.RecentResults.Count; i++)
        {
            if (i > 0)
            {
                segments.Add((" ", null));
            }

            var result = record.RecentResults[i].Trim().ToUpperInvariant();
            var color = result switch
            {
                "W" => colors.Level2,
                "L" => colors.Banned,
                _ => colors.Unranked
            };

            segments.Add((result, color));
        }

        return segments;
    }

    private string ResolveRefreshButtonText(IPlayer viewer, ulong targetSteamId)
    {
        var remaining = GetRemainingRefreshCooldownSeconds(targetSteamId);
        if (remaining > 0)
        {
            return _translationHelper.GetPlayerString(viewer, "menu_refresh_cooldown_button", remaining);
        }

        return _translationHelper.GetPlayerString(viewer, "menu_refresh_button");
    }

    private int GetRemainingRefreshCooldownSeconds(ulong targetSteamId)
    {
        var cooldownSeconds = Math.Max(0, _configMonitor.CurrentValue.LookupRefreshCooldownSeconds);
        if (cooldownSeconds == 0 || !_lastManualRefreshUtc.TryGetValue(targetSteamId, out var lastRefresh))
            return 0;

        var remaining = TimeSpan.FromSeconds(cooldownSeconds) - (DateTime.UtcNow - lastRefresh);
        return remaining > TimeSpan.Zero ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
    }

    private async Task HandleRefreshClickAsync(IMenuSession session, string targetName, ulong targetSteamId)
    {
        var viewer = session.Player;
        var remaining = GetRemainingRefreshCooldownSeconds(targetSteamId);
        if (remaining > 0)
        {
            await _translationHelper.SendPlayerMessageAsync(viewer, "lookup_refresh_cooldown", remaining, targetName).ConfigureAwait(false);
            _core.Scheduler.NextTick(() =>
            {
                if (session.IsOpen)
                {
                    session.Invalidate();
                }
            });
            return;
        }

        if (!_refreshingPlayers.TryAdd(targetSteamId, 0))
        {
            await _translationHelper.SendPlayerMessageAsync(viewer, "lookup_refreshing").ConfigureAwait(false);
            return;
        }

        try
        {
            await _translationHelper.SendPlayerMessageAsync(viewer, "lookup_refreshing").ConfigureAwait(false);

            var showStatus = true;
            if (_dataService.TryGetPlayer(targetSteamId, out var existing) && existing != null)
            {
                showStatus = existing.ShowFaceitLevel;
            }

            var updated = await _apiService.FetchPlayerDataAsync(targetSteamId, showStatus).ConfigureAwait(false);
            if (updated != null)
            {
                _lastManualRefreshUtc[targetSteamId] = DateTime.UtcNow;
                _dataService.UpdatePlayer(updated);
                _core.Scheduler.NextTick(() =>
                {
                    var target = _core.PlayerManager.GetPlayerFromSteamId(targetSteamId);
                    if (target != null && target.IsValid)
                    {
                        _scoreboardService.RefreshPlayer(target);
                    }

                    if (session.IsOpen)
                    {
                        session.Invalidate();
                    }
                });

                await _translationHelper.SendPlayerMessageAsync(viewer, "lookup_refreshed", targetName).ConfigureAwait(false);
            }
            else
            {
                await _translationHelper.SendPlayerMessageAsync(viewer, "error").ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[FaceIT] Error refreshing lookup data for SteamID {SteamId}", targetSteamId);
            await _translationHelper.SendPlayerMessageAsync(viewer, "error").ConfigureAwait(false);
        }
        finally
        {
            _refreshingPlayers.TryRemove(targetSteamId, out _);
        }
    }

    private (string Text, string? ColorHex) FormatPlayerSummary(
        IPlayer viewer,
        string playerName,
        ulong steamId,
        LookupColorsConfig colors)
    {
        if (!_dataService.TryGetPlayer(steamId, out var record) || record == null || record.LastFetch == DateTime.MinValue)
        {
            return (playerName, colors.Unranked);
        }

        if (record.IsBanned)
        {
            // Banned players display in red without a [BANNED] tag in the list
            return (playerName, colors.Banned);
        }

        if (record.IsChallenger)
        {
            var challenger = _translationHelper.GetPlayerString(viewer, "menu_status_challenger");
            return ($"{playerName} [{challenger} | {record.FaceitElo}]", colors.Challenger);
        }

        if (record.HasFaceitAccount && record.FaceitLevel > 0)
        {
            var levelColor = ResolveRecordColor(record, colors);
            return ($"{playerName} [Lvl {record.FaceitLevel} | {record.FaceitElo}]", levelColor);
        }

        return (playerName, colors.Unranked);
    }

    private static string ResolveRecordColor(PlayerFaceitRecord? record, LookupColorsConfig colors)
    {
        if (record == null || record.LastFetch == DateTime.MinValue)
            return colors.Unranked;

        if (record.IsBanned)
            return colors.Banned;

        return ResolveEloColor(record, colors);
    }

    private static string ResolveEloColor(PlayerFaceitRecord? record, LookupColorsConfig colors)
    {
        if (record == null || record.LastFetch == DateTime.MinValue)
            return colors.Unranked;

        if (record.IsChallenger)
            return colors.Challenger;

        var level = record.FaceitLevel > 0
            ? record.FaceitLevel
            : InferLevelFromElo(record.FaceitElo);

        if (level > 0)
        {
            return level switch
            {
                1 => colors.Level1,
                2 => colors.Level2,
                3 => colors.Level3,
                4 => colors.Level4,
                5 => colors.Level5,
                6 => colors.Level6,
                7 => colors.Level7,
                8 => colors.Level8,
                9 => colors.Level9,
                >= 10 => colors.Level10,
                _ => colors.Unranked
            };
        }

        return colors.Unranked;
    }

    private static int InferLevelFromElo(int elo)
    {
        if (elo <= 0) return 0;
        if (elo <= 500) return 1;
        if (elo <= 750) return 2;
        if (elo <= 900) return 3;
        if (elo <= 1050) return 4;
        if (elo <= 1200) return 5;
        if (elo <= 1350) return 6;
        if (elo <= 1530) return 7;
        if (elo <= 1750) return 8;
        if (elo <= 2000) return 9;
        return 10;
    }

    private string GetStatusText(IPlayer viewer, PlayerFaceitRecord record)
    {
        if (record.IsBanned)
            return _translationHelper.GetPlayerString(viewer, "menu_status_banned");

        if (record.IsChallenger)
            return _translationHelper.GetPlayerString(viewer, "menu_status_challenger");

        if (record.HasFaceitAccount && record.FaceitLevel > 0)
            return $"Level {record.FaceitLevel}";

        return _translationHelper.GetPlayerString(viewer, "menu_status_unranked");
    }

    public void Dispose()
    {
        _core.Menu.CloseAll();
    }

    private sealed class ColoredSegmentsTextComponent : TextComponent
    {
        private readonly Func<IMenuSession, IReadOnlyList<(string Text, string? ColorHex)>> _segmentsProvider;

        public ColoredSegmentsTextComponent(
            Func<IMenuSession, IReadOnlyList<(string Text, string? ColorHex)>> segmentsProvider)
            : base(string.Empty)
        {
            _segmentsProvider = segmentsProvider;
        }

        public override MenuNode Render(IMenuComponentRenderContext context)
        {
            var baseNode = base.Render(context);
            var segments = _segmentsProvider(context.Session);
            var textNodes = segments
                .Where(s => !string.IsNullOrEmpty(s.Text))
                .Select(s => (MenuNode)new MenuTextNode(
                    s.Text,
                    string.IsNullOrEmpty(s.ColorHex)
                        ? MenuTextStyle.Default
                        : MenuTextStyle.Default.WithColor(s.ColorHex)));

            if (baseNode is MenuLineNode baseLine)
            {
                var nodes = new List<MenuNode>(baseLine.Children);
                var lastTextIndex = nodes.FindLastIndex(n => n is MenuTextNode);
                if (lastTextIndex >= 0)
                {
                    nodes.RemoveAt(lastTextIndex);
                    nodes.InsertRange(lastTextIndex, textNodes);
                }
                else
                {
                    nodes.AddRange(textNodes);
                }

                return new MenuLineNode(nodes);
            }

            return new MenuLineNode(textNodes.ToArray());
        }
    }
}
