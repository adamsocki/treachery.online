namespace Treachery.Server;

// One trip to Discord's approval page: who started it, in which browser, and what for.
public class DiscordApproval
{
    public string BrowserKey = "";
    public string GameId = "";
    public int UserId;
    public int Revision;
    public DiscordOperation Operation;
    public DateTime Expires;
}
