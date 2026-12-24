using Treachery.Server;

namespace Treachery.Test;

[TestClass]
public sealed class DiscordTurnLinkTests
{
    [TestMethod]
    [DataRow(41, true, false, true, false)]   // player
    [DataRow(42, true, true, true, true)]     // player who also hosts
    [DataRow(43, false, false, false, false)] // only watching
    [DataRow(44, true, true, false, true)]    // host without a seat, who is watching
    [DataRow(99, false, false, false, false)] // signed in, knows the game ID, but isn't in the game
    public void AccessDependsOnYourRoleInTheGame(int userId, bool seeChannel, bool manageChannel, bool turnAlerts, bool hostAlerts)
    {
        Game game = GameStatusTests.CreateBiddingGame(Phase.Bidding, AuctionType.WhiteSilent);
        game.Participation.SeatedPlayers.Add(41, 0);
        game.Participation.SeatedPlayers.Add(42, 1);
        game.Participation.Observers.Add(43);
        game.Participation.Observers.Add(44);
        game.Participation.Hosts.Add(42);
        game.Participation.Hosts.Add(44);

        Assert.AreEqual(seeChannel, DiscordAccess.CanSeeChannel(game, userId));
        Assert.AreEqual(manageChannel, DiscordAccess.CanManageChannel(game, userId));
        Assert.AreEqual(turnAlerts, DiscordAccess.CanGetTurnAlerts(game, userId));
        Assert.AreEqual(hostAlerts, DiscordAccess.CanGetHostAlerts(game, userId));
    }

    [TestMethod]
    public void LosingYourRoleEndsYourAccess()
    {
        Game game = GameStatusTests.CreateBiddingGame(Phase.Bidding, AuctionType.WhiteSilent);
        game.Participation.SeatedPlayers.Add(41, 0);
        game.Participation.Hosts.Add(41);
        Assert.IsTrue(DiscordAccess.CanManageChannel(game, 41));

        // 41 stops hosting but keeps their seat.
        game.Participation.Hosts.Remove(41);
        Assert.IsFalse(DiscordAccess.CanManageChannel(game, 41));
        Assert.IsFalse(DiscordAccess.CanGetHostAlerts(game, 41));
        Assert.IsTrue(DiscordAccess.CanSeeChannel(game, 41));

        // Then 41 gives up their seat too.
        game.Participation.SeatedPlayers.Remove(41);
        Assert.IsFalse(DiscordAccess.CanSeeChannel(game, 41));
        Assert.IsFalse(DiscordAccess.CanGetTurnAlerts(game, 41));
    }
}
