using System.Threading;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Treachery.Server;

namespace Treachery.Test;

[TestClass]
public sealed class DiscordTurnLinkTests
{
    private static int nextUserId = 700000; // keeps these accounts apart from other tests, because the server shares its logins
    private SqliteConnection connection = null!;
    private IConfiguration configuration = null!;
    private GameHub hub = null!;

    // A real server hub on a throwaway in-memory database, with nobody connected to it.
    [TestInitialize]
    public void Initialize()
    {
        connection = new SqliteConnection("Data Source=" + Guid.NewGuid().ToString("N") + ";Mode=Memory;Cache=Shared");
        connection.Open();
        Dictionary<string, string?> settings = new Dictionary<string, string?>();
        settings.Add("ConnectionStrings:TreacheryDatabase", connection.ConnectionString);
        settings.Add("SiteUrl", "https://treachery.example/");
        settings.Add("DiscordClientId", "123456789");
        configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        DbContextOptions<TreacheryContext> options = new DbContextOptionsBuilder<TreacheryContext>().UseSqlite(connection.ConnectionString).Options;
        using TreacheryContext db = new TreacheryContext(options, configuration);
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("INSERT INTO sqlite_sequence(name,seq) VALUES ('Users',{0})", Interlocked.Add(ref nextUserId, 100));

        hub = new GameHub(options, configuration, new GameInfoSummaryCache(), Substitute.For<IHubContext<GameHub, IGameClient>>(),
            Substitute.For<IBotEventScheduler>(), Substitute.For<ILogger<GameHub>>());
        hub.Context = Substitute.For<HubCallerContext>();
        hub.Context.ConnectionId.Returns(Guid.NewGuid().ToString());
        hub.Groups = Substitute.For<IGroupManager>();
        hub.Clients = Substitute.For<IHubCallerClients<IGameClient>>();
        hub.Clients.Group(Arg.Any<string>()).Returns(Substitute.For<IGameClient>());
    }

    [TestCleanup]
    public void Cleanup()
    {
        hub.Dispose();
        connection.Dispose();
    }

    // Makes an account and returns its login token.
    private async Task<string> SignIn(string playerName)
    {
        string passwordHash = new string('a', 64);
        Result<LoginInfo> result = await hub.RequestCreateUser(Guid.NewGuid().ToString("N"), passwordHash, "player@example.com", playerName);
        Assert.IsTrue(result.Success);
        return result.Contents!.Token;
    }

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

    [TestMethod]
    public async Task SettingsRequestRefusesAnyoneOutsideTheGame()
    {
        string host = await SignIn("Host");
        string watcher = await SignIn("Watcher");
        string outsider = await SignIn("Outsider");
        Result<GameInitInfo> created = await hub.RequestCreateGame("Game", host, "", "", "");
        string gameId = created.Contents!.GameId;
        Assert.IsTrue((await hub.RequestObserveGame(watcher, gameId, "")).Success);

        // The outsider is signed in and knows the real game ID. Watching isn't enough either.
        Result<DiscordSettings> toOutsider = await hub.RequestDiscordSettings(outsider, gameId);
        Assert.AreEqual(ErrorType.UserNotInGame, toOutsider.Error);
        Assert.IsNull(toOutsider.Contents);
        Result<DiscordSettings> toWatcher = await hub.RequestDiscordSettings(watcher, gameId);
        Assert.AreEqual(ErrorType.UserNotInGame, toWatcher.Error);
        Assert.IsNull(toWatcher.Contents);

        // A made-up login or game ID gets nothing.
        Result<DiscordSettings> badLogin = await hub.RequestDiscordSettings("made-up", gameId);
        Assert.AreEqual(ErrorType.UserNotFound, badLogin.Error);
        Assert.IsNull(badLogin.Contents);
        Result<DiscordSettings> badGame = await hub.RequestDiscordSettings(host, "made-up");
        Assert.AreEqual(ErrorType.GameNotFound, badGame.Error);
        Assert.IsNull(badGame.Contents);
    }

    [TestMethod]
    public async Task SettingsRequestTellsYouWhatYouMayDo()
    {
        string host = await SignIn("Host");
        string player = await SignIn("Player");
        Result<GameInitInfo> created = await hub.RequestCreateGame("Game", host, "", "", "");
        string gameId = created.Contents!.GameId;
        Assert.IsTrue((await hub.RequestJoinGame(player, gameId, "", -1)).Success);

        // The host also plays, so they get everything.
        Result<DiscordSettings> toHost = await hub.RequestDiscordSettings(host, gameId);
        Assert.IsTrue(toHost.Success);
        Assert.IsTrue(toHost.Contents!.CanManageChannel);
        Assert.IsTrue(toHost.Contents.CanGetTurnAlerts);
        Assert.IsTrue(toHost.Contents.CanGetHostAlerts);

        // The other player only gets turn alerts.
        Result<DiscordSettings> toPlayer = await hub.RequestDiscordSettings(player, gameId);
        Assert.IsTrue(toPlayer.Success);
        Assert.IsFalse(toPlayer.Contents!.CanManageChannel);
        Assert.IsTrue(toPlayer.Contents.CanGetTurnAlerts);
        Assert.IsFalse(toPlayer.Contents.CanGetHostAlerts);
    }

