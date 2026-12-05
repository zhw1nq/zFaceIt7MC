using SwiftlyS2.Shared.Players;

namespace zFaceIt7MC.Services;

public interface IFaceitLookupMenuService : IDisposable
{
    void OpenPlayerListMenu(IPlayer viewer);
    void OpenPlayerDetailMenu(IPlayer viewer, IPlayer target);
}
