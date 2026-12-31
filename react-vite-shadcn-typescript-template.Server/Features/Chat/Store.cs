using System.Security.Cryptography;
using System.Text;

namespace Gymbert;

public record Entry(string Role, string Text, DateTimeOffset At, Card? Card = null, string Channel = "web")
{
    // Internal identity keeps retained messages stable across account saves.
    internal Guid StorageId { get; init; } = Guid.NewGuid();
}
public record Tokens(string Access, string Refresh, DateTimeOffset Expires);
public sealed class Account
{
    public required string Id { get; init; }
    public string Generation { get; init; } = Guid.NewGuid().ToString("N");
    public bool Demo => Id.StartsWith("demo:");
    public Tokens? Tokens { get; set; }
    public bool Ready { get; set; }
    public bool Paused { get; set; }
    public bool AiConversationConsent { get; set; }
    public long? Telegram { get; set; }
    public string? Link { get; set; }
    public DateTimeOffset LinkUntil { get; set; }
    public List<long> Updates { get; init; } = [];
    public List<Entry> Entries { get; init; } = [];
    public string? Warning { get; set; }
    public void Add(Entry entry)
    {
        Entries.Add(entry);
        if (Entries.Count > 150) Entries.RemoveAt(0);
    }
}

public record QueuedWorkout(string Owner, string Workout, int Attempts, Guid Revision);

public interface IStore
{
    Task Locked(string id, Func<Task> action);
    Account? Get(string id);
    bool Valid(string id, string? generation);
    string? FindTelegram(long chat, string? link = null);
    void Create(Account account);
    void Save(Account account);
    void Delete(string id);
    bool Reserve(int cap, int costMilliUsd = 1);
    void Schedule(string id, string workout);
    QueuedWorkout? Next();
    bool Current(QueuedWorkout job);
    void Retry(QueuedWorkout job);
    bool Complete(Account account, QueuedWorkout job);
}

public static class Identifiers
{
    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

