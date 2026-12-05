using SwiftlyS2.Shared.Players;
using zFaceIt7MC.Models;

namespace zFaceIt7MC.Services;

public interface IScoreboardService
{
    int ResolveCoinId(PlayerFaceitRecord record);
    void ApplyCoin(IPlayer player, int coinId);
    void RemoveCoin(IPlayer player);
    void RefreshPlayer(IPlayer player);
    void RefreshAllPlayers();
    void SetRuntimeToken(ulong steamId, string tokenValue);
    void ClearRuntimeToken(ulong steamId);
    void ClearAllRuntimeTokens();
    string? GetEffectiveToken(ulong steamId);
    string GetTokenDisplayLabel(string tokenKey);
}
