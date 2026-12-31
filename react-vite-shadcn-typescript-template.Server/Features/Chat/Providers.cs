using System.Net.Http.Headers;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace Gymbert;

public sealed class Providers(IConfiguration config, IWebHostEnvironment environment)
{
    public string? ClientId => config["Hevy:ClientId"];
    public string? Secret => config["Hevy:ClientSecret"];
    public string? Callback => config["Hevy:Callback"];
    public bool Hevy => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(Secret)
        && Uri.TryCreate(Callback, UriKind.Absolute, out var url) && url.Scheme == "https" && url.AbsolutePath == "/api/auth/callback";
    public string? Bot => config["Telegram:BotName"];
    public string? BotKey => config["Telegram:Token"];
    public string? Hook => config["Telegram:Secret"];
    public bool Telegram => Hevy && BotKey?.Length > 10 && Bot?.Length > 0 && Hook?.Length >= 24;
    public string? ModelKey => config["AI:Key"];
    public string? Model => config["AI:Model"];
    public int Cap => config.GetValue("AI:MonthlyUsd", 15);
    public bool Ai => !string.IsNullOrWhiteSpace(ModelKey) && !string.IsNullOrWhiteSpace(Model) && Cap is >= 1 and <= 20 && ReservationMilliUsd(1, 1).HasValue;
    public bool CanGenerate(bool demo) => Ai && (demo || (Hevy && config.GetValue<bool>("AI:HevyDataApproved")));
    public int? ReservationMilliUsd(int inputTokens, int outputTokens)
    {
        if (string.IsNullOrWhiteSpace(Model) || Model != config["AI:PricingModel"]) return null;
        var input = config.GetValue<decimal>("AI:InputUsdPerMillion");
        var output = config.GetValue<decimal>("AI:OutputUsdPerMillion");
        if (input <= 0 || output <= 0 || input > 1000 || output > 1000) return null;
        return Math.Max(1, (int)Math.Ceiling((inputTokens * input + outputTokens * output) * 1.2m / 1000m));
    }
    public bool Local(HttpContext ctx) => environment.IsDevelopment() && config.GetValue<bool>("Demo") &&
        ctx.Request.Host.Host == "localhost" && (ctx.Connection.RemoteIpAddress == null ||
        System.Net.IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress));
    public string Owner(string userId) => Identifiers.Hash(ClientId + ":" + (Guid.TryParse(userId, out var id) ? id.ToString() : userId));
    public static bool Matches(string? received, string expected) => received != null &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(expected));
}

public sealed class HevyApi(Providers config, IHttpClientFactory factory, IStore store)
{
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn, string? UserId);
    record RawSet(decimal? WeightKg, int? Reps, string Type);
    record Exercise(string ExerciseTemplateId, string Title, RawSet[] Sets);
    record Session(string Id, string Title, DateTimeOffset StartTime, Exercise[] Exercises);
    record HistoryRow(string WorkoutId, DateTimeOffset WorkoutStartTime, string SetType, decimal? WeightKg, int? Reps);
    record History(HistoryRow[] ExerciseHistory);

    public async Task<(Tokens Tokens, string? UserId)> Exchange(string value, bool refresh = false)
    {
        using var client = factory.CreateClient("providers");
        using var form = new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["grant_type"] = refresh ? "refresh_token" : "authorization_code",
            [refresh ? "refresh_token" : "code"] = value,
            ["client_id"] = config.ClientId!, ["client_secret"] = config.Secret!
        });
        using var response = await client.PostAsync("https://hevy.com/api/token", form);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(Json);
        if (string.IsNullOrWhiteSpace(token?.AccessToken) || string.IsNullOrWhiteSpace(token.RefreshToken)
            || token.ExpiresIn <= 0 || (!refresh && string.IsNullOrWhiteSpace(token.UserId))) throw new InvalidDataException();
        return (new(token.AccessToken, token.RefreshToken, DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn)), token.UserId);
    }

    public async Task<Card> Fetch(Account account, string id)
    {
        var tokens = account.Tokens!;
        if (tokens.Expires <= DateTimeOffset.UtcNow.AddMinutes(2))
        {
            account.Tokens = tokens = (await Exchange(tokens.Refresh, true)).Tokens;
            store.Save(account); // Persist the rotated single-use refresh token before any further calls.
        }
        using var client = factory.CreateClient("providers");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Access);
        const string api = "https://api.hevyapp.com/v1/";
        var session = await client.GetFromJsonAsync<Session>(api + "workouts/" + Uri.EscapeDataString(id), Json);
        if (session?.Id != id || session.StartTime == default) throw new InvalidDataException();
        var lifts = session.Exercises.Where(e => !string.IsNullOrWhiteSpace(e.ExerciseTemplateId))
            .Select(e => new Lift(e.ExerciseTemplateId, e.Title, e.Sets.Select(s => new Set(s.WeightKg, s.Reps, s.Type)).ToArray())).ToArray();
        List<Workout> history = [];
        foreach (var lift in lifts.DistinctBy(l => l.Template))
        {
            if (!lift.Sets.Any(s => s.Reps > 0)) continue;
            var result = await client.GetFromJsonAsync<History>(api + "exercise_history/" + Uri.EscapeDataString(lift.Template), Json);
            foreach (var group in result!.ExerciseHistory.GroupBy(row => row.WorkoutId))
            {
                history.Add(new(group.Key, "", group.First().WorkoutStartTime,
                    [new(lift.Template, lift.Name, group.Select(s => new Set(s.WeightKg, s.Reps, s.SetType)).ToArray())]));
            }
        }
        return Analysis.Compare(new(id, session.Title, session.StartTime, lifts), history);
    }
}

