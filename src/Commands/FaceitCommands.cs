using Microsoft.Extensions.Options;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using zFaceIt7MC.Configuration;
using zFaceIt7MC.Services;

namespace zFaceIt7MC.Commands;

public sealed class FaceitCommands
{
    private readonly ISwiftlyCore _core;
    private readonly IOptionsMonitor<FaceitConfig> _configMonitor;
    private readonly IPlayerDataService _dataService;
    private readonly IScoreboardService _scoreboardService;
    private readonly IFaceitLookupMenuService _lookupMenuService;
    private readonly ITranslationHelper _translationHelper;

    public FaceitCommands(
        ISwiftlyCore core,
        IOptionsMonitor<FaceitConfig> configMonitor,
        IPlayerDataService dataService,
        IScoreboardService scoreboardService,
        IFaceitLookupMenuService lookupMenuService,
        ITranslationHelper translationHelper)
    {
        _core = core;
        _configMonitor = configMonitor;
        _dataService = dataService;
        _scoreboardService = scoreboardService;
        _lookupMenuService = lookupMenuService;
        _translationHelper = translationHelper;
    }

    [Command("faceit")]
    [CommandAlias("fi")]
    public void OnFaceitCommand(ICommandContext context)
    {
        if (!context.IsSentByPlayer || context.Sender == null)
            return;

        var player = context.Sender;
        var config = _configMonitor.CurrentValue;

        if (!config.EnableToggleCommand)
        {
            _ = _translationHelper.SendPlayerMessageAsync(player, "command_disabled");
            return;
        }

        var record = _dataService.GetOrCreate(player.SteamID, defaultShowStatus: true);
        record.ShowFaceitLevel = !record.ShowFaceitLevel;
        _dataService.UpdatePlayer(record);

        if (record.ShowFaceitLevel)
        {
            _scoreboardService.RefreshPlayer(player);
            _ = _translationHelper.SendPlayerMessageAsync(player, "level_enabled");

            if (record.IsBanned)
            {
                _ = _translationHelper.SendPlayerMessageAsync(player, "banned_info");
            }
            else if (record.IsChallenger)
            {
                _ = _translationHelper.SendPlayerMessageAsync(player, "challenger_info");
            }
            else if (record.HasFaceitAccount && record.FaceitLevel > 0)
            {
                _ = _translationHelper.SendPlayerMessageAsync(player, "level_info", record.FaceitLevel);
            }
            else
            {
                _ = _translationHelper.SendPlayerMessageAsync(player, "not_found");
            }
        }
        else
        {
            _scoreboardService.RemoveCoin(player);
            _ = _translationHelper.SendPlayerMessageAsync(player, "level_disabled");
        }
    }

    [Command("faceit-lookup")]
    [CommandAlias("fil")]
    public void OnFaceitLookupCommand(ICommandContext context)
    {
        if (!context.IsSentByPlayer || context.Sender == null)
        {
            ReplyToSender(context, "lookup_player_only");
            return;
        }

        var player = context.Sender;
        var config = _configMonitor.CurrentValue;

        if (!config.EnableLookupCommand)
        {
            _ = _translationHelper.SendPlayerMessageAsync(player, "command_disabled");
            return;
        }

        if (!HasPermission(context, config.LookupPermission))
        {
            _ = _translationHelper.SendPlayerMessageAsync(player, "no_permission");
            return;
        }

        if (context.Args.Length > 0)
        {
            var target = FindPlayer(context.Args[0]);
            if (target == null)
            {
                _ = _translationHelper.SendPlayerMessageAsync(player, "player_not_found", context.Args[0]);
                return;
            }

            _lookupMenuService.OpenPlayerDetailMenu(player, target);
            return;
        }

        _lookupMenuService.OpenPlayerListMenu(player);
    }

