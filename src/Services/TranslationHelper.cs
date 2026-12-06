using System.Text.RegularExpressions;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace zFaceIt7MC.Services;

public sealed partial class TranslationHelper : ITranslationHelper
{
    private readonly ISwiftlyCore _core;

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
        var prefix = ResolvePrefix(localizer);

        var message = args.Length > 0 ? localizer[key, args] : localizer[key];
        if (string.IsNullOrEmpty(message))
            return;

        var formatted = CombineWithPrefix(prefix, message);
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
        var prefix = ResolvePrefix(_core.Localizer);
        var message = args.Length > 0 ? _core.Localizer[key, args] : _core.Localizer[key];
        var stripped = ColorTagRegex().Replace(CombineWithPrefix(prefix, message), string.Empty);
        return stripped.Trim();
    }

    private string ResolvePrefix(ILocalizer localizer)
    {
        var prefix = localizer["prefix"];
        if (!string.IsNullOrEmpty(prefix) && !string.Equals(prefix, "prefix", StringComparison.Ordinal))
            return prefix;

        var serverPrefix = _core.Localizer["prefix"];
        if (!string.IsNullOrEmpty(serverPrefix) && !string.Equals(serverPrefix, "prefix", StringComparison.Ordinal))
            return serverPrefix;

        return string.Empty;
    }

    private static string CombineWithPrefix(string prefix, string message)
    {
        if (string.IsNullOrEmpty(prefix))
            return message;

        if (string.IsNullOrEmpty(message))
            return prefix;

        if (message.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return message;

        return HasTrailingSpace(prefix) || char.IsWhiteSpace(message[0])
            ? $"{prefix}{message}"
            : $"{prefix} {message}";
    }

    private static bool HasTrailingSpace(string prefix)
    {
        if (char.IsWhiteSpace(prefix[^1]))
            return true;

        if (prefix.EndsWith(']'))
        {
            var openIndex = prefix.LastIndexOf('[');
            if (openIndex > 0 && char.IsWhiteSpace(prefix[openIndex - 1]))
                return true;
        }

        return false;
    }
}
