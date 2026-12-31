# Gymbert

The gym bro who’s never there but always has something to say. Connect Hevy for a private reaction to a completed workout, ask how it compared and optionally continue in a Telegram bot. No dashboard, public feed or write access to Hevy.

## Try the local build

Use the .NET 10 SDK or newer with the .NET 10 runtime, Node 22.18+, npm and SQL Server. Configure the server connection in ASP.NET Core user secrets as `ConnectionStrings:Gymbert` (or set `ConnectionStrings__Gymbert` in the server environment). Create the database and run the reviewed SQL scripts described in [storage](docs/storage.md) before launching. See [storage and existing data](docs/storage.md) first if you used the SQLite version. Use a trusted ASP.NET localhost HTTPS development certificate. From the repository root in PowerShell, run the following.

```powershell
$client = 'react-vite-shadcn-typescript-template.client'
$server = 'react-vite-shadcn-typescript-template.Server'
npm.cmd --prefix $client ci
npm.cmd --prefix $client run build
dotnet run --project $server --launch-profile Gymbert
```

In Visual Studio, select **Gymbert (API + Web)** in the startup dropdown and press F5 to launch Swagger and the Vite frontend together. Choose Chrome as the server browser in Visual Studio.

Open [Gymbert on localhost](https://localhost:65291). The Gymbert launch profile serves the built client and API together. If you need a development certificate, see [Microsoft's dev-certs guide](https://learn.microsoft.com/dotnet/core/tools/dotnet-dev-certs). For hot reload instead, stop the combined server, use the `api` launch profile and run `npm.cmd --prefix $client run dev` in another terminal. Vite proxies `/api` to port 7176.

1. Select **Try the demo**. Enable personalized AI in Settings if a server API key is configured. Expand Bench Press and ask “Any PRs?” to check the evidence.
2. Choose **Sample workout → More volume**. Weight drops from 80 to 70 kg while working volume increases by 690 kg. Try **Compare sets**, “What’s my estimated max?” and **Roast me**.
3. Select **Try Telegram → Link simulator** and switch the channel to **Telegram demo**. Ask “Where were you?” Both sides of the exchange appear in the same thread.
4. In Settings, pause workout messages. Direct replies still work. Clear history, unlink, or end the demo when finished.

Every demo has a random account and an isolated server-side thread. The five sample workouts are independent, repeatable scenarios with fixed prior sessions. The simulator exercises channel handling locally. It uses fictional workouts and never calls Hevy or Telegram. OpenAI generation requires explicit AI opt-in in Settings. The demo requires Development, `Demo=true`, localhost and a loopback connection. End the demo to erase it. Closing a tab alone leaves its data on disk.

## Verify

```powershell
npm.cmd --prefix $client run lint
npm.cmd --prefix $client test
npm.cmd --prefix $client run build
dotnet test Server.Tests -c Release
```

The app uses SQL Server through EF Core. The portable tests use the same EF store with a temporary SQLite database. On Windows, set `$env:GYMBERT_TEST_LOCALDB='1'` to run the suite against a fresh SQL Server LocalDB database initialized by the reviewed SSMS scripts. Both modes use fake HTTP handlers. They cover comparison logic, protected sessions, cross-account isolation, deletion, OAuth state and refresh, duplicate signed events, Telegram and the AI cap. No live provider calls or credentials are required.

## Next steps before launch

- Read [provider setup and test checklist](docs/oauth.md). Live accounts require a registered Hevy OAuth app. The local demo can run without one.
- Review [SQL Server migration, data transition and key portability](docs/storage.md). Apply the reviewed SQL scripts to the intended database and provision durable keys before moving any existing data.
- The team’s January 15 target leaves a day ahead of the [Hevy Labs deadline](https://www.hevyapp.com/labs/rules/). Each project can enter one main category. Funniest Idea is the strongest fit for this version. Live verification with a separate tester account is essential before submission.

## Code map

The React frontend uses TypeScript, Vite and the starter's shared shadcn components. See [client notes](react-vite-shadcn-typescript-template.client/README.md). ASP.NET Core owns credentials and persistence. The [chat feature](react-vite-shadcn-typescript-template.Server/Features/Chat/README.md) contains comparisons, fixtures, private replies, provider adapters and storage. Controllers handle auth, account actions and signed callbacks.