    [Command("custom-token")]
    [CommandAlias("customtoken")]
    [CommandAlias("ctoken")]
    public void OnCustomTokenCommand(ICommandContext context)
    {
        if (!HasPermission(context, _configMonitor.CurrentValue.CustomTokenPermission))
        {
            if (context.IsSentByPlayer && context.Sender != null)
            {
                _ = _translationHelper.SendPlayerMessageAsync(context.Sender, "no_permission");
            }
            return;
        }

        var args = context.Args;
        if (args.Length == 0)
        {
            ReplyToSender(context, "token_usage");
            return;
        }

        // Check if clearing all: !custom-token clear-all or !custom-token all reset
        if (args[0].Equals("clear-all", StringComparison.OrdinalIgnoreCase) ||
            (args.Length > 1 && args[0].Equals("all", StringComparison.OrdinalIgnoreCase) &&
             (args[1].Equals("clear", StringComparison.OrdinalIgnoreCase) || args[1].Equals("reset", StringComparison.OrdinalIgnoreCase))))
        {
            _scoreboardService.ClearAllRuntimeTokens();
            _scoreboardService.RefreshAllPlayers();
            ReplyToSender(context, "token_cleared_all");
            return;
        }

        IPlayer? targetPlayer = null;
        string statusOrLevel;

        if (args.Length == 1)
        {
            if (context.IsSentByPlayer && context.Sender != null)
            {
                targetPlayer = context.Sender;
                statusOrLevel = args[0];
            }
            else
            {
                ReplyToSender(context, "token_console_usage");
                return;
            }
        }
        else
        {
            var targetStr = args[0];
            statusOrLevel = args[1];
            targetPlayer = FindPlayer(targetStr);

            if (targetPlayer == null)
            {
                if (ulong.TryParse(targetStr, out var rawSteamId))
                {
                    if (statusOrLevel.Equals("reset", StringComparison.OrdinalIgnoreCase) ||
                        statusOrLevel.Equals("clear", StringComparison.OrdinalIgnoreCase))
                    {
                        _scoreboardService.ClearRuntimeToken(rawSteamId);
                        ReplyToSender(context, "token_reset", rawSteamId.ToString());
                    }
                    else
                    {
                        _scoreboardService.SetRuntimeToken(rawSteamId, statusOrLevel);
                        var displayLabel = _scoreboardService.GetTokenDisplayLabel(statusOrLevel);
                        ReplyToSender(context, "token_success", rawSteamId.ToString(), displayLabel);
                    }
                    return;
                }

                ReplyToSender(context, "player_not_found", targetStr);
                return;
            }
        }

        if (statusOrLevel.Equals("reset", StringComparison.OrdinalIgnoreCase) ||
            statusOrLevel.Equals("clear", StringComparison.OrdinalIgnoreCase))
        {
            _scoreboardService.ClearRuntimeToken(targetPlayer.SteamID);
            _scoreboardService.RefreshPlayer(targetPlayer);
            ReplyToSender(context, "token_reset", targetPlayer.Name);
        }
        else
        {
            _scoreboardService.SetRuntimeToken(targetPlayer.SteamID, statusOrLevel);
            _scoreboardService.RefreshPlayer(targetPlayer);
            var displayLabel = _scoreboardService.GetTokenDisplayLabel(statusOrLevel);
            ReplyToSender(context, "token_success", targetPlayer.Name, displayLabel);
        }
    }

    [Command("reset-token")]
    [CommandAlias("resettoken")]
    [CommandAlias("cleartoken")]
    [CommandAlias("untoken")]
    public void OnResetTokenCommand(ICommandContext context)
    {
        if (!HasPermission(context, _configMonitor.CurrentValue.CustomTokenPermission))
        {
            if (context.IsSentByPlayer && context.Sender != null)
            {
                _ = _translationHelper.SendPlayerMessageAsync(context.Sender, "no_permission");
            }
            return;
        }

        var args = context.Args;
        if (args.Length == 0)
        {
            if (context.IsSentByPlayer && context.Sender != null)
            {
                _scoreboardService.ClearRuntimeToken(context.Sender.SteamID);
                _scoreboardService.RefreshPlayer(context.Sender);
                ReplyToSender(context, "token_reset", context.Sender.Name);
            }
            else
            {
                ReplyToSender(context, "token_reset_console_usage");
            }
            return;
        }

        var targetStr = args[0];
        if (targetStr.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            _scoreboardService.ClearAllRuntimeTokens();
            _scoreboardService.RefreshAllPlayers();
            ReplyToSender(context, "token_cleared_all");
            return;
        }

        var targetPlayer = FindPlayer(targetStr);
        if (targetPlayer != null)
        {
            _scoreboardService.ClearRuntimeToken(targetPlayer.SteamID);
            _scoreboardService.RefreshPlayer(targetPlayer);
            ReplyToSender(context, "token_reset", targetPlayer.Name);
            return;
        }

        if (ulong.TryParse(targetStr, out var rawSteamId))
        {
            _scoreboardService.ClearRuntimeToken(rawSteamId);
            ReplyToSender(context, "token_reset", rawSteamId.ToString());
            return;
        }

        ReplyToSender(context, "player_not_found", targetStr);
    }

    private bool HasPermission(ICommandContext context, string? permission)
    {
        if (!context.IsSentByPlayer || context.Sender == null)
            return true; // Server console always has permission

        if (string.IsNullOrWhiteSpace(permission))
            return true; // No permission specified = permitted

        return _core.Permission.PlayerHasPermission(context.Sender.SteamID, permission);
    }

    private void ReplyToSender(ICommandContext context, string key, params object[] args)
    {
        if (context.IsSentByPlayer && context.Sender != null)
        {
            _ = _translationHelper.SendPlayerMessageAsync(context.Sender, key, args);
        }
        else
        {
            context.Reply(_translationHelper.FormatConsoleMessage(key, args));
        }
    }

    private IPlayer? FindPlayer(string target)
    {
        if (ulong.TryParse(target, out var steamId))
        {
            var bySteam = _core.PlayerManager.GetPlayerFromSteamId(steamId);
            if (bySteam != null && bySteam.IsValid)
                return bySteam;
        }

        foreach (var player in _core.PlayerManager.GetAllPlayers())
        {
            if (!player.IsValid || player.IsFakeClient)
                continue;

            if (player.Name.Contains(target, StringComparison.OrdinalIgnoreCase))
                return player;
        }

        return null;
    }
}
