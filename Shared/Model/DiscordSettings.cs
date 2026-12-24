namespace Treachery.Shared;

// What one person may do with a game's Discord settings. It never describes anyone else.
public class DiscordSettings
{
    public bool CanManageChannel { get; set; }
    public bool CanGetTurnAlerts { get; set; }
    public bool CanGetHostAlerts { get; set; }
}
