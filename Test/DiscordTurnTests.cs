using System.Collections.Generic;
using Treachery.Server;
using Treachery.Shared;

namespace Treachery.Test;

[TestClass]
public sealed class DiscordTurnTests
{
    // Stable Discord IDs used to identify the two seated human players.
    private const string A = "111111111111111111";
    private const string B = "222222222222222222";

    // Creates a bidding table with two seated players and one observer.
    private static Game Table(AuctionType auction)
    {
        Game game = GameStatusTests.CreateBiddingGame(Phase.Bidding, auction); // create a bidding game with two seated players and one observer

        // Associate each seated player ID with that player's table seat.

        game.Participation.SeatedPlayers.Add(41, 0); // Add the first seated player with Discord ID 41 to seat 0.
        game.Participation.SeatedPlayers.Add(42, 1); // Add the second seated player with Discord ID 42 to seat 1.

        // Track a spectator separately so it is not treated as a waiting player.
        game.Participation.Observers.Add(43);        // Add a spectator with Discord ID 43.
        return game;
    }

    [TestMethod]
    public void SilentAuctionIncludesOnlyOptedInHumansStillWaiting()
    // test. purpose: to determine which players have opted in to receive turn reminders, we create a dictionary mapping Discord IDs to server identifiers.
    {
        Game game = Table(AuctionType.WhiteSilent);  // Auction type silent means that players can bid in any order, and the game should only highlight those who have not yet bid or passed.
        // Map opted-in Discord IDs to their server identifiers.
        Dictionary<int, string> optedInToDiscordTurnNotifications = new Dictionary<int, string>(); // to determine which players have opted in to receive turn reminders, we create a dictionary mapping Discord IDs to server identifiers.
        optedInToDiscordTurnNotifications.Add(41, A);
        optedInToDiscordTurnNotifications.Add(42, B);
        optedInToDiscordTurnNotifications.Add(43, "333333333333333333");

        CollectionAssert.AreEquivalent(new[] { A, B }, DiscordTurns.Waiting(game, optedInToDiscordTurnNotifications));
        // Mark the first player as passed, so only the second remains waiting.
        Faction faction = game.Players[0].Faction;
        game.Bids.Add(faction, new Bid(game, faction) { Passed = true });
        CollectionAssert.AreEqual(new[] { B }, DiscordTurns.Waiting(game, optedInToDiscordTurnNotifications));

        // A mention of the everyone role disables the Discord turn reminder. 
        optedInToDiscordTurnNotifications[42] = "@everyone"; 
        Assert.IsEmpty(DiscordTurns.Waiting(game, optedInToDiscordTurnNotifications)); 
    }

