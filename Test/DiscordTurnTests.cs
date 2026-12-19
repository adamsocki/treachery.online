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
}
