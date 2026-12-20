using Sws2Cs2MapManager.Contracts;

namespace Sws2Cs2RockTheVote.Services;

internal sealed class MapReservation
{
    public MapInfo? Current { get; private set; }
    public long Version { get; private set; }

    public bool TryReserve(MapInfo map, long? menuVersion = null)
    {
        if (menuVersion.HasValue && menuVersion != Version) return false;
        Current = map;
        return true;
    }

    public void Clear()
    {
        Current = null;
        // Delayed clicks from old pickers must stay invalid even if the forced download fails.
        Version++;
    }
}