    [TestMethod]
    public async Task OnlyAHostCanStartConnectingAChannel()
    {
        string host = await SignIn("Host");
        string player = await SignIn("Player");
        string watcher = await SignIn("Watcher");
        string outsider = await SignIn("Outsider");
        Result<GameInitInfo> created = await hub.RequestCreateGame("Game", host, "", "", "");
        string gameId = created.Contents!.GameId;
        Assert.IsTrue((await hub.RequestJoinGame(player, gameId, "", -1)).Success);
        Assert.IsTrue((await hub.RequestObserveGame(watcher, gameId, "")).Success);

        string[] refused = new string[] { player, watcher, outsider };
        foreach (string login in refused)
        {
            Result<DiscordApprovalPage> no = await hub.RequestConnectDiscordChannel(login, gameId);
            Assert.AreEqual(ErrorType.NoHost, no.Error);
            Assert.IsNull(no.Contents);
        }
        Assert.AreEqual(ErrorType.UserNotFound, (await hub.RequestConnectDiscordChannel("made-up", gameId)).Error);
        Assert.AreEqual(ErrorType.GameNotFound, (await hub.RequestConnectDiscordChannel(host, "made-up")).Error);

        Result<DiscordApprovalPage> yes = await hub.RequestConnectDiscordChannel(host, gameId);
        Assert.IsTrue(yes.Success);
        string code = CodeIn(yes.Contents!.Address);
        Assert.AreEqual("https://discord.com/oauth2/authorize?response_type=code&client_id=123456789&scope=webhook.incoming&state=" + code
            + "&redirect_uri=https%3A%2F%2Ftreachery.example%2Fdiscord%2Freturn", yes.Contents.Address);

        // The code leads back to this host, this game and this purpose.
        DiscordApproval? trip = DiscordApprovals.Take(DiscordApprovals.Pending, code, yes.Contents.BrowserKey, DateTime.UtcNow);
        Assert.IsNotNull(trip);
        Assert.AreEqual(gameId, trip.GameId);
        Assert.AreEqual((await hub.GetLoginInfo(host)).Contents!.UserId, trip.UserId);
        Assert.AreEqual(DiscordOperation.ConnectChannel, trip.Operation);
    }

    [TestMethod]
    public async Task PlayersAndHostsCanStartConnectingTheirOwnAccount()
    {
        string host = await SignIn("Host");
        string player = await SignIn("Player");
        string watcher = await SignIn("Watcher");
        string outsider = await SignIn("Outsider");
        Result<GameInitInfo> created = await hub.RequestCreateGame("Game", host, "", "", "");
        string gameId = created.Contents!.GameId;
        Assert.IsTrue((await hub.RequestJoinGame(player, gameId, "", -1)).Success);
        Assert.IsTrue((await hub.RequestObserveGame(watcher, gameId, "")).Success);

        string[] refused = new string[] { watcher, outsider };
        foreach (string login in refused)
        {
            Result<DiscordApprovalPage> no = await hub.RequestConnectDiscordAccount(login, gameId);
            Assert.AreEqual(ErrorType.UserNotInGame, no.Error);
            Assert.IsNull(no.Contents);
        }

        string[] allowed = new string[] { host, player };
        foreach (string login in allowed)
        {
            Result<DiscordApprovalPage> yes = await hub.RequestConnectDiscordAccount(login, gameId);
            Assert.IsTrue(yes.Success);
            Assert.Contains("&scope=identify&", yes.Contents!.Address);
            DiscordApproval? trip = DiscordApprovals.Take(DiscordApprovals.Pending, CodeIn(yes.Contents.Address), yes.Contents.BrowserKey, DateTime.UtcNow);
            Assert.IsNotNull(trip);
            Assert.AreEqual((await hub.GetLoginInfo(login)).Contents!.UserId, trip.UserId);
            Assert.AreEqual(DiscordOperation.ConnectAccount, trip.Operation);
        }
    }

    [TestMethod]
    public async Task ConnectingIsUnavailableUntilTheServerIsSetUpForDiscord()
    {
        string host = await SignIn("Host");
        Result<GameInitInfo> created = await hub.RequestCreateGame("Game", host, "", "", "");
        configuration["DiscordClientId"] = "";

        Assert.AreEqual(ErrorType.DiscordUnavailable, (await hub.RequestConnectDiscordChannel(host, created.Contents!.GameId)).Error);
        Assert.AreEqual(ErrorType.DiscordUnavailable, (await hub.RequestConnectDiscordAccount(host, created.Contents.GameId)).Error);
    }

    // Pulls our random code out of the Discord address.
    private static string CodeIn(string address)
    {
        int start = address.IndexOf("&state=", StringComparison.Ordinal) + "&state=".Length;
        return address.Substring(start, 64);
    }
}
