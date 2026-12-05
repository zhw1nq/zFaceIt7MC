using SwiftlyS2.Shared.Players;

namespace zFaceIt7MC.Services;

public interface ITranslationHelper
{
    Task SendPlayerMessageAsync(IPlayer player, string key, params object[] args);
    string GetPlayerString(IPlayer player, string key, params object[] args);
    string FormatConsoleMessage(string key, params object[] args);
}