    [TestMethod]
    public void PlayerWhoDidNotOptInIsSkipped()
    {
        Game game = Table(AuctionType.WhiteSilent);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void InvalidDiscordIdsAreSkipped()
    {
        Game game = Table(AuctionType.WhiteSilent);
        string[] badIds = new string[]
        {
            "",                         // empty
            "12345",                    // too short
            "123456789012345678901",    // too long (21 digits)
            "011111111111111111",       // starts with 0
            "11111111111111111a",       // has a letter
            "<@111111111111111111>",    // mention syntax, not a bare ID
            "111111111111111111\n",     // trailing newline
        };
        for (int i = 0; i < badIds.Length; i++)
        {
            Dictionary<int, string> optedIn = new Dictionary<int, string>();
            optedIn.Add(41, badIds[i]);
            optedIn.Add(42, B);
            CollectionAssert.AreEqual(new[] { B }, DiscordTurns.Waiting(game, optedIn), "Bad ID: " + badIds[i]);
        }
    }

    [TestMethod]
    public void SameDiscordIdIsMentionedOnlyOnce()
    {
        Game game = Table(AuctionType.WhiteSilent);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, A);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void ObserverIsSkippedEvenWithASeat()
    {
        Game game = Table(AuctionType.WhiteSilent);
        game.Participation.Observers.Add(42);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, B);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void GameNotStartedPingsNobody()
    {
        Game game = Table(AuctionType.WhiteSilent);
        // CurrentPhase has a private setter, so set it the same way CreateBiddingGame does.
        typeof(Game).GetProperty(nameof(Game.CurrentPhase))!.SetValue(game, Phase.AwaitingPlayers);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, B);
        Assert.IsEmpty(DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void GameEndedPingsNobody()
    {
        Game game = Table(AuctionType.WhiteSilent);
        // The bidding phase stays in place, so only the Ended check stops the pings.
        game.CurrentMainPhase = MainPhase.Ended;
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, B);
        Assert.IsEmpty(DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void HostOnlyStepIsNotATurn()
    {
        Game game = Table(AuctionType.WhiteSilent);
        // At the start of bidding, only the host can act ("Continue the Bidding phase").
        typeof(Game).GetProperty(nameof(Game.CurrentPhase))!.SetValue(game, Phase.BeginningOfBidding);
        // Check the setup really is a host-only step.
        Assert.IsTrue(GameStatus.DetermineStatus(game, null, false).WaitingForHost);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, B);
        Assert.IsEmpty(DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void BotSeatPingsNobody()
    {
        Game game = Table(AuctionType.WhiteSilent);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(44, "444444444444444444");

        // A person in seat 2 gets pinged.
        game.Participation.SeatedPlayers.Add(44, 2);
        CollectionAssert.AreEqual(new[] { "444444444444444444" }, DiscordTurns.Waiting(game, optedIn));

        // They leave and a bot takes over. Their opt-in is still saved.
        game.Participation.SeatedPlayers.Remove(44);
        Player bot = game.Players[2];
        Assert.IsTrue(bot.IsBot);

        // The game is waiting on the bot, but nobody gets pinged.
        Assert.IsTrue(GameStatus.DetermineStatus(game, bot, true).WaitingForMe(bot, false));
        Assert.IsEmpty(DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    [DataRow(Phase.Bidding, AuctionType.Normal)]
    [DataRow(Phase.Bidding, AuctionType.WhiteOnceAround)]
    [DataRow(Phase.BlackMarketBidding, AuctionType.BlackMarketNormal)]
    [DataRow(Phase.BlackMarketBidding, AuctionType.BlackMarketOnceAround)]
    public void AuctionPingsOnlyTheCurrentBidder(Phase phase, AuctionType auction)
    {
        // Seat a person in all three seats, each with their own Discord ID.
        Game game = GameStatusTests.CreateBiddingGame(phase, auction);
        string[] idBySeat = new string[] { A, B, "444444444444444444" };
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        for (int seat = 0; seat < idBySeat.Length; seat++)
        {
            game.Participation.SeatedPlayers.Add(41 + seat, seat);
            optedIn.Add(41 + seat, idBySeat[seat]);
        }

        // Only the current bidder gets pinged.
        int firstSeat = game.BidSequence!.CurrentPlayer!.Seat;
        CollectionAssert.AreEqual(new[] { idBySeat[firstSeat] }, DiscordTurns.Waiting(game, optedIn));

        // The bid moves on, so only the next bidder gets pinged.
        game.BidSequence.NextPlayer();
        int nextSeat = game.BidSequence.CurrentPlayer!.Seat;
        Assert.AreNotEqual(firstSeat, nextSeat);
        CollectionAssert.AreEqual(new[] { idBySeat[nextSeat] }, DiscordTurns.Waiting(game, optedIn));
    }

    [TestMethod]
    public void HostStepPingsOptedInHost()
    {
        Game game = Table(AuctionType.WhiteSilent);
        // At the start of bidding, only the host can act ("Continue the Bidding phase").
        typeof(Game).GetProperty(nameof(Game.CurrentPhase))!.SetValue(game, Phase.BeginningOfBidding);
        Assert.IsTrue(GameStatus.DetermineStatus(game, null, false).WaitingForHost);

        // User 41 is the host. User 42 is only a player.
        game.Participation.Hosts.Clear();
        game.Participation.Hosts.Add(41);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        hostOptedIn.Add(42, B);

        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    // A game stopped at the start of bidding, where only the host can act. No hosts yet.
    private static Game HostStepTable()
    {
        Game game = Table(AuctionType.WhiteSilent);
        typeof(Game).GetProperty(nameof(Game.CurrentPhase))!.SetValue(game, Phase.BeginningOfBidding);
        game.Participation.Hosts.Clear();
        return game;
    }

    [TestMethod]
    public void HostWhoIsNotPlayingIsPinged()
    {
        Game game = HostStepTable();
        // 43 is only watching. 45 has no seat and isn't watching.
        game.Participation.Hosts.Add(43);
        game.Participation.Hosts.Add(45);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(43, A);
        hostOptedIn.Add(45, B);
        CollectionAssert.AreEquivalent(new[] { A, B }, DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void HostWhoDidNotOptInIsSkipped()
    {
        Game game = HostStepTable();
        game.Participation.Hosts.Add(41);
        game.Participation.Hosts.Add(42);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(42, B);
        CollectionAssert.AreEqual(new[] { B }, DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void FormerHostIsNotPinged()
    {
        Game game = HostStepTable();
        game.Participation.Hosts.Add(41);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.WaitingHosts(game, hostOptedIn));

        // They lose the host role, but their opt-in is still saved.
        game.Participation.Hosts.Remove(41);
        Assert.IsEmpty(DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void PlayerTurnDoesNotPingHost()
    {
        // The game is waiting on players' bids, not on the host.
        Game game = Table(AuctionType.WhiteSilent);
        game.Participation.Hosts.Clear();
        game.Participation.Hosts.Add(41);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        Assert.IsEmpty(DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void EndedGameDoesNotPingHost()
    {
        Game game = HostStepTable();
        game.CurrentMainPhase = MainPhase.Ended;
        game.Participation.Hosts.Add(41);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        Assert.IsEmpty(DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void BadOrRepeatedHostIdsAreSkipped()
    {
        Game game = HostStepTable();
        game.Participation.Hosts.Add(41);
        game.Participation.Hosts.Add(42);
        game.Participation.Hosts.Add(43);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        hostOptedIn.Add(42, A);
        hostOptedIn.Add(43, "@everyone");
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.WaitingHosts(game, hostOptedIn));
    }

    [TestMethod]
    public void RightAwayPingsOnceThenNotAgain()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero); // zero means "Right away"
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        // The game starts waiting on A, so A is pinged.
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start, delays));

        // Ten minutes later it's the same wait, so no second ping.
        DateTime later = start.AddMinutes(10);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, later);
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, later, delays));
    }

    [TestMethod]
    public void ActingAndBeingAwaitedAgainPingsAgain()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start, delays));

        // A moves, and the game needs A again straight away. That's a new wait.
        DateTime later = start.AddMinutes(1);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, A, later);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, later, delays));
    }

    [TestMethod]
    public void EachPersonIsPingedAfterTheirOwnDelay()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        waiting.Add(B);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);            // A chose "Right away"
        delays.Add(B, TimeSpan.FromMinutes(5));  // B chose "after 5 minutes"
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);

