using System.Security.Cryptography;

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

    // A host wants to connect this game to a Discord channel.
    public async Task<Result<DiscordApprovalPage>> RequestConnectDiscordChannel(string userToken, string gameId)
    {
        if (!AreValid<DiscordApprovalPage>(userToken, gameId, out LoggedInUser? user, out ManagedGame? game, out Result<DiscordApprovalPage> error))
        {
            return error;
        }
        if (!DiscordAccess.CanManageChannel(game.Game, user.Id))
        {
            return Error<DiscordApprovalPage>(ErrorType.NoHost);
        }
        await Task.CompletedTask;
        return StartDiscordApproval(user.Id, gameId, DiscordOperation.ConnectChannel);
    }

    // A player or host wants to connect their own Discord account for this game.
    public async Task<Result<DiscordApprovalPage>> RequestConnectDiscordAccount(string userToken, string gameId)
    {
        if (!AreValid<DiscordApprovalPage>(userToken, gameId, out LoggedInUser? user, out ManagedGame? game, out Result<DiscordApprovalPage> error))
        {
            return error;
        }
        if (!DiscordAccess.CanGetTurnAlerts(game.Game, user.Id) && !DiscordAccess.CanGetHostAlerts(game.Game, user.Id))
        {
            return Error<DiscordApprovalPage>(ErrorType.UserNotInGame);
        }
        await Task.CompletedTask;
        return StartDiscordApproval(user.Id, gameId, DiscordOperation.ConnectAccount);
    }

    // Call this only after checking that the person may do this.
    private Result<DiscordApprovalPage> StartDiscordApproval(int userId, string gameId, DiscordOperation operation)
    {
        string? clientId = Configuration["DiscordClientId"];
        if (string.IsNullOrEmpty(clientId))
        {
            return Error<DiscordApprovalPage>(ErrorType.DiscordUnavailable);
        }

        DiscordApproval approval = new DiscordApproval();
        approval.BrowserKey = RandomNumberGenerator.GetHexString(64);
        approval.GameId = gameId;
        approval.UserId = userId;
        approval.Revision = 0; // todo: use the saved link's revision once links are saved
        approval.Operation = operation;
        string code = DiscordApprovals.Start(DiscordApprovals.Pending, approval, DateTime.UtcNow);

        DiscordApprovalPage page = new DiscordApprovalPage();
        page.Address = DiscordApprovals.PageAddress(clientId, SiteUrl(), operation, code);
        page.BrowserKey = approval.BrowserKey;
        return Success(page);
    }
}
