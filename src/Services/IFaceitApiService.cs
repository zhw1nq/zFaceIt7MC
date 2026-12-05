using zFaceIt7MC.Models;

namespace zFaceIt7MC.Services;

public interface IFaceitApiService : IDisposable
{
    Task<PlayerFaceitRecord?> FetchPlayerDataAsync(ulong steamId, bool defaultShowStatus, CancellationToken ct = default);
}