        // Only A is pinged at first, and B still isn't one second before the 5 minutes are up.
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start, delays));
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddSeconds(299), delays));

        // At exactly 5 minutes B is pinged, then not again.
        CollectionAssert.AreEqual(new[] { B }, DiscordTurns.TakeDue(waits, start.AddMinutes(5), delays));
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(6), delays));
    }

    [TestMethod]
    public void MovingInTimeCancelsThePing()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waitingForB = new List<string>();
        waitingForB.Add(B);
        List<string> waitingForNobody = new List<string>();
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(B, TimeSpan.FromMinutes(5));
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waitingForB, null, start);

        // B moves after 2 minutes, so there's no ping when the 5 minutes are up.
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waitingForNobody, B, start.AddMinutes(2));
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(5), delays));

        // The bidding comes back to B at 10 minutes, so the 5 minutes start again from there.
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waitingForB, null, start.AddMinutes(10));
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(14), delays));
        CollectionAssert.AreEqual(new[] { B }, DiscordTurns.TakeDue(waits, start.AddMinutes(15), delays));
    }

    [TestMethod]
    [DataRow(1, Phase.BlackMarketBidding)] // only the phase changes
    [DataRow(2, Phase.Bidding)]            // only the turn changes
    public void NewTurnOrPhaseIsANewWait(int newTurn, Phase newPhase)
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start, delays));

        // The game moves on, but it still needs A. That's a new wait.
        DateTime later = start.AddMinutes(1);
        DiscordTurns.Observe(waits, newTurn, newPhase, waiting, null, later);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, later, delays));

        // Checking again changes nothing.
        DiscordTurns.Observe(waits, newTurn, newPhase, waiting, null, later);
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, later, delays));
    }

    [TestMethod]
    public void SwitchingChoiceAfterAPingDoesNotPingAgain()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start, delays));

        // A switches to "after 5 minutes", then back to "Right away". It's still the same wait.
        delays[A] = TimeSpan.FromMinutes(5);
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(6), delays));
        delays[A] = TimeSpan.Zero;
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(7), delays));
    }

    [TestMethod]
    public void ActingRestartsOnlyYourOwnDelay()
    {
        List<DiscordWait> waits = new List<DiscordWait>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        waiting.Add(B);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.FromMinutes(5));
        delays.Add(B, TimeSpan.FromMinutes(5));
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, null, start);

        // A moves at 3 minutes and is needed again. B hasn't moved.
        DiscordTurns.Observe(waits, 1, Phase.Bidding, waiting, A, start.AddMinutes(3));

        // B's 5 minutes still count from the start. A's count from 3 minutes.
        CollectionAssert.AreEqual(new[] { B }, DiscordTurns.TakeDue(waits, start.AddMinutes(5), delays));
        Assert.IsEmpty(DiscordTurns.TakeDue(waits, start.AddMinutes(7), delays));
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(waits, start.AddMinutes(8), delays));
    }

    [TestMethod]
    public void SlowHostStepPingsOnlyOptedInHosts()
    {
        // 41 and 42 both play and host. Both want turn alerts, but only 41 wants host alerts.
        Game game = HostStepTable();
        game.Participation.Hosts.Add(41);
        game.Participation.Hosts.Add(42);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, A);
        optedIn.Add(42, B);
        Dictionary<int, string> hostOptedIn = new Dictionary<int, string>();
        hostOptedIn.Add(41, A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.FromMinutes(5));
        delays.Add(B, TimeSpan.FromMinutes(5));
        List<DiscordWait> playerWaits = new List<DiscordWait>();
        List<DiscordWait> hostWaits = new List<DiscordWait>();
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(playerWaits, game.CurrentTurn, game.CurrentPhase, DiscordTurns.Waiting(game, optedIn), null, start);
        DiscordTurns.Observe(hostWaits, game.CurrentTurn, game.CurrentPhase, DiscordTurns.WaitingHosts(game, hostOptedIn), null, start);

        // Nobody is pinged early. At 5 minutes only the host who asked is pinged.
        Assert.IsEmpty(DiscordTurns.TakeDue(hostWaits, start.AddMinutes(4), delays));
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(hostWaits, start.AddMinutes(5), delays));
        Assert.IsEmpty(DiscordTurns.TakeDue(playerWaits, start.AddMinutes(5), delays));
    }

    // Checks one game the way the server will, and returns who gets pinged in that game's channel.
    private static List<string> Check(Dictionary<string, DiscordGameWaits> games, string gameId, int turn, List<string> waiting, string? actedId, DateTime now)
    {
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);
        DiscordGameWaits game = DiscordTurns.WaitsFor(games, gameId, 1);
        DiscordTurns.Observe(game.Players, turn, Phase.Bidding, waiting, actedId, now);
        return DiscordTurns.TakeDue(game.Players, now, delays);
    }

    [TestMethod]
    public void TwoGamesPingTheSamePlayerSeparately()
    {
        Dictionary<string, DiscordGameWaits> games = new Dictionary<string, DiscordGameWaits>();
        List<string> waitingForA = new List<string>();
        waitingForA.Add(A);
        List<string> nobody = new List<string>();
        DateTime now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        // Both games need A, so A is pinged once in each.
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-1", 1, waitingForA, null, now));
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-2", 1, waitingForA, null, now));

        // Checking again in the other order pings nobody.
        Assert.IsEmpty(Check(games, "game-2", 1, waitingForA, null, now));
        Assert.IsEmpty(Check(games, "game-1", 1, waitingForA, null, now));

        // A passes in game 1. Game 2 is still the same wait.
        Assert.IsEmpty(Check(games, "game-1", 1, nobody, A, now));
        Assert.IsEmpty(Check(games, "game-2", 1, waitingForA, null, now));

        // Game 1 needs A again, so only game 1 pings.
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-1", 1, waitingForA, null, now));
        Assert.IsEmpty(Check(games, "game-2", 1, waitingForA, null, now));

        // A opts out of game 1, so Waiting leaves them out. Both games start turn 2, and only game 2 pings.
        Assert.IsEmpty(Check(games, "game-1", 2, nobody, null, now));
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-2", 2, waitingForA, null, now));
    }

    [TestMethod]
    public void ChangingTheChannelStartsThatGameFresh()
    {
        Dictionary<string, DiscordGameWaits> games = new Dictionary<string, DiscordGameWaits>();
        List<string> waiting = new List<string>();
        waiting.Add(A);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(A, TimeSpan.Zero);
        DateTime now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-1", 1, waiting, null, now));
        CollectionAssert.AreEqual(new[] { A }, Check(games, "game-2", 1, waiting, null, now));

        // Game 1's channel link is replaced, so its revision goes from 1 to 2. A hasn't been pinged there yet.
        DiscordGameWaits replaced = DiscordTurns.WaitsFor(games, "game-1", 2);
        DiscordTurns.Observe(replaced.Players, 1, Phase.Bidding, waiting, null, now);
        CollectionAssert.AreEqual(new[] { A }, DiscordTurns.TakeDue(replaced.Players, now, delays));

        // Game 2 is untouched, and game 1's old waits are gone.
        Assert.IsEmpty(Check(games, "game-2", 1, waiting, null, now));
        Assert.AreEqual(2, games.Count);
    }
}
