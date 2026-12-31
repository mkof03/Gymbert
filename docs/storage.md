# SQL Server and Entity Framework Core

Gymbert uses the SQL Server provider for EF Core 10 with a database-first workflow. [GymbertContext](../react-vite-shadcn-typescript-template.Server/Data/DatabaseContext/GymbertContext.cs) and the models in `Models/GymbertDB` are reverse-engineered from SQL Server. [EfStore](../react-vite-shadcn-typescript-template.Server/Data/EfStore.cs) uses a factory for short-lived contexts. The app never opens legacy SQLite files, and SQL scripts own the schema.

## Set up a database

Create the dedicated `gymbert` database in SQL Server. In SSMS, run [Gymbert-InitialSqlServer.sql](Gymbert-InitialSqlServer.sql), then [Gymbert-ChatMessages.sql](Gymbert-ChatMessages.sql). An existing initial database only needs the second script. Both scripts record their corresponding original EF migrations.

Provide the connection string as `ConnectionStrings:Gymbert` in server user secrets for development, or as `ConnectionStrings__Gymbert` in the server environment. The server fails startup if this setting is empty. Use a dedicated database, encrypted transport and a validated certificate outside local development. Give the runtime identity only required DML and application lock permissions. Server startup does not create or change the database schema.

For future schema changes, review and apply a SQL script in SSMS, then regenerate the models using the **Package Manager Console** with Gymbert.Server selected:

```powershell
Scaffold-DbContext "Name=ConnectionStrings:Gymbert" Microsoft.EntityFrameworkCore.SqlServer -ContextDir Data\DatabaseContext -OutputDir Models\GymbertDB -DataAnnotations -NoOnConfiguring -Force -Context GymbertContext -Tables Users,Jobs,Budget,ChatMessages
```

Include any new application tables in the scaffold command. Keep custom model behavior in [GymbertContext.Custom.cs](../react-vite-shadcn-typescript-template.Server/Data/DatabaseContext/GymbertContext.Custom.cs) so it survives re-scaffolding. The original handwritten DbContext and migrations are retained as schema history and excluded from compilation. Do not use EF migrations to change a database managed by the scaffolded context.

## What the database holds

- **Users** contains one protected payload per account. Tokens, preferences, Telegram chat ID and the last 128 update IDs stay encrypted. New account payloads exclude chat entries. Owner ID, random session generation and hashed Telegram and link lookups are indexed or directly queryable. Unique filtered indexes allow many unlinked accounts. Updates include the generation, so stale requests cannot recreate a deleted account or overwrite a new login after deletion.
- **ChatMessages** holds individual messages with an application-generated GUID, owner foreign key, per-owner sequence, and encrypted payload. The payload contains the role, text, timestamp, channel and optional workout card. A unique owner/sequence index maintains insertion order. The current 150-entry limit and clear-history actions remove message rows, and account deletion cascades to them. Account settings, chat changes and queued workout completion use a single transaction.
- **Jobs** uses a composite owner and workout key. Due times are Unix UTC seconds. A null due time records completion, including skipped work, so duplicate callbacks stay suppressed after clearing history. Retries advance a revision GUID. Each worker rechecks its candidate under the owner lock. The message and completion commit together. Deleting an account cascades to its jobs. Telegram delivery happens after commit and remains best effort.
- **Budget** tracks shared UTC-month reservation counts. A serializable transaction and update locks protect the first reservation and cap under concurrent requests. Keep the current month intact across server moves. The same transaction pattern protects duplicate scheduling.
- Owner mutations use a SQL Server [session application lock](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql) across the read, action and save sequence. This serializes refresh token rotation without holding a database transaction open during network calls. Use the same database and key ring on all instances. Provide sufficient pool capacity for the lock sessions and ordinary EF operations. Keep server clocks synchronized.

Protect database files, connection secrets, keys, metadata and backups. Clearing a thread keeps connections, preferences and deduplication. Account deletion removes the active row, its chat messages and its jobs. It cannot erase previously delivered Telegram copies or external provider records. Document backup purging and handle provider revocation before launch.

## Key portability

