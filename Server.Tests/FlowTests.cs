using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Gymbert;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Gymbert.Data;
using Gymbert.Data.DatabaseContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Xunit;

public sealed class FlowTests : IClassFixture<TestDatabase>, IDisposable
{
    const string Subject = "87654321-1111-2222-3333-444444444444";
    const string Workout = "77777777-1111-2222-3333-444444444444";
    const string Secret = "test-client-secret";
    const string BotSecret = "a-test-secret-at-least-24-characters";
    readonly TestDatabase database;
    readonly WebApplicationFactory<Program> factory;
    readonly FakeProvider provider = new();

    public FlowTests(TestDatabase database)
    {
        this.database = database;
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(log => log.ClearProviders());
            builder.UseSetting("ConnectionStrings:Gymbert", "Server=unused;Database=Test");
            builder.UseSetting("Demo", "true");
            builder.UseSetting("Hevy:ClientId", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Hevy:ClientSecret", Secret);
            builder.UseSetting("Hevy:Callback", "https://localhost/api/auth/callback");
            builder.UseSetting("Telegram:BotName", "GymbertTestBot");
            builder.UseSetting("Telegram:Token", "dummy-token-for-tests");
            builder.UseSetting("Telegram:Secret", BotSecret);
            builder.UseSetting("AI:Key", "dummy-ai");
            builder.ConfigureAppConfiguration((_, settings) => settings.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:Key"] = "dummy-ai",
                ["AI:Model"] = "gpt-5.4-nano",
                ["AI:PricingModel"] = "gpt-5.4-nano",
                ["AI:InputUsdPerMillion"] = "0.20",
                ["AI:OutputUsdPerMillion"] = "1.25",
                ["AI:MonthlyUsd"] = "15",
                ["AI:HevyDataApproved"] = "true"
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IDbContextFactory<GymbertContext>>(database);
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddHttpClient("providers").ConfigurePrimaryHttpMessageHandler(() => provider);
            });
        });
    }
    HttpClient Client() => factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    static async Task<JsonElement> Session(HttpClient client)
    {
        var session = await client.GetFromJsonAsync<JsonElement>("/api/auth/session");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", session.GetProperty("csrfToken").GetString());
        return session;
    }
    static async Task<JsonElement> Post(HttpClient client, string action, object? body = null)
    {
        var response = await client.PostAsJsonAsync("/api/chat/" + action, body ?? new {});
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
    static async Task<string> Begin(HttpClient client)
    {
        await Session(client);
        var result = await client.PostAsync("/api/auth/login", null);
        var url = new Uri((await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!);
        Assert.Equal("https://hevy.com/oauth/authorize", url.GetLeftPart(UriPartial.Path));
        Assert.DoesNotContain("openid", url.Query);
        return QueryHelpers.ParseQuery(url.Query)["state"].ToString();
    }
    static async Task Login(HttpClient client)
    {
        var state = await Begin(client);
        var callback = await client.GetAsync("/api/auth/callback?code=code&state=" + state);
        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        var session = await Session(client);
        Assert.False(session.GetProperty("user").GetProperty("demo").GetBoolean());
        Assert.DoesNotContain("private", session.GetRawText());
        await Post(client, "finish");
    }

    [Fact]
    public async Task DemoIsPrivateRequiresCsrfAndErasesOnlyItsOwnData()
    {
        using var a = Client();
        using var b = Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/chat")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsync("/api/auth/demo", null)).StatusCode);
        foreach (var c in new[] { a, b })
        {
            await Session(c);
            (await c.PostAsync("/api/auth/demo", null)).EnsureSuccessStatusCode();
            await Session(c);
        }
        await Post(a, "fixture", new { index = 1 });
        await Post(a, "link");
        await Post(a, "pause", new { enabled = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/chat/fixture", new {index=0})).StatusCode);
        var answer = await Post(a, "reply", new { text = "compare please", channel = "telegram" });
        Assert.Contains("Enable personalized AI", answer.GetRawText());
        Assert.True(answer.GetProperty("linked").GetBoolean());
        Assert.DoesNotContain("compare please", await b.GetStringAsync("/api/chat"));
        using var db = database.CreateDbContext();
        Assert.All(db.Users.Select(u => u.Data), payload => Assert.DoesNotContain("compare please", payload));
        Assert.Equal(0, (await Post(a, "clear")).GetProperty("entries").GetArrayLength());
        (await a.PostAsJsonAsync("/api/chat/delete", new {})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/chat")).StatusCode);
        Assert.Contains("Push day", await b.GetStringAsync("/api/chat"));
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task ProductionNeverOffersDemoAndInvalidStateNeverExchanges()
    {
        using var production = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = production.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        Assert.False((await Session(client)).GetProperty("demoAvailable").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/auth/demo", null)).StatusCode);
        await Begin(client);
        var bad = await client.GetAsync("/api/auth/callback?state=wrong&code=x");
        Assert.Equal("/?authError=1", bad.Headers.Location?.OriginalString);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task SignedWorkoutRotatesTokensFetchesHistoryAndDeduplicatesAfterClear()
    {
        using var c = Client();
        await Login(c);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/chat/fixture", new {index=0})).StatusCode);
        using (var db = database.CreateDbContext())
            db.Budgets.ExecuteUpdate(set => set.SetProperty(b => b.Calls, 0));
        await Post(c, "ai", new { enabled = true });
        var raw = JsonSerializer.Serialize(new { type = "workout.created", userId = Subject, workoutId = Workout });
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(raw));
        c.DefaultRequestHeaders.Add("Hevy-Signature", "sha256=" + Convert.ToHexStringLower(signature));
        Task<HttpResponseMessage> Hook(string payload) => c.PostAsync("/api/hooks/hevy", new StringContent(payload, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Hook(raw + " ")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Hook(raw)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Hook(raw)).StatusCode);
        var store = factory.Services.GetRequiredService<IStore>();
        for (int i = 0; i < 100 && store.Next() != null; i++) await Task.Delay(50);
        var chat = await c.GetFromJsonAsync<JsonElement>("/api/chat");
        Assert.Equal(1, chat.GetProperty("entries").GetArrayLength());
        Assert.Contains("Weight PR", chat.GetRawText());
        Assert.DoesNotContain("private", chat.GetRawText());
        Assert.Equal(1, provider.Refreshes);
        Assert.Equal(1, provider.Fetches);
        Assert.Equal(1, provider.Ai);
        Assert.Contains("other gym", chat.GetRawText());
        Assert.Contains("90 kg", chat.GetRawText());
        Assert.Contains("Weight PR", provider.LastAiBody);
        Assert.Contains("90 kg", provider.LastAiBody);
        await Post(c, "clear");
        await Hook(raw);
        Assert.Null(store.Next());
    }

    [Fact]
    public async Task TelegramRequiresSecretUsesOneTimeLinkAndRepliesWhilePaused()
    {
        using var c = Client();
        await Login(c);
        var link = (await Post(c, "link")).GetProperty("url").GetString()!.Split('=')[1];
        Task<HttpResponseMessage> Send(long update, string text, long peer = 42, string type = "private") =>
            c.PostAsJsonAsync("/api/hooks/telegram", new { update_id = update, message = new { chat = new { id = peer, type }, from = new { id = peer }, text } });
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(1,"/start " + link)).StatusCode);
        c.DefaultRequestHeaders.Add("X-Telegram-Bot-Api-Secret-Token", BotSecret);
        await Send(1, "/start " + link, 42, "group");
        await Send(2, "/start " + link);
        await Send(3, "/start " + link, 44);
        await Post(c,"pause",new { enabled = true });
        await Send(4, "roast me");
        await Send(4, "roast me");
        Assert.Equal(2, provider.Telegrams);
        Assert.Contains("roast me", await c.GetStringAsync("/api/chat"));
        await Post(c, "unlink");
        await Send(5,"please ignore");
        Assert.DoesNotContain("please ignore", await c.GetStringAsync("/api/chat"));
    }

    [Fact]
    public async Task ModelRequiresOptInAndStopsAtDurableMonthlyLimit()
    {
        using var c = Client();
        await Login(c);
        await Post(c,"reply",new { text = "hello" });
        Assert.Equal(0, provider.Ai);
        await Post(c,"ai",new { enabled = true });
        var ai = await Post(c,"reply",new {text = "hello"});
        Assert.Contains("other gym", ai.GetRawText());
        Assert.Equal(1, provider.Ai);
        await Post(c,"ai",new { enabled = false });
        await Post(c,"reply",new {text = "private after withdrawal"});
        Assert.Equal(1, provider.Ai);
        await Post(c,"ai",new { enabled = true });
        using var db = database.CreateDbContext();
        var store = factory.Services.GetRequiredService<IStore>();
        Assert.True(store.Reserve(5));
        Assert.Equal(1, db.Budgets.ExecuteUpdate(set => set.SetProperty(b => b.Calls, 14999)));
        Assert.False(store.Reserve(5));
        Assert.False(store.Reserve(15, 2));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => store.Reserve(15))));
        Assert.Single(attempts, value => value);
        Assert.Equal(15000, db.Budgets.Single().Calls);
        Assert.False(store.Reserve(15));
        Assert.False(store.Reserve(21));
        Assert.False(store.Reserve(0));
        await Post(c,"reply",new {text = "hi"});
        Assert.Equal(1, provider.Ai);
    }

    [Fact]
    public async Task StreamingChatPersistsUserFirstAndReturnsVerifiedReply()
    {
        using var c = Client();
        await Login(c);
        using (var db = database.CreateDbContext())
            db.Budgets.ExecuteUpdate(set => set.SetProperty(b => b.Calls, 0));
        await Post(c, "ai", new { enabled = true });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat/reply-stream")
        {
            Content = JsonContent.Create(new { text = "stream my reply" })
        };
        using var response = await c.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        using var accepted = JsonDocument.Parse((await reader.ReadLineAsync())!);
        Assert.Equal("accepted", accepted.RootElement.GetProperty("type").GetString());
        Assert.Equal("stream my reply", accepted.RootElement.GetProperty("state").GetProperty("entries")[0].GetProperty("text").GetString());
        var reply = new StringBuilder();
        bool done = false;
        while (await reader.ReadLineAsync() is { } line)
        {
            using var packet = JsonDocument.Parse(line);
            if (packet.RootElement.GetProperty("type").GetString() == "delta") reply.Append(packet.RootElement.GetProperty("text").GetString());
            if (packet.RootElement.GetProperty("type").GetString() == "done") done = true;
        }
        Assert.True(done);
        Assert.Contains("other gym", reply.ToString());
        var saved = await c.GetFromJsonAsync<JsonElement>("/api/chat");
        Assert.Equal(2, saved.GetProperty("entries").GetArrayLength());
        Assert.Equal(reply.ToString(), saved.GetProperty("entries")[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task QueueRetriesIgnoreStaleWorkersAndCompletionIsAtomic()
    {
        var keys = new EphemeralDataProtectionProvider();
        var store = new EfStore(database, keys);
        var user = new Account { Id = Guid.NewGuid().ToString("N") };
        store.Schedule(user.Id, "before-registration");
        store.Create(user);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => store.Schedule(user.Id, "lift"))));
        using var db = database.CreateDbContext();
        Assert.Equal(1, db.Jobs.Count(j => j.Owner == user.Id));
        var original = Assert.IsType<QueuedWorkout>(store.Next());
        store.Retry(original);
        Assert.False(store.Current(original));
        Assert.Null(store.Next());
        user.Paused = true;
        user.Add(new("gymbert", "queued workout", DateTimeOffset.UtcNow));
        Assert.False(store.Complete(user, original));
        Assert.False(store.Get(user.Id)!.Paused);
        Assert.Empty(store.Get(user.Id)!.Entries);
        db.Jobs.Where(j => j.Owner == user.Id).ExecuteUpdate(set => set.SetProperty(j => j.Due, 1L));
        var retry = Assert.IsType<QueuedWorkout>(store.Next());
        Assert.Equal(1, retry.Attempts);
        Assert.True(store.Complete(user, retry));
        Assert.True(store.Get(user.Id)!.Paused);
        Assert.Equal("queued workout", Assert.Single(store.Get(user.Id)!.Entries).Text);
        Assert.False(store.Complete(user, retry));
        store.Schedule(user.Id, "lift");
        Assert.Null(store.Next());
        store.Delete(user.Id);
        Assert.False(db.Jobs.Any(j => j.Owner == user.Id));
        Assert.Throws<DbUpdateConcurrencyException>(() => store.Save(user));
        var replacement = new Account { Id = user.Id };
        store.Create(replacement);
        Assert.False(store.Valid(user.Id, user.Generation));
        Assert.Throws<DbUpdateConcurrencyException>(() => store.Save(user));
        Assert.False(store.Get(user.Id)!.Paused);
    }

    [Fact]
    public async Task OwnerLockSerializesWritesAndOnlyMatchingKeysCanRead()
    {
        var keys = new EphemeralDataProtectionProvider();
        var store = new EfStore(database, keys);
        var other = database.LocalDb ? new EfStore(database, keys) : store;
        var user = new Account { Id = Guid.NewGuid().ToString("N"), Tokens = new("private-access", "private-refresh", DateTimeOffset.UtcNow) };
        store.Create(user);
        Task Append(EfStore writer) => writer.Locked(user.Id, async () =>
        {
            var copy = writer.Get(user.Id)!;
            await Task.Yield();
            copy.Add(new("you", "private-chat", DateTimeOffset.UtcNow));
            writer.Save(copy);
        });
        await Task.WhenAll(Append(store), Append(other), Append(store), Append(other));
        Assert.Equal(4, other.Get(user.Id)!.Entries.Count);
        using var db = database.CreateDbContext();
        Assert.DoesNotContain("private-", db.Users.Single(u => u.Id == user.Id).Data);
        Assert.Throws<CryptographicException>(() => new EfStore(database, new EphemeralDataProtectionProvider()).Get(user.Id));
    }

    [Fact]
    public void ChatMessagesAreEncryptedIndependentRowsAndRetainedInOrder()
    {
        var keys = new EphemeralDataProtectionProvider();
        var store = new EfStore(database, keys);
        var user = new Account { Id = Guid.NewGuid().ToString("N") };
        user.Add(new("you", "first private message", DateTimeOffset.UnixEpoch));
        user.Add(new("gymbert", "second private message", DateTimeOffset.UnixEpoch, Fixtures.Run(0), "telegram"));
        store.Create(user);

        using var db = database.CreateDbContext();
        var original = db.ChatMessages.AsNoTracking().Where(m => m.Owner == user.Id).OrderBy(m => m.Sequence).ToArray();
        Assert.Equal(2, original.Length);
        var accountPayload = keys.CreateProtector("Gymbert.Private.v1", user.Id)
            .Unprotect(db.Users.AsNoTracking().Single(u => u.Id == user.Id).Data);
        using var accountJson = JsonDocument.Parse(accountPayload);
        Assert.False(accountJson.RootElement.TryGetProperty("Entries", out _));
        Assert.All(original, row => Assert.DoesNotContain("private message", row.Data));
        var second = store.Get(user.Id)!.Entries[1];
        Assert.Equal("second private message", second.Text);
        Assert.Equal("telegram", second.Channel);
        Assert.Equal("Weight PR", second.Card!.Exercises[0].Record);
        Assert.Throws<CryptographicException>(() => keys.CreateProtector("Gymbert.ChatMessage.v1",
            user.Id, user.Generation, original[0].Id.ToString("N")).Unprotect(original[1].Data));

        user = store.Get(user.Id)!;
        user.Add(new("you", "third private message", DateTimeOffset.UnixEpoch));
        store.Save(user);
        Assert.Equal(original[1].Data, db.ChatMessages.AsNoTracking().Single(m => m.Id == original[1].Id).Data);
        Assert.Equal(new[] { "first private message", "second private message", "third private message" },
            store.Get(user.Id)!.Entries.Select(e => e.Text));

        for (var i = 0; i < 150; i++)
            user.Add(new("you", $"retained {i}", DateTimeOffset.UnixEpoch));
        store.Save(user);
        Assert.Equal(150, db.ChatMessages.Count(m => m.Owner == user.Id));
        Assert.Equal("retained 0", store.Get(user.Id)!.Entries[0].Text);
        Assert.Equal("retained 149", store.Get(user.Id)!.Entries[^1].Text);

        user.Entries.Clear();
        store.Save(user);
        Assert.Empty(store.Get(user.Id)!.Entries);
        Assert.False(db.ChatMessages.Any(m => m.Owner == user.Id));
        user.Add(new("you", "after clearing", DateTimeOffset.UtcNow));
        store.Save(user);
        store.Delete(user.Id);
        Assert.False(db.ChatMessages.Any(m => m.Owner == user.Id));
    }

    [Fact]
    public void LegacyEncryptedHistoryMovesToSeparateRowsOnFirstSave()
    {
        var keys = new EphemeralDataProtectionProvider();
        var store = new EfStore(database, keys);
        var old = new Account { Id = Guid.NewGuid().ToString("N") };
        old.Add(new("you", "legacy message", DateTimeOffset.UnixEpoch));
        old.Add(new("gymbert", "legacy card", DateTimeOffset.UnixEpoch, Fixtures.Run(1)));
        using var db = database.CreateDbContext();
        db.Users.Add(new Gymbert.Models.GymbertDB.User
        {
            Id = old.Id,
            Generation = old.Generation,
            Data = keys.CreateProtector("Gymbert.Private.v1", old.Id).Protect(JsonSerializer.Serialize(old))
        });
        db.SaveChanges();

        Assert.False(db.ChatMessages.Any(m => m.Owner == old.Id));
        var account = store.Get(old.Id)!;
        Assert.Equal("legacy message", account.Entries[0].Text);
        Assert.Equal("Volume PR", account.Entries[1].Card!.Exercises[0].Record);
        account.Paused = true;
        store.Save(account);
        Assert.Equal(2, db.ChatMessages.Count(m => m.Owner == old.Id));
        var migrated = store.Get(old.Id)!;
        Assert.True(migrated.Paused);
        Assert.Equal(new[] { "legacy message", "legacy card" }, migrated.Entries.Select(e => e.Text));
        var accountPayload = keys.CreateProtector("Gymbert.Private.v1", old.Id)
            .Unprotect(db.Users.AsNoTracking().Single(u => u.Id == old.Id).Data);
        using var accountJson = JsonDocument.Parse(accountPayload);
        Assert.False(accountJson.RootElement.TryGetProperty("Entries", out _));
        store.Save(migrated);
        Assert.Equal(2, db.ChatMessages.Count(m => m.Owner == old.Id));
    }

    [Fact]
    public void OptionalLookupIndexesAreUniqueWhenPopulated()
    {
        var store = new EfStore(database, new EphemeralDataProtectionProvider());
        Account New() => new() { Id = Guid.NewGuid().ToString("N") };
        var a = New();
        var b = New();
        store.Create(a);
        store.Create(b);
        a.Telegram = 9911;
        a.Link = Identifiers.Hash("one-use");
        store.Save(a);
        Assert.Equal(a.Id, store.FindTelegram(9911));
        Assert.Equal(a.Id, store.FindTelegram(0, "one-use"));
        b.Telegram = 9911;
        Assert.ThrowsAny<System.Data.Common.DbException>(() => store.Save(b));
        b.Telegram = null;
        b.Link = a.Link;
        Assert.ThrowsAny<System.Data.Common.DbException>(() => store.Save(b));
        Assert.Null(store.Get(b.Id)!.Link);
    }

    sealed class FakeProvider : HttpMessageHandler
    {
        public int Calls, Refreshes, Fetches, Telegrams, Ai;
        public string LastAiBody = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Calls++;
            var uri = req.RequestUri!;
            object result;
            if (uri.Host == "hevy.com" && uri.AbsolutePath == "/api/token")
            {
                var form = await req.Content!.ReadAsStringAsync(ct);
                var refresh = form.Contains("grant_type=refresh_token");
                if (refresh) { Refreshes++; Assert.Contains("refresh_token=private-refresh", form); }
                result = new { access_token = refresh ? "private-new" : "private-old", refresh_token = refresh ? "rotated" : "private-refresh", user_id = Subject, expires_in = refresh ? 3600 : 30 };
            }
            else if (uri.Host == "api.hevyapp.com")
            {
                Assert.Equal("Bearer private-new", req.Headers.Authorization?.ToString());
                if (uri.AbsolutePath == "/v1/workouts/" + Workout)
                {
                    Fetches++;
                    result = new { id = Workout, title = "Chest", start_time = "2026-10-12T11:00:00Z", exercises = new[] {
                        new { title = "Bench", exercise_template_id = "B", sets = new[] {new {weight_kg=90, reps=4, type="normal"}} } } };
                }
                else
                {
                    Assert.Equal("/v1/exercise_history/B", uri.AbsolutePath);
                    result = new { exercise_history = new [] { new { workout_id = "before", workout_start_time = "2026-10-02T10:00:00Z", weight_kg=80, reps=4, set_type="normal" } } };
                }
            }
            else if (uri.Host == "api.telegram.org") { Telegrams++; result = new {ok=true}; }
            else if (uri.Host == "api.openai.com")
            {
                Ai++;
                var body = await req.Content!.ReadAsStringAsync(ct);
                LastAiBody = body;
                Assert.DoesNotContain("private-refresh", body);
                Assert.DoesNotContain("private-new", body);
                Assert.DoesNotContain(Subject, body);
                var content = JsonSerializer.Serialize(new { reply = "I was at the other gym. Allegedly.", factIndexes = Array.Empty<int>() });
                if (JsonDocument.Parse(body).RootElement.GetProperty("stream").GetBoolean())
                {
                    var first = JsonSerializer.Serialize(new { choices = new[] { new { delta = new { content = content[..(content.Length / 2)] } } } });
                    var second = JsonSerializer.Serialize(new { choices = new[] { new { delta = new { content = content[(content.Length / 2)..] }, finish_reason = "stop" } } });
                    return new(HttpStatusCode.OK) { Content = new StringContent($"data: {first}\n\ndata: {second}\n\ndata: [DONE]\n\n", Encoding.UTF8, "text/event-stream") };
                }
                result = new { choices = new[] { new { finish_reason = "stop", message = new { content } } } };
            }
            else throw new InvalidOperationException();
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(result) };
        }
    }
    public void Dispose()
    {
        factory.Dispose();
    }
}




