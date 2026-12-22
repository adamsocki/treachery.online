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
}
