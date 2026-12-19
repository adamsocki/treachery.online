# Treachery.online

Treachery.online is a multiplayer Dune board game. The Blazor WebAssembly client and ASP.NET Core server each run the same `Treachery.Shared.Game`. The server validates actions and broadcasts accepted events over SignalR (`/gameHub`). Every client executes those events locally, so rule changes must replay consistently.

## Build and test

Use the .NET 11 SDK and a Node.js version with `node:test`. Run these from the repository root. The solution build restores NuGet packages. Rebuild after edits before using `--no-build`.

```sh
dotnet build treachery.online.sln
dotnet test Test/Treachery.Test.csproj --no-build --filter 'FullyQualifiedName!~BotSimulationTests&FullyQualifiedName!~RegressionTests&TestCategory!=Savegame'
node --test Test/*.test.cjs
```

- The filtered command runs MSTest and bUnit without the long simulations or external savegames. For a focused check: `dotnet test Test/Treachery.Test.csproj --no-build --filter FullyQualifiedName~GameEventSerializationTests`.
- Full suite: `dotnet test Test/Treachery.Test.csproj --no-build`. `BotSimulationTests` simulates thousands of games. `RegressionTests` and `SavegameComponentReplayTests` report inconclusive without `savegame*.json` in the test working directory (`Test/bin/Debug/net11.0/` for the build above). `TREACHERY_SAVEGAME_LIMIT` caps component replay per version for the two newest versions only.
- Use `Test/` for client tests too. `Client.Test/` and `ML/Treachery.ML/` target .NET 10 and are outside `treachery.online.sln`.
- There is no separate lint command or CI workflow. `.editorconfig` disables namespace/path checks and relaxes naming checks in `Shared/Events/`. Keep the `Treachery.Shared` namespace there.

## Local server

- `dotnet run --project Server/Treachery.Server.csproj --no-build` uses the Development profile (`https://localhost:5001`, `http://localhost:5000`). The server hosts the Blazor client.
- Known startup blocker: Development currently fails before listening. `Server/Program.cs` registers `GameServerStartupService` as a singleton, but its constructor requests scoped `DbContextOptions<TreacheryContext>`. This fails service validation before SQLite opens.
- Point `ConnectionStrings__TreacheryDatabase` at a disposable SQLite database for local runs. Startup migrates the schema, compresses legacy game data, prunes old error logs and restores games before serving requests. Never share a database between old and new builds.
- Compression belongs in `Server/Data/`. Downloaded saves and SignalR payloads remain JSON. `Server/.config/dotnet-tools.json` pins `dotnet-ef` 3.1.6, while the server uses EF Core 11.

## Changing a game action

Trace `TraitorsSelected` across the following files as a working example:

- Put phase rules in the matching `Shared/Game_*.cs` partial. `Shared/Game_Events.cs` controls which actions `GetApplicableEvents` offers players and hosts.
- Define the event in `Shared/Events/`. `Validate()` returns `null` on success or a `Message` explaining rejection. Mutate state in `ExecuteConcreteEvent()` so `GameEvent.Execute` runs the pre- and post-event hooks.
- Register each concrete type with `[JsonDerivedType]` in `Shared/Events/GameEvent.cs`. Mark computed get-only properties `[JsonIgnore]`. `GameEventJsonTypeInfoResolver` serializes even private readonly fields, so renaming an ID field can break saved games.
- Keep `Request<EventName>` in `Shared/Model/IGameHub.cs` and `Server/GameHub_GameEvents.cs` in sync. `Client/Client.cs` builds the method name from the event type at runtime.
- For a panel action, map the event in `Client/OtherComponents/ActionPanel.razor`. Its `Client/GameEventComponents/<EventName>Component.razor` inherits `GameEventComponent<T>` and constructs `ConfirmedResult`.
- Check bot selection in `Bots/Treachery.Bots/Basic/Bot.cs` and the matching `Bot_*.cs` partial. For replay-sensitive changes, check existing `Game.Version` branches and preserve the order of seeded `Game.Random` draws.
