using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.GameEvents;
using SwiftlyS2.Shared.Misc;
using zFaceIt7MC.Services;

namespace zFaceIt7MC.Listeners;

public sealed class GameRoundListener
{
    private readonly IScoreboardService _scoreboardService;
    private readonly ILogger<GameRoundListener> _logger;

    public GameRoundListener(IScoreboardService scoreboardService, ILogger<GameRoundListener> logger)
    {
        _scoreboardService = scoreboardService;
        _logger = logger;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnPlayerSpawn(EventPlayerSpawn @event)
    {
        try
        {
            var player = @event.Accessor.GetPlayer("userid");
            if (player != null && player.IsValid && !player.IsFakeClient)
            {
                _scoreboardService.RefreshPlayer(player);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FaceIT] Error in OnPlayerSpawn handler.");
        }

        return HookResult.Continue;
    }

    [GameEventHandler(HookMode.Post)]
    public HookResult OnRoundFreezeEnd(EventRoundFreezeEnd @event)
    {
        try
        {
            _scoreboardService.RefreshAllPlayers();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FaceIT] Error in OnRoundFreezeEnd handler.");
        }
        return HookResult.Continue;
    }

    [EventListener<EventDelegates.OnMapUnload>]
    public void OnMapUnload(IOnMapUnloadEvent @event)
    {
        // When match/map ends, clear all temporary custom token overrides
        _scoreboardService.ClearAllRuntimeTokens();
    }
}
