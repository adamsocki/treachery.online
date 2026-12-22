namespace Treachery.Server;

// One person the game is waiting on, and whether they have been pinged for it.
public class DiscordWait
{
    public string DiscordId = "";
    public int Turn;
    public Phase Phase;
    public DateTime Since;
    public bool Sent;
}
