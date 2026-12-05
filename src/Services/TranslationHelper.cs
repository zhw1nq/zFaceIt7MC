using System.Text.RegularExpressions;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Players;

namespace zFaceIt7MC.Services;

public sealed partial class TranslationHelper : ITranslationHelper
{
    private readonly ISwiftlyCore _core;
    private const string DefaultPrefix = "[GOLD]7MC [SILVER]» ";

    [GeneratedRegex(@"\[[A-Za-z0-9_#-]+\]")]
    private static partial Regex ColorTagRegex();

    public TranslationHelper(ISwiftlyCore core)
    {
        _core = core;
    }

    public async Task SendPlayerMessageAsync(IPlayer player, string key, params object[] args)
    {
        if (!player.IsValid || player.IsFakeClient)
            return;

        var localizer = _core.Translation.GetPlayerLocalizer(player);
        var prefix = localizer["prefix"];
        if (string.IsNullOrEmpty(prefix))
        {
            prefix = DefaultPrefix;
        }

        var message = args.Length > 0 ? localizer[key, args] : localizer[key];
        if (string.IsNullOrEmpty(message))
            return;

        var formatted = $"{prefix}{message}";
        await player.SendMessageAsync(MessageType.Chat, formatted).ConfigureAwait(false);
    }

    public string GetPlayerString(IPlayer player, string key, params object[] args)
    {
        var localizer = player.IsValid && !player.IsFakeClient
            ? _core.Translation.GetPlayerLocalizer(player)
            : _core.Localizer;

        return args.Length > 0 ? localizer[key, args] : localizer[key];
    }

    public string FormatConsoleMessage(string key, params object[] args)
    {
        var prefix = _core.Localizer["prefix"];
        if (string.IsNullOrEmpty(prefix))
        {
            prefix = DefaultPrefix;
        }

        var message = args.Length > 0 ? _core.Localizer[key, args] : _core.Localizer[key];
        var stripped = ColorTagRegex().Replace($"{prefix}{message}", string.Empty);
        return stripped.Trim();
    }
}
