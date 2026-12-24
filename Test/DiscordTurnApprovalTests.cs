using System.Collections.Concurrent;
using Treachery.Server;

namespace Treachery.Test;

[TestClass]
public sealed class DiscordTurnApprovalTests
{
    private static readonly DateTime Now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static DiscordApproval HostConnectsChannel()
    {
        DiscordApproval approval = new DiscordApproval();
        approval.BrowserKey = "browser-1";
        approval.GameId = "game-1";
        approval.UserId = 41;
        approval.Revision = 3;
        approval.Operation = DiscordOperation.ConnectChannel;
        return approval;
    }

    [TestMethod]
    public void ApprovalCodeWorksOnce()
    {
        ConcurrentDictionary<string, DiscordApproval> pending = new ConcurrentDictionary<string, DiscordApproval>();
        string code = DiscordApprovals.Start(pending, HostConnectsChannel(), Now);

        DiscordApproval? taken = DiscordApprovals.Take(pending, code, "browser-1", Now.AddMinutes(9));
        Assert.IsNotNull(taken);
        Assert.AreEqual("game-1", taken.GameId);
        Assert.AreEqual(41, taken.UserId);
        Assert.AreEqual(3, taken.Revision);
        Assert.AreEqual(DiscordOperation.ConnectChannel, taken.Operation);

        // Using the same code again gets nothing.
        Assert.IsNull(DiscordApprovals.Take(pending, code, "browser-1", Now.AddMinutes(9)));
    }

    [TestMethod]
    public void ApprovalCodeIsRefusedWhenLateMadeUpOrFromAnotherBrowser()
    {
        ConcurrentDictionary<string, DiscordApproval> pending = new ConcurrentDictionary<string, DiscordApproval>();

        string late = DiscordApprovals.Start(pending, HostConnectsChannel(), Now);
        Assert.IsNull(DiscordApprovals.Take(pending, late, "browser-1", Now.AddMinutes(10)));

        string swapped = DiscordApprovals.Start(pending, HostConnectsChannel(), Now);
        Assert.IsNull(DiscordApprovals.Take(pending, swapped, "browser-2", Now));
        Assert.IsNull(DiscordApprovals.Take(pending, swapped, "browser-1", Now)); // the failed try used it up

        Assert.IsNull(DiscordApprovals.Take(pending, "made-up", "browser-1", Now));
        Assert.IsNull(DiscordApprovals.Take(pending, null, "browser-1", Now));
    }

    [TestMethod]
    public void StartingAnApprovalClearsOutExpiredOnes()
    {
        ConcurrentDictionary<string, DiscordApproval> pending = new ConcurrentDictionary<string, DiscordApproval>();
        string first = DiscordApprovals.Start(pending, HostConnectsChannel(), Now);
        string second = DiscordApprovals.Start(pending, HostConnectsChannel(), Now.AddMinutes(5));
        Assert.AreNotEqual(first, second);

        // At 10 minutes the first has expired and the second hasn't.
        string third = DiscordApprovals.Start(pending, HostConnectsChannel(), Now.AddMinutes(10));
        Assert.IsFalse(pending.ContainsKey(first));
        Assert.IsTrue(pending.ContainsKey(second));
        Assert.IsTrue(pending.ContainsKey(third));
    }
}
