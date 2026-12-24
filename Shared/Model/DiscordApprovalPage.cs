namespace Treachery.Shared;

// Where to send someone to approve in Discord. Their browser keeps BrowserKey in a cookie until they come back.
public class DiscordApprovalPage
{
    public string Address { get; set; } = "";
    public string BrowserKey { get; set; } = "";
}
