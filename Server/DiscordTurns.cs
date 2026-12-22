namespace Treachery.Server;


using System.Text.RegularExpressions;

public static class DiscordTurns 
{
    // Returns a list of Discord IDs for players who are still waiting to take their turn in the game.
    // purpose: to determine which players have opted in to receive turn reminders, we create a dictionary mapping Discord IDs to server identifiers.
    // public static List<string> Waiting(Game game, IReadOnlyDictionary<int, string> optedIn)
    // {
    //     List<string> ids = new List<string>();
    //     return ids;
    // }

     public static List<string> Waiting(Game game, IReadOnlyDictionary<int, string> optedIn)
    {
        List<string> ids = new List<string>();
        if (game.CurrentPhase <= Phase.AwaitingPlayers || game.CurrentMainPhase == MainPhase.Ended)
        {   // before the game starts or after it ends, nobody is waiting.
            return ids;
        }
        foreach (KeyValuePair<int, int> seat in game.Participation.SeatedPlayers) // goes through every seated user
        {
            optedIn.TryGetValue(seat.Key, out string? id);
            if (seat.Value < 0 || id == null || !Regex.IsMatch(id, @"\A[1-9][0-9]{16,19}\z") || ids.Contains(id)) //skips anyone who hasn't opted in, has an ID that isn't a real Discord ID (17–20 digits), or is already on the list. That's what blocks @everyone.
            {
                continue;
            }
            Player? player = game.GetPlayerByUserId(seat.Key);  
            if (player == null || player.IsBot || game.Participation.Observers.Contains(seat.Key)) //skips bots and people who are only watching
            {
                continue;
            }
            GameStatus status = GameStatus.DetermineStatus(game, player, true);
            if (status.WaitingForMe(player, false)) //asks the game itself whether this player owes a move. false means host chores like "Continue the game" don't count as a turn.
            {
                ids.Add(id);
            }
        }
        return ids;
    }

    // Returns the Discord IDs of hosts to ping when the game is stuck on a host-only step.
    public static List<string> WaitingHosts(Game game, IReadOnlyDictionary<int, string> hostOptedIn)
    {
        List<string> ids = new List<string>();
        if (game.CurrentPhase <= Phase.AwaitingPlayers || game.CurrentMainPhase == MainPhase.Ended)
        {   // before the game starts or after it ends, nobody is waiting.
            return ids;
        }
        GameStatus status = GameStatus.DetermineStatus(game, null, false);
        if (!status.WaitingForHost)
        {   // the game is waiting on players, not the host.
            return ids;
        }
        foreach (int userId in game.Participation.Hosts) // goes through every current host
        {
            hostOptedIn.TryGetValue(userId, out string? id);
            if (id == null || !Regex.IsMatch(id, @"\A[1-9][0-9]{16,19}\z") || ids.Contains(id)) // same Discord ID check as Waiting
            {
                continue;
            }
            ids.Add(id);
        }
        return ids;
    }
}
