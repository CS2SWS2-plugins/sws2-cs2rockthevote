using Sws2Cs2MapManager.Contracts;

namespace Sws2Cs2RockTheVote.Services;

/// <summary>A vote to stay has no target map. A missing choice means nobody voted.</summary>
internal readonly record struct BallotChoice(MapInfo? Map);

/// <summary>A single electorate and catalog snapshot; callers serialize access on the game thread.</summary>
internal sealed class MapBallot
{
    private readonly HashSet<int> _players;
    private readonly Dictionary<string, MapInfo> _maps;
    private readonly Dictionary<int, BallotChoice> _votes = [];

    private IReadOnlyDictionary<string, int>? _counts;

    public MapBallot(IEnumerable<int> players, IEnumerable<MapInfo> maps)
    {
        _players = players.ToHashSet();
        Maps = Array.AsReadOnly(maps.ToArray());
        _maps = Maps.ToDictionary(map => map.Id, StringComparer.OrdinalIgnoreCase);
    }

    public Guid Id { get; } = Guid.NewGuid();
    public IReadOnlyList<MapInfo> Maps { get; }
    public int PlayerCount => _players.Count;
    public int VoteCount => _votes.Count;
    public bool IsComplete => VoteCount == PlayerCount;
    public bool CanVote(int playerId) => _players.Contains(playerId) && !_votes.ContainsKey(playerId);

    // A null map ID represents keep-current. The same tally serves all viewers until a vote changes.
    public int KeepVotes { get; private set; }
    public IReadOnlyDictionary<string, int> Counts => _counts ??= CountMaps();

    private IReadOnlyDictionary<string, int> CountMaps()
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var vote in _votes.Values)
            if (vote.Map is { } map) counts[map.Id] = counts.GetValueOrDefault(map.Id) + 1;
        return counts.AsReadOnly();
    }

    public int GetVoteCount(string? mapId) => mapId is null ? KeepVotes : Counts.GetValueOrDefault(mapId);

    public int GetVotePercent(string? mapId) => Percent(GetVoteCount(mapId), VoteCount);

    public static int Percent(int count, int total) => total == 0
        ? 0
        : (int)Math.Round(count * 100.0 / total, MidpointRounding.AwayFromZero);

    public bool TryVote(int playerId, string? mapId)
    {
        if (!CanVote(playerId)) return false;
        MapInfo? map = null;
        if (mapId is not null && !_maps.TryGetValue(mapId, out map)) return false;
        _votes.Add(playerId, new BallotChoice(map));
        if (map is null) KeepVotes++;
        else _counts = null;
        return true;
    }

    public void RemovePlayer(int playerId)
    {
        _players.Remove(playerId);
        if (!_votes.Remove(playerId, out var vote)) return;
        if (vote.Map is null) KeepVotes--;
        else _counts = null;
    }

    public BallotChoice? SelectWinner(Random random)
    {
        if (_votes.Count == 0) return null;
        var counts = _votes.Values.GroupBy(choice => choice).ToArray();
        var highest = counts.Max(group => group.Count());
        var leaders = counts.Where(group => group.Count() == highest).Select(group => group.Key).ToArray();
        return leaders[random.Next(leaders.Length)];
    }
}
