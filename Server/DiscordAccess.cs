namespace Treachery.Server;

// Who may see or change a game's Discord settings. Knowing the game ID is never enough.
public static class DiscordAccess
{
    // Players and hosts can see which channel the game uses. People only watching can't.
    public static bool CanSeeChannel(Game game, int userId)
    {
        return game.IsPlayer(userId) || game.IsHost(userId);
    }

    // Only a current host can connect, change or disconnect the channel.
    public static bool CanManageChannel(Game game, int userId)
    {
        return game.IsHost(userId);
    }

    // Turn alerts are for people with a seat.
    public static bool CanGetTurnAlerts(Game game, int userId)
    {
        return game.IsPlayer(userId);
    }

    // Host alerts are for current hosts, seated or not.
    public static bool CanGetHostAlerts(Game game, int userId)
    {
        return game.IsHost(userId);
    }
}
