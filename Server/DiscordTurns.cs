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

    // Records who the game is waiting on and since when. actedId is the Discord ID of whoever just moved, or null if nobody did.
    // Keep one list of waits for players and another for hosts.
    public static void Observe(List<DiscordWait> waits, int turn, Phase phase, List<string> waiting, string? actedId, DateTime now)
    {
        for (int i = waits.Count - 1; i >= 0; i--) // goes backwards, so removing one doesn't skip the next
        {
            if (!waiting.Contains(waits[i].DiscordId))
            {   // the game no longer needs them.
                waits.RemoveAt(i);
            }
        }
        foreach (string id in waiting)
        {
            bool known = false;
            foreach (DiscordWait wait in waits)
            {
                if (wait.DiscordId == id)
                {
                    known = true;
                    if (id == actedId || wait.Turn != turn || wait.Phase != phase)
                    {   // they just moved, or the game moved on, and they're needed again. Their wait starts over.
                        wait.Turn = turn;
                        wait.Phase = phase;
                        wait.Since = now;
                        wait.Sent = false;
                    }
                }
            }
            if (known)
            {   // already on the list, so this is the same wait.
                continue;
            }
            DiscordWait added = new DiscordWait();
            added.DiscordId = id;
            added.Turn = turn;
            added.Phase = phase;
            added.Since = now;
            waits.Add(added);
        }
    }

    // Returns the Discord IDs to ping now, and marks them as pinged.
    public static List<string> TakeDue(List<DiscordWait> waits, DateTime now, IReadOnlyDictionary<string, TimeSpan> delays)
    {
        List<string> ids = new List<string>();
        foreach (DiscordWait wait in waits)
        {
            if (wait.Sent)
            {   // already pinged for this wait.
                continue;
            }
            delays.TryGetValue(wait.DiscordId, out TimeSpan delay); // no saved choice means zero, which is "Right away"
            if (now - wait.Since < delay)
            {   // they haven't been awaited long enough yet.
                continue;
            }
            wait.Sent = true;
            ids.Add(wait.DiscordId);
        }
        return ids;
    }

    // Finds one game's waits. A new game or a changed channel link starts with an empty set.
    public static DiscordGameWaits WaitsFor(Dictionary<string, DiscordGameWaits> games, string gameId, int revision)
    {
        games.TryGetValue(gameId, out DiscordGameWaits? found);
        if (found == null || found.Revision != revision)
        {
            found = new DiscordGameWaits();
            found.Revision = revision;
            games[gameId] = found;
        }
        return found;
    }
}
