using Sws2Cs2MapManager.Contracts;
using Sws2Cs2RockTheVote.Services;

var maps = new[]
{
    new MapInfo("a", "Map A", MapKind.Local, "a"),
    new MapInfo("b", "Map B", MapKind.Local, "b"),
    new MapInfo("c", "Map C", MapKind.Local, "c"),
    new MapInfo("d", "Unselected map", MapKind.Local, "d")
};
var checks = 0;

var reservation = new MapReservation();
var pickerVersion = reservation.Version;
Check(reservation.TryReserve(maps[0], pickerVersion) && reservation.Current == maps[0], "Active picker reserves a map");
reservation.Clear();
Check(reservation.Current is null && !reservation.TryReserve(maps[1], pickerVersion),
    "Forced change clears the reservation and rejects an old picker");
Check(reservation.TryReserve(maps[2]) && !reservation.TryReserve(maps[1], pickerVersion)
    && reservation.Current == maps[2], "An old picker cannot overwrite a fresh direct reservation");
Check(reservation.TryReserve(maps[1], reservation.Version), "Fresh picker works after a cancelled forced change");
var emptyPicker = new MapReservation();
var emptyVersion = emptyPicker.Version;
emptyPicker.Clear();
Check(!emptyPicker.TryReserve(maps[0], emptyVersion), "Even a picker with no prior reservation is invalidated");

var beach = new MapInfo("workshop:3771237485", "kz_asteroid_beach", MapKind.Workshop, "3771237485");
var catalog = new[] { "kz_azure", "KZ_Atlas", "kz_amber", "kz_ash", "kz_arc" }
    .Select(name => new MapInfo(name, name, MapKind.Local, name))
    .Append(beach)
    .Append(new MapInfo("kz_a_id", "kz_blue", MapKind.Local, "kz_blue"))
    .Append(new MapInfo("other", "old_kz_azure", MapKind.Local, "old_kz_azure"))
    .ToArray();
Check(MapSearch.NameMatches(catalog, "kz_a").SequenceEqual(catalog.Take(6).Append(catalog[7])),
    "Partial names keep catalog order across pages and exclude ID-only matches");
Check(MapSearch.NameMatches(catalog, "KZ_AST").Single() == beach,
    "Even a unique case-insensitive prefix requires selection");
Check(MapSearch.NameMatches(catalog, "zur").SequenceEqual([catalog[0], catalog[7]]), "Interior fragments match");
Check(MapSearch.NameMatches(catalog, "BEACH").Single() == beach, "Suffixes match regardless of case");
var grotto = new MapInfo("map:kz_grotto", "kz_grotto", MapKind.Local, "kz_grotto");
var tt = MapSearch.NameMatches([grotto, new MapInfo("map:tt", "kz_beta", MapKind.Local, "tt_beta"),
    new MapInfo("workshop:23", "kz_liTTle", MapKind.Workshop, "23")], "tt");
Check(tt.Select(map => map.Name).SequenceEqual(["kz_grotto", "kz_liTTle"]),
    "!yd tt finds all matching display names and ignores partial IDs and file names");
Check(reservation.TryReserve(tt[0], reservation.Version) && reservation.Current == grotto,
    "Clicking the first !yd tt result reserves kz_grotto");
Check(MapSearch.NameMatches(catalog, "37712").Length == 0, "Partial Workshop values do not match");
Check(MapSearch.NameMatches(catalog, "kz_missing").Length == 0, "No unrelated maps");
Check(MapSearch.NameMatches(catalog, "KZ_ASTEROID_BEACH").Single() == beach
    && MapSearch.NameMatches(catalog, beach.Id).Single() == beach && MapSearch.NameMatches(catalog, beach.Value).Single() == beach,
    "Full names, stable IDs and Workshop values resolve to the same choice");

var solo = new MapBallot([1], maps);
Check(!solo.IsComplete && solo.SelectWinner(new Random(1)) is null, "No automatic map before a choice");
Check(solo.TryVote(1, "b") && solo.IsComplete, "One player's choice completes immediately");
Check(solo.SelectWinner(new Random(1))?.Map?.Id == "b", "Solo selection wins regardless of catalog order");

var pair = new MapBallot([1, 2], maps);
Check(pair.TryVote(1, "a") && !pair.IsComplete, "Two players must both select before early completion");
Check(!pair.TryVote(1, "b") && pair.VoteCount == 1, "Duplicate selection cannot replace or add a vote");
Check(!pair.TryVote(3, "c") && !pair.TryVote(2, "unknown"), "Late arrivals and unknown maps cannot vote");
Check(pair.TryVote(2, "b") && pair.IsComplete, "Second selection completes pair");
CheckWinners(pair, ["a", "b"], "Pair tie selects only the two chosen maps and allows either to win");

var threeWay = new MapBallot([1, 2, 3], maps);
threeWay.TryVote(1, "a");
threeWay.TryVote(2, "b");
Check(!threeWay.IsComplete, "Three-player ballot includes player who did not request RTV");
threeWay.TryVote(3, "c");
Check(threeWay.IsComplete, "Three selections complete three-player ballot");
CheckWinners(threeWay, ["a", "b", "c"], "Three-way tie allows all and only chosen maps");

var majority = new MapBallot([1, 2, 3], maps);
majority.TryVote(1, "B");
majority.TryVote(2, "b");
majority.TryVote(3, "a");
CheckWinners(majority, ["b"], "Two votes beat one, including case-insensitive map IDs");

