namespace Treachery.Server;

public partial class GameHub
{
    // Tells the caller what they may do with this game's Discord settings.
    public async Task<Result<DiscordSettings>> RequestDiscordSettings(string userToken, string gameId)
    {
        if (!AreValid<DiscordSettings>(userToken, gameId, out LoggedInUser? user, out ManagedGame? game, out Result<DiscordSettings> error))
        {
            return error;
        }
        if (!DiscordAccess.CanSeeChannel(game.Game, user.Id))
        {
            return Error<DiscordSettings>(ErrorType.UserNotInGame);
        }

        DiscordSettings settings = new DiscordSettings();
        settings.CanManageChannel = DiscordAccess.CanManageChannel(game.Game, user.Id);
        settings.CanGetTurnAlerts = DiscordAccess.CanGetTurnAlerts(game.Game, user.Id);
        settings.CanGetHostAlerts = DiscordAccess.CanGetHostAlerts(game.Game, user.Id);
        await Task.CompletedTask;
        return Success(settings);
    }
}
