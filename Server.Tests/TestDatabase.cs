using System.Text.RegularExpressions;
using Gymbert.Data.DatabaseContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

public sealed class TestDatabase : IDbContextFactory<GymbertContext>, IDisposable
{
    readonly string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
    readonly string catalog = $"GymbertTests_{Guid.NewGuid():N}";
    readonly DbContextOptions<GymbertContext> options;
    public bool LocalDb { get; } = Environment.GetEnvironmentVariable("GYMBERT_TEST_LOCALDB") == "1";

    public TestDatabase()
    {
        // Never target an application connection string. Use a fresh, synthetic test database.
        var builder = new DbContextOptionsBuilder<GymbertContext>();
        options = LocalDb
            ? builder.UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={catalog};Integrated Security=true;Encrypt=true;TrustServerCertificate=true").Options
            : builder.UseSqlite($"Data Source={file};Foreign Keys=True;Pooling=False").Options;
        using var db = CreateDbContext();
        if (LocalDb)
        {
            // Create only a fresh test catalog, then apply the reviewed database-first SQL scripts.
            db.GetService<IRelationalDatabaseCreator>().Create();
            db.Database.OpenConnection();
            foreach (var script in new[] { "Gymbert-InitialSqlServer.sql", "Gymbert-ChatMessages.sql" })
            {
                var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DatabaseScripts", script))
                    .Replace("N'gymbert'", $"N'{catalog.ToLowerInvariant()}'");
                foreach (var batch in Regex.Split(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                    if (!string.IsNullOrWhiteSpace(batch)) db.Database.ExecuteSqlRaw(batch);
            }
            db.Database.CloseConnection();
        }
        else db.Database.EnsureCreated();
    }

    public GymbertContext CreateDbContext() => new(options);
    public void Dispose()
    {
        if (!LocalDb) File.Delete(file);
    }
}
