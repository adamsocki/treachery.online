using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Treachery.Server;
using Treachery.Shared;

namespace Treachery.Test;

// Manual check: sends one real Discord message. It is skipped unless both variables are set.
[TestClass]
public sealed class DiscordTurnLivePing
{
    [TestMethod]
    public async Task SendsOneRealPing()
    {
        string? webhook = Environment.GetEnvironmentVariable("TREACHERY_DISCORD_TEST_WEBHOOK");
        string? discordId = Environment.GetEnvironmentVariable("TREACHERY_DISCORD_TEST_USER");
        if (string.IsNullOrEmpty(webhook) || string.IsNullOrEmpty(discordId))
        {
            Assert.Inconclusive("Set the webhook and user variables to send a real ping.");
            return;
        }
        // Never put the webhook in a message, because anyone who has it can post to the channel.
        if (!Regex.IsMatch(webhook, @"\Ahttps://discord\.com/api/webhooks/[0-9]{17,20}/[A-Za-z0-9_-]+\z"))
        {
            Assert.Fail("The webhook isn't a Discord webhook address. Nothing was sent.");
        }

        // User 41 owes a bid and chose "after 5 minutes". The clock is fake, so there's no real wait.
        Game game = GameStatusTests.CreateBiddingGame(Phase.Bidding, AuctionType.WhiteSilent);
        game.Participation.SeatedPlayers.Add(41, 0);
        Dictionary<int, string> optedIn = new Dictionary<int, string>();
        optedIn.Add(41, discordId);
        Dictionary<string, TimeSpan> delays = new Dictionary<string, TimeSpan>();
        delays.Add(discordId, TimeSpan.FromMinutes(5));
        List<DiscordWait> waits = new List<DiscordWait>();
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        DiscordTurns.Observe(waits, game.CurrentTurn, game.CurrentPhase, DiscordTurns.Waiting(game, optedIn), null, start);
        List<string> due = DiscordTurns.TakeDue(waits, start.AddMinutes(5), delays);
        Assert.HasCount(1, due, "Nobody to ping. Check that the user variable is a Discord ID. Nothing was sent.");

        // Only this one person can be mentioned: no roles and no @everyone.
        Dictionary<string, object> allowedMentions = new Dictionary<string, object>();
        allowedMentions.Add("parse", new string[0]);
        allowedMentions.Add("users", due);
        Dictionary<string, object> message = new Dictionary<string, object>();
        message.Add("content", "<@" + due[0] + "> — your move in Treachery.");
        message.Add("allowed_mentions", allowedMentions);

        using HttpClientHandler handler = new HttpClientHandler();
        handler.AllowAutoRedirect = false;
        using HttpClient client = new HttpClient(handler);
        client.Timeout = TimeSpan.FromSeconds(5);
        using StringContent body = new StringContent(JsonSerializer.Serialize(message), Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await client.PostAsync(webhook + "?wait=true", body);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
