# Provider setup and release checks

The local demo requires a configured SQL Server connection, without provider credentials. Use ASP.NET Core user secrets for development or inject environment variables into the **server process**. Never put provider secrets in Vite variables, client bundles, source files, URLs shared with testers or request logs. Restart after changing configuration.

| Environment variable | Purpose |
| --- | --- |
| `Hevy__ClientId`, `Hevy__ClientSecret` | OAuth app credentials. The client secret also verifies webhook signatures. |
| `Hevy__Callback` | Exact registered HTTPS URL ending in `/api/auth/callback`. Development defaults to `https://localhost:65291/api/auth/callback`. Confirm the portal permits this before use. |
| `AllowedHosts` | The server host name. Defaults to localhost. |
| `Telegram__BotName`, `Telegram__Token` | Bot username without @ and server-only token from BotFather. |
| `Telegram__Secret` | Independent high-entropy webhook secret, 24–256 Telegram-compatible characters. |
| `AI__Key` | Optional dedicated OpenAI API key. Generated responses require explicit user opt-in. |
| `AI__Model`, `AI__PricingModel` | Matching model identifiers. |
| `AI__InputUsdPerMillion`, `AI__OutputUsdPerMillion` | Current published model rates. |
| `AI__HevyDataApproved` | Enable real workout AI processing after confirming applicable Hevy approval. |
| `AI__MonthlyUsd` | Integer from 1 through 20 inclusive, default 15. Outside this range the model is disabled. |
| `ConnectionStrings__Gymbert` | Required SQL Server connection, configured in user secrets or server environment. |
| `DataProtection__KeyDirectory`, `DataProtection__CertificateThumbprint` | Optional pair for a persistent, certificate-protected key ring. See [storage](storage.md). |
| `Demo` | Local demo flag, enabled only in loopback development. |

## Hevy

The [official authentication guide](https://developers.hevy.com/authentication) describes OAuth authorization codes. Register only `read-workout` in the portal. The app uses the documented authorize URL, checks random state against a protected ten-minute browser cookie, and exchanges the code server-side for a stable user ID and rotating tokens. It requires neither an ID token nor a personal API key. Each login updates the same account. Sign-out ends the browser session while leaving the connection active.

Configure the app webhook to POST to the final public HTTPS URL at `/api/hooks/hevy`. Localhost cannot receive provider deliveries. Gymbert checks `Hevy-Signature` over the original bytes, accepts `workout.created`, enqueues once per user and workout and returns HTTP 200 before fetching. Requests for unknown accounts are discarded. A worker retrieves the [workout and exercise history](https://developers.hevy.com/docs) using bearer authorization, rotates expiring tokens and retries failed fetches four times. A paused or unfinished account skips processing. Successful web delivery is committed before optional bot delivery. A failed Telegram send is reported in chat and is not retried automatically.

Confirm the live payloads with a test app before relying on the integration. The adapter expects a direct workout object with id, title, start_time, exercises, exercise_template_id and sets. The history response has exercise_history rows with workout_id, workout_start_time, set_type, reps and weight_kg. Verify history completeness, time zones, assisted exercises, deleted sessions, rate limits and mixed-load handling with real accounts. PRs are Gymbert calculations over returned comparable history, not imported Hevy badges.

## Telegram

Create the bot separately. Register its webhook with [setWebhook](https://core.telegram.org/bots/api#setwebhook) pointing to the final HTTPS URL at `/api/hooks/telegram`, set `secret_token` to the independent secret above and restrict updates to messages. The server does not register webhooks automatically. It checks the secret header, accepts only private chats where the sender owns the chat and handles text up to 400 characters.

After Hevy sign-in, opt in via onboarding or Settings. The [bot deep link](https://core.telegram.org/bots/features#deep-linking) carries a single-use random token. The server keeps its digest for validation and rejects it after ten minutes. Treat the link like a password. Open it and press Start, then finish web onboarding. A chat can belong to one account. Telegram replies appear on the web on the next refresh, normally within 4.5 seconds. Web replies stay on the web. Proactive workout reactions go to both linked channels unless paused. Unlinking stops future sends. Deleting Gymbert data does not erase copies held by Telegram or change Hevy workouts.

## AI and cost

Gymbert uses the configured OpenAI chat model (currently GPT-5.4 nano) to generate personalized replies and automatic workout reactions. For each call, it sends the current request, up to eight recent messages, and facts for up to twelve exercises from the latest workout card. The server calculates all numerical comparisons, estimated maxes and PRs. The model selects which facts to include, and the server appends them verbatim. It rejects unverified numeric output. No account IDs, tokens or credentials are attached. Messages and workout names may themselves contain personal information.

AI is opt-in during onboarding or in Settings. Earlier consent for request classification does not carry over. The user can withdraw consent, clear chat history or delete their account. Gymbert retains up to 150 entries until cleared or deleted, along with the active connection and settings. OpenAI receives the limited context with storage disabled. API inputs are not used for training by default, and abuse-monitoring logs may retain content for up to 30 days or longer in exceptional circumstances. See [OpenAI data controls](https://developers.openai.com/api/docs/guides/your-data) and [Hevy developer terms](https://developers.hevy.com/terms).

The operator must confirm applicable Hevy approval for the AI data use before setting `AI__HevyDataApproved=true` for real workouts. The included notice is an application-specific opt-in, not a substitute for a complete privacy policy or provider approval. The demo can opt in independently using fictional workout cards and typed messages. Without AI availability or consent, it displays workout facts and a service-status message without sending a model request.

The shared UTC-month budget stores reservations in thousandths of a dollar, preserving existing counters. Each call reserves a conservative estimate based on serialized request bytes, additional framing allowance, the configured input/output rates, a 200-token output cap, and a 20% buffer. Reservations round up, including failed or timed-out calls. The default GPT-5.4 nano rates are $0.20 input and $1.25 output per million tokens. See [model pricing](https://developers.openai.com/api/docs/models/gpt-5.4-nano). When switching models, update Model, PricingModel and both rates together. If pricing does not match, generation stops. The cap covers the app's reservations rather than external requests, provider price changes or billing outside this project.


## Live verification still required

1. Review [Hevy’s developer terms](https://developers.hevy.com/terms) and any competition-specific documents. Obtain applicable approvals for recipients, processing, AI and retention. Prepare a privacy notice and verify provider deletion and revocation handling. No automatic Hevy-side disconnect detection is implemented. For local deletion use Settings → Delete my data and revoke access separately in Hevy.
2. Verify the [SQL Server migration and portable key configuration](storage.md), HTTPS ingress, rate limiting, safe log filtering and backup retention. Keep `Demo=false` outside local development. Do not expose the development host publicly.
3. With authorized test accounts, verify consent denial, login, refresh, a real signed workout, provider retries, absence of cross-user access, mobile bot linking and pausing, account deletion and cost fallback. Inspect logs for accidental credentials, OAuth query strings and Telegram token paths. The current tests replace HTTP providers and cannot validate a live registration.
4. Submit only with explicit authorization. No secrets, private links, deployment, registration or external posts belong in the local demo.