var partial = new MapBallot([1, 2, 3], maps);
Check(partial.SelectWinner(new Random(1)) is null, "No submitted ballots means no winner on timeout");
partial.TryVote(1, "c");
Check(!partial.IsComplete && partial.SelectWinner(new Random(1))?.Map?.Id == "c", "Timeout can resolve submitted votes without waiting for abstentions");
partial.RemovePlayer(2);
Check(!partial.IsComplete, "One remaining abstention still keeps ballot open");
partial.RemovePlayer(3);
Check(partial.IsComplete && partial.SelectWinner(new Random(1))?.Map?.Id == "c", "Disconnecting abstainers can complete ballot");
partial.RemovePlayer(1);
Check(partial.IsComplete && partial.VoteCount == 0 && partial.SelectWinner(new Random(1)) is null, "All disconnecting clears votes and leaves no winner");
Check(!partial.TryVote(1, "a"), "Disconnected player's reused slot cannot join old ballot");

var removal = new MapBallot([1, 2, 3], maps);
removal.TryVote(1, "a");
removal.TryVote(2, "a");
removal.TryVote(3, "b");
removal.RemovePlayer(1);
CheckWinners(removal, ["a", "b"], "Disconnect removes an already submitted vote from the tally");

var next = new MapBallot([1], maps);
Check(next.Id != solo.Id && next.VoteCount == 0 && next.CanVote(1), "Each session has a fresh ID and independent selections");
Check(next.GetVoteCount("a") == 0 && next.GetVotePercent("a") == 0, "An empty ballot reports zero votes and zero percent");
Check(next.GetVoteCount("unknown") == 0 && next.GetVotePercent("unknown") == 0, "Unknown maps have no tally");

var tally = new MapBallot([1, 2, 3, 4, 5], maps);
tally.TryVote(1, "a");
tally.TryVote(2, "a");
tally.TryVote(3, "b");
Check(tally.GetVoteCount("a") == 2 && tally.GetVotePercent("a") == 67, "Two of three cast votes round to 67 percent");
Check(tally.GetVoteCount("A") == 2 && tally.GetVotePercent("B") == 33, "Live tallies ignore map ID case and use cast votes as the denominator");
var originalCounts = tally.Counts;
Check(ReferenceEquals(originalCounts, tally.Counts) && originalCounts is IDictionary<string, int> { IsReadOnly: true },
    "All viewers see the same read-only totals between votes");
tally.RemovePlayer(1);
Check(originalCounts["a"] == 2 && tally.Counts["a"] == 1,
    "A disconnect changes the new tally without mutating a previous frame");
Check(tally.GetVoteCount("a") == 1 && tally.GetVotePercent("a") == 50 && tally.GetVotePercent("b") == 50, "Removing a vote recalculates the live percentages");
tally.RemovePlayer(2);
tally.RemovePlayer(3);
Check(tally.VoteCount == 0 && tally.GetVotePercent("a") == 0, "Clearing all votes resets percentages to zero");

var keep = new MapBallot([1, 2, 3], maps);
Check(keep.TryVote(1, null) && !keep.CanVote(1) && !keep.TryVote(1, "a"), "Keep is a final vote");
Check(keep.TryVote(2, "b") && !keep.TryVote(2, null), "A map vote cannot be changed to keep");
Check(keep.TryVote(3, null) && keep.IsComplete, "Keep participates in early completion");
Check(keep.GetVoteCount(null) == 2 && keep.GetVotePercent(null) == 67 && keep.GetVotePercent("b") == 33,
    "Keep and maps use the same denominator");
Check(keep.Counts.Count == 1 && keep.Counts["b"] == 1,
    "Keep votes do not create a map option");
Check(keep.SelectWinner(new Random(1)) is { Map: null }, "Keep wins without a map change");
keep.RemovePlayer(1);
var randomTie = new Random(12345);
var outcomes = Enumerable.Range(0, 100).Select(_ => keep.SelectWinner(randomTie)).ToHashSet();
Check(outcomes.SetEquals([new BallotChoice(null), new BallotChoice(maps[1])]), "Tied keep and map after disconnect can both win");
keep.RemovePlayer(3);
Check(keep.GetVoteCount(null) == 0 && keep.SelectWinner(randomTie)?.Map?.Id == "b", "Removing keep votes can restore a map winner");
var timedKeep = new MapBallot([1, 2], maps);
Check(timedKeep.TryVote(1, null) && !timedKeep.IsComplete && timedKeep.SelectWinner(randomTie) is { Map: null },
    "A keep-only timeout differs from no submitted votes");

var now = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
Check(BallotHudText.RemainingSeconds(now.AddSeconds(58), now) == 58, "Countdown uses the full remaining seconds");
Check(BallotHudText.RemainingSeconds(now.AddMilliseconds(200), now) == 1, "Partial seconds round up so the clock does not drop early");
Check(BallotHudText.RemainingSeconds(now, now) == 0 && BallotHudText.RemainingSeconds(now.AddSeconds(-3), now) == 0, "Expired ballots clamp at zero");
Check(BallotHudText.FormatCountdown(58) == "0:58", "Countdown formats minutes and two-digit seconds");
Check(BallotHudText.FormatCountdown(120) == "2:00" && BallotHudText.FormatCountdown(-4) == "0:00", "Clock covers maximum duration and negatives");

Console.WriteLine($"Passed {checks} map vote checks.");

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    checks++;
}

void CheckWinners(MapBallot ballot, string[] expected, string message)
{
    // A fixed seed makes the check repeatable while exercising random tie resolution.
    var random = new Random(12345);
    var winners = Enumerable.Range(0, 200).Select(_ => ballot.SelectWinner(random)?.Map?.Id).ToHashSet();
    Check(winners.SetEquals(expected), message);
}
