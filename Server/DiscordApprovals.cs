using System.Security.Cryptography;

namespace Treachery.Server;

// Keeps track of trips to Discord's approval page until the person comes back.
public static class DiscordApprovals
{
    // The trips in progress on this server. A restart forgets them, and people just start again.
    public static readonly ConcurrentDictionary<string, DiscordApproval> Pending = new ConcurrentDictionary<string, DiscordApproval>();

    // Discord's approval page. We only ask for what this trip needs.
    public static string PageAddress(string clientId, string siteUrl, DiscordOperation operation, string code)
    {
        string scope = "identify"; // who you are, nothing else
        if (operation == DiscordOperation.ConnectChannel)
        {
            scope = "webhook.incoming"; // permission to post in one channel the host picks
        }
        string returnAddress = siteUrl.TrimEnd('/') + "/discord/return";
        return "https://discord.com/oauth2/authorize?response_type=code"
            + "&client_id=" + Uri.EscapeDataString(clientId)
            + "&scope=" + scope
            + "&state=" + code
            + "&redirect_uri=" + Uri.EscapeDataString(returnAddress);
    }

    // Saves the trip and returns the random code Discord will hand back to us.
    public static string Start(ConcurrentDictionary<string, DiscordApproval> pending, DiscordApproval approval, DateTime now)
    {
        // Clear out trips nobody came back from.
        foreach (KeyValuePair<string, DiscordApproval> old in pending)
        {
            if (now >= old.Value.Expires)
            {
                pending.TryRemove(old.Key, out _);
            }
        }

        string code = RandomNumberGenerator.GetHexString(64);
        approval.Expires = now.AddMinutes(10);
        pending[code] = approval;
        return code;
    }

    // Returns the trip this code belongs to, or null if we shouldn't trust it. Any try uses the code up.
    public static DiscordApproval? Take(ConcurrentDictionary<string, DiscordApproval> pending, string? code, string browserKey, DateTime now)
    {
        if (code == null || !pending.TryRemove(code, out DiscordApproval? approval))
        {
            return null;
        }
        if (now >= approval.Expires || approval.BrowserKey != browserKey)
        {
            return null;
        }
        return approval;
    }
}
