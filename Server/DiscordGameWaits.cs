namespace Treachery.Server;

// Everyone one game is waiting on. Revision goes up each time the game's Discord channel link changes.
public class DiscordGameWaits
{
    public int Revision;
    public List<DiscordWait> Players = new List<DiscordWait>();
    public List<DiscordWait> Hosts = new List<DiscordWait>();
}