The application name stays `Gymbert.v1`. Account payloads use the protector `Gymbert.Private.v1` followed by the exact account ID. Individual message payloads use `Gymbert.ChatMessage.v1` followed by the account ID, account generation and message GUID in N format. Changing any of these or losing old keys makes stored data unreadable. Preserve the Hevy client ID too, since it participates in the owner hash.

With neither key setting present, [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview) uses its default key repository. Windows user-profile keys may be bound to the original user or machine by DPAPI. Moving a database or copying DPAPI-protected files alone does not make them portable.

For a portable installation, provision both of the following **before writing data**.

- `DataProtection__KeyDirectory` is an absolute persistent directory outside the web root, shared only by authorized service identities in this environment.
- `DataProtection__CertificateThumbprint` identifies a certificate in the service identity’s certificate store. The identity must be able to use its private key. Protect the key ring and back up the certificate and private key separately. Retain access to previous certificates, key files and their required unwrapping credentials during rotation and backup expiry.

A fresh directory or a certificate setting cannot convert older protected data. Test recovery with the target identity before switching any hosts. Never commit certificates, private keys, user secrets or database files. Use separate key rings for different environments.

## Upgrade from embedded chat history

The ChatMessages migration creates the new empty table. The database cannot decrypt legacy account payloads. The updated application reads existing embedded entries and migrates them on the first successful account save, using the existing Data Protection key ring. The account payload and individual encrypted message rows change in one transaction. A failed save leaves the embedded history intact. A clear-history action intentionally removes it. For untouched accounts, the legacy entries remain encrypted in the original blob until their next save.

Apply the schema before starting the updated server. Run only the updated application against the upgraded database. An older build cannot read the new message rows. Preserve a backup and the existing key ring, and do not downgrade the schema after separate rows have been written.

## Safe transition from SQLite

The initial SQL script creates an empty SQL Server schema. It does **not** import accounts, execute a database conversion or erase an existing file. A fresh demo signs in separately and starts with sample cards. Retain the original `App_Data/gymbert.db` and its key material until the transition is verified. If there are real accounts, keep the new worker and AI disabled until their state is reconciled.

1. Stop old writes, webhook intake and workers for cutover. Take a consistent SQLite backup including any pending WAL state, protect the original key ring and capture the application configuration. Test recovery on a separate copy. Keep a rollback copy of the old application and leave the source intact.
2. Create a dedicated empty SQL Server target with both reviewed SQL scripts above. Rehearse the transfer offline with a reviewed one-time importer and a read-only SQLite source. No importer runs in the server. Reject duplicates, orphaned jobs, invalid bounds or an occupied target. Do not mix a new demo database with an imported one.
3. Preserve `users.id`, generation and nullable hashed telegram/link values exactly. Copy the protected data only if the destination can decrypt it under the same purposes and key ring. Otherwise run a controlled re-protection step under authorized identities with access to both key sets. Decrypt and verify the payload ID and generation in memory and protect it for the destination. Never log plaintext, tokens or keys. Without the original keys, recover them first or plan fresh sign-ins and explicitly address inaccessible history.
4. Copy jobs after users. Preserve owner, workout, due including nulls and attempts. Assign each imported job a fresh unique nonempty revision GUID. Copy all budget months and counts, including reservations for failed requests. Commit the target import transaction only after checking counts, relationships, budget totals and sample decrypts. Keep ingestion disabled during these checks.
5. Test cross-user isolation, cookie invalidation, a duplicate event, retry processing, token rotation, deletion and shared-key access from the destination host. Switch a single writer first, then resume intake. Keep only one authoritative database. If new writes or token rotations occurred, reconcile them before reverting. Restoring a stale backup can replay messages or invalidate refresh tokens. Reapply erasures after recovery.

## Tests

The default suite uses EF Core SQLite in a fresh temporary file only for portable tests. For the real SQL Server path run the following on Windows with LocalDB installed.

```powershell
$env:GYMBERT_TEST_LOCALDB = '1'
try { dotnet test Server.Tests -c Release }
finally { Remove-Item Env:GYMBERT_TEST_LOCALDB }
```

This creates a fresh `GymbertTests_<guid>` LocalDB catalog per suite, applies the reviewed SSMS scripts and uses only synthetic data and ephemeral keys. It never uses your configured application database or drops any catalog. Test catalogs remain available for inspection.
