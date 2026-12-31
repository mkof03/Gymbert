using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Gymbert.Data.DatabaseContext;
using DbJob = Gymbert.Models.GymbertDB.Job;
using DbUser = Gymbert.Models.GymbertDB.User;
using DbMessage = Gymbert.Models.GymbertDB.ChatMessage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Data;

public sealed class EfStore(IDbContextFactory<GymbertContext> factory, IDataProtectionProvider keys) : IStore
{
    readonly IDataProtector protector = keys.CreateProtector("Gymbert.Private.v1");
    readonly IDataProtector messageProtector = keys.CreateProtector("Gymbert.ChatMessage.v1");
    static readonly JsonSerializerOptions accountWriteOptions = new()
    {
        // Old account blobs can still be deserialized with their embedded entries.
        // New blobs contain account settings only; message rows are written separately.
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                info =>
                {
                    if (info.Type == typeof(Account))
                        info.Properties.Single(p => p.Name == nameof(Account.Entries)).ShouldSerialize = (_, _) => false;
                }
            }
        }
    };
    readonly SemaphoreSlim[] gates = Enumerable.Range(0, 32).Select(_ => new SemaphoreSlim(1)).ToArray();
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public async Task Locked(string id, Func<Task> action)
    {
        // Limit lock sessions per process. Serialize the same owner across server processes too.
        // Session ownership lets us persist a rotated refresh token before the next network call.
        var gate = gates[(uint)id.GetHashCode() % gates.Length];
        await gate.WaitAsync();
        try
        {
            await using var db = await factory.CreateDbContextAsync();
            if (!db.Database.IsSqlServer()) { await action(); return; }
            var resource = "Gymbert:account:" + id;
            await db.Database.OpenConnectionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive',
                    @LockOwner='Session', @LockTimeout=20000;
                IF @result < 0 THROW 51000, 'Account temporarily busy.', 1;
                """);
            try { await action(); }
            finally
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC sys.sp_releaseapplock @Resource={resource}, @LockOwner='Session'");
            }
        }
        finally { gate.Release(); }
    }

    public Account? Get(string id)
    {
        using var db = factory.CreateDbContext();
        // SQL Server must keep the account and its message rows consistent during a concurrent save.
        using var transaction = db.Database.IsSqlServer() ? db.Database.BeginTransaction(IsolationLevel.RepeatableRead) : null;
        var row = db.Users.AsNoTracking().Include(u => u.ChatMessages).AsSingleQuery().SingleOrDefault(u => u.Id == id);
        transaction?.Commit();
        if (row == null) return null;
        var account = JsonSerializer.Deserialize<Account>(protector.CreateProtector(id).Unprotect(row.Data));
        if (account == null || account.Id != id || account.Generation != row.Generation)
            throw new InvalidDataException("Account identity mismatch.");
        if (row.ChatMessages.Count != 0)
        {
            if (account.Entries.Count != 0) throw new InvalidDataException("Conflicting embedded and separate chat history.");
            foreach (var message in row.ChatMessages.OrderBy(m => m.Sequence))
                account.Entries.Add(UnprotectMessage(account, message));
        }
        return account;
    }

    public bool Valid(string id, string? generation)
    {
        using var db = factory.CreateDbContext();
        return generation != null && db.Users.Any(u => u.Id == id && u.Generation == generation);
    }

    public string? FindTelegram(long chat, string? link = null)
    {
        using var db = factory.CreateDbContext();
        var hash = Identifiers.Hash(link ?? chat.ToString(CultureInfo.InvariantCulture));
        var matches = link == null ? db.Users.Where(u => u.Telegram == hash) : db.Users.Where(u => u.Link == hash);
        return matches.Select(u => u.Id).SingleOrDefault();
    }

    DbUser Protect(Account account) => new()
    {
        Id = account.Id,
        Generation = account.Generation,
        Telegram = account.Telegram is > 0 ? Identifiers.Hash(account.Telegram.Value.ToString(CultureInfo.InvariantCulture)) : null,
        Link = account.Link,
        Data = protector.CreateProtector(account.Id).Protect(JsonSerializer.Serialize(account, accountWriteOptions))
    };

    IDataProtector ForMessage(Account account, Guid messageId) =>
        messageProtector.CreateProtector(account.Id, account.Generation, messageId.ToString("N"));

    DbMessage ProtectMessage(Account account, Entry entry, long sequence) => new()
    {
        Id = entry.StorageId,
        Owner = account.Id,
        Sequence = sequence,
        Data = ForMessage(account, entry.StorageId).Protect(JsonSerializer.Serialize(entry))
    };

    Entry UnprotectMessage(Account account, DbMessage row)
    {
        var entry = JsonSerializer.Deserialize<Entry>(ForMessage(account, row.Id).Unprotect(row.Data));
        return entry == null ? throw new InvalidDataException("Invalid chat message.") : entry with { StorageId = row.Id };
    }

    public void Create(Account account)
    {
        using var db = factory.CreateDbContext();
        var row = Protect(account);
        for (var index = 0; index < account.Entries.Count; index++)
            row.ChatMessages.Add(ProtectMessage(account, account.Entries[index], index));
        db.Users.Add(row);
        db.SaveChanges();
    }

    void Update(GymbertContext db, Account account)
    {
        // Never reinsert a deleted account or overwrite a new generation with a stale session.
        var row = Protect(account);
        var changes = db.Users.Where(u => u.Id == row.Id && u.Generation == row.Generation)
            .ExecuteUpdate(set => set.SetProperty(u => u.Data, row.Data)
                .SetProperty(u => u.Telegram, row.Telegram).SetProperty(u => u.Link, row.Link));
        if (changes != 1) throw new DbUpdateConcurrencyException("Account changed or deleted.");
        SaveMessages(db, account);
    }

    void SaveMessages(GymbertContext db, Account account)
    {
        // Account updates own the database transaction and lock the owner row first.
        // Entries are append-only in the chat feature; retain their identities and ordering.
        var existing = db.ChatMessages.AsNoTracking().Where(m => m.Owner == account.Id)
            .Select(m => new { m.Id, m.Sequence }).OrderBy(m => m.Sequence).ToList();
        var desiredIds = account.Entries.Select(e => e.StorageId).ToHashSet();
        var existingIds = existing.Select(m => m.Id).ToHashSet();
        var removedIds = existingIds.Except(desiredIds).ToArray();
        if (removedIds.Length != 0)
            db.ChatMessages.Where(m => m.Owner == account.Id && removedIds.Contains(m.Id)).ExecuteDelete();

        var next = existing.Count == 0 ? 0 : existing[^1].Sequence + 1;
        foreach (var entry in account.Entries)
            if (!existingIds.Contains(entry.StorageId))
                db.ChatMessages.Add(ProtectMessage(account, entry, next++));
        db.SaveChanges();
    }

    public void Save(Account account)
    {
        using var db = factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction();
        Update(db, account);
        transaction.Commit();
    }

    public void Delete(string id)
    {
        using var db = factory.CreateDbContext();
        db.Users.Where(u => u.Id == id).ExecuteDelete();
    }

    public bool Reserve(int cap, int costMilliUsd = 1)
    {
        if (cap is < 1 or > 20 || costMilliUsd < 1 || costMilliUsd > cap * 1000) return false;
        var month = DateTime.UtcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        using var db = factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        // Lock the monthly key range, including the first reservation of a new month.
        var budgets = db.Database.IsSqlServer()
            ? db.Budgets.FromSqlRaw("SELECT * FROM [Budget] WITH (UPDLOCK)") : db.Budgets.AsQueryable();
        var current = budgets.SingleOrDefault(b => b.Month == month);
        if (current == null) db.Budgets.Add(new() { Month = month, Calls = costMilliUsd });
        else if (current.Calls > cap * 1000 - costMilliUsd) return false;
        else current.Calls += costMilliUsd;
        db.SaveChanges();
        transaction.Commit();
        return true;
    }

    public void Schedule(string id, string workout)
    {
        using var db = factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        if (!db.Users.Any(u => u.Id == id)) return;
        var jobs = db.Database.IsSqlServer()
            ? db.Jobs.FromSqlRaw("SELECT * FROM [Jobs] WITH (UPDLOCK)") : db.Jobs.AsQueryable();
        if (jobs.Any(j => j.Owner == id && j.Workout == workout)) return;
        db.Jobs.Add(new() { Owner = id, Workout = workout, Due = Now, Revision = Guid.NewGuid() });
        db.SaveChanges();
        transaction.Commit();
    }

    public QueuedWorkout? Next()
    {
        using var db = factory.CreateDbContext();
        var now = Now;
        return db.Jobs.Where(j => j.Due <= now).OrderBy(j => j.Due).ThenBy(j => j.Owner).ThenBy(j => j.Workout)
            .Select(j => new QueuedWorkout(j.Owner, j.Workout, j.Attempts, j.Revision)).FirstOrDefault();
    }

    static IQueryable<DbJob> Pending(GymbertContext db, QueuedWorkout job) =>
        db.Jobs.Where(j => j.Owner == job.Owner && j.Workout == job.Workout && j.Revision == job.Revision && j.Due != null);

    public bool Current(QueuedWorkout job)
    {
        using var db = factory.CreateDbContext();
        return Pending(db, job).Any();
    }

    public void Retry(QueuedWorkout job)
    {
        using var db = factory.CreateDbContext();
        var due = Now + 30 * (1 << job.Attempts);
        var revision = Guid.NewGuid();
        Pending(db, job).ExecuteUpdate(set => set.SetProperty(j => j.Due, due)
            .SetProperty(j => j.Attempts, j => j.Attempts + 1).SetProperty(j => j.Revision, revision));
    }

    public bool Complete(Account account, QueuedWorkout job)
    {
        if (account.Id != job.Owner) throw new ArgumentException("Wrong job owner.", nameof(account));
        using var db = factory.CreateDbContext();
        using var transaction = db.Database.BeginTransaction();
        Update(db, account);
        if (Pending(db, job).ExecuteUpdate(set => set.SetProperty(j => j.Due, (long?)null)) != 1) return false;
        transaction.Commit();
        return true;
    }
}

