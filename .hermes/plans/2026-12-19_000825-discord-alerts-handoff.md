# Handoff: Discord turn alerts, one channel per game

## What we decided

Build toward a private Discord server with a separate channel for each Treachery.online game. Send turn alerts to that game's channel so alerts for different games do not mix. This is a more reusable direction for a feature the Treachery.online developers might eventually merge than the existing proposal, which targets one hard-coded game and one channel.

For the first version, players or the game operator create the channel and connect the game to it. Do **not** require Treachery.online to create Discord channels automatically. Channel creation would require a Discord bot with stronger permissions, increasing implementation, setup, and security burden. Revisit automation only if manual channel setup proves too awkward.

## Important distinction

The ASP.NET background service runs on the machine hosting the Treachery.online game server—not in Discord and not in players' browsers. It checks active game state and sends a Discord message. Discord is the destination. A private Discord server is the community space; each game's channel is the destination for that game's notifications.

## Proposed MVP shape

- Support multiple games, each linked to one existing channel in the private Discord server.
- Send only turn/waiting notifications to the linked channel. Do not send game details, private actions, email digests, or login links.
- Mention only the Discord users who need to act; do not alert for bots or unrelated games.
- Prefer a Discord bot/app integration with narrowly scoped permissions for posting to linked channels, rather than one globally configured webhook. Channel linking and authorization still need a clear, mergeable design.
- No automatic channel creation in the MVP. No assumption that one server process per game is needed. A single hosted service can watch multiple games; if the site runs multiple server instances, notification delivery must avoid duplicate posts.

## Existing plan and branch

The earlier, narrower proposal is `.hermes/plans/2026-12-18_235539-discord-turns.md`. It is on branch `docs/discord-turn-alerts`, commit `01c54d66`, pushed to `origin` in `adamsocki/treachery.online`. That plan should be revised before implementation: replace the one-game/one-channel scope with per-game channel linking; reconsider the webhook-only transport and single-game polling assumptions; retain its TDD and private-pilot safeguards. The plan was not implemented. `AGENTS.md` is an unrelated untracked file and must be left alone.

## Next time

1. Read the existing proposal and this handoff.
2. Decide the simplest secure way to link a game to an existing Discord channel (and identify whether the target is an upstream-compatible feature or a deployment-specific add-on).
3. Revise the implementation plan for multiple games and per-game destinations, specifying duplicate prevention across multiple server instances.
4. Keep live Discord setup and any real mentions behind an explicit pilot checkpoint.

## Still open

- Is this intended for the upstream Treachery.online project, or a separately deployed add-on? The game server must be able to observe the games to send alerts.
- How does a player or host link a game to a channel, and who is allowed to configure that link?
- Should notifications go to every player who needs to act, or only users who opted in?
- What Discord integration and minimum permissions will upstream maintainers accept?
- If the production site has multiple server instances, what shared mechanism ensures a given turn is posted only once?
