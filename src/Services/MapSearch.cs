using Sws2Cs2MapManager.Contracts;

namespace Sws2Cs2RockTheVote.Services;

internal static class MapSearch
{
    internal static MapInfo[] PartialMatches(IEnumerable<MapInfo> maps, string query) =>
        maps.Where(map => map.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || map.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
}
