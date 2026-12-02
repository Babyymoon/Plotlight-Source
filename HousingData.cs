using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dalamud.Configuration;

namespace HousingBoard;

public enum BoardTheme { Dark, Light, Retrowave, Purple }

public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; }
    public bool Light { get; set; }
    public BoardTheme? Theme { get; set; }

    internal BoardTheme ActiveTheme => Theme ?? (Light ? BoardTheme.Light : BoardTheme.Dark);
    public bool Launcher { get; set; } = true;
    public float? LauncherX { get; set; }
    public float? LauncherY { get; set; }
    public bool Reminders { get; set; }
    public bool TwoDays { get; set; } = true;
    public bool OneDay { get; set; } = true;
    public bool Results { get; set; } = true;
    public List<Ticket> Tickets { get; set; } = new();
}

public sealed class Ticket
{
    public ulong Character { get; set; }
    public uint World { get; set; }
    public string WorldName { get; set; } = "";
    public int District { get; set; }
    public string DistrictName { get; set; } = "";
    public int Ward { get; set; }
    public int Plot { get; set; }
    public DateTimeOffset DrawAt { get; set; }
    public int Delivered { get; set; }
    public int? LotteryNumber { get; set; }

    internal DateTimeOffset ResultsEnd => DrawAt.AddDays(4);
    internal bool ResultsOpen(DateTimeOffset now) => now >= DrawAt && now < ResultsEnd;

    internal int? TotalEntries(World? world) => world?.Districts?
        .FirstOrDefault(district => district.Id == District)?.OpenPlots?
        .FirstOrDefault(plot => plot.WardNumber == Ward && plot.PlotNumber == Plot && plot.DrawAt == DrawAt)
        ?.LottoEntries;
}

internal sealed record World(uint Id, string Name, District[]? Districts);
internal sealed record District(int Id, string Name, Plot[]? OpenPlots);
internal sealed record Plot(int WardNumber, int PlotNumber, int Size, int Price,
    double LastUpdatedTime, int PurchaseSystem, int? LottoEntries, int? LottoPhase, long? LottoPhaseUntil)
{
    public bool Lottery => (PurchaseSystem & 1) != 0;
    public DateTimeOffset? PhaseEnds => LottoPhaseUntil is > 0 and <= 253402300799
        ? DateTimeOffset.FromUnixTimeSeconds(LottoPhaseUntil.Value) : null;

    public DateTimeOffset? DrawAt => LottoPhase switch
    {
        1 => PhaseEnds,
        2 => PhaseEnds?.AddDays(-4),
        _ => null
    };

    public int CurrentPhase(DateTimeOffset now)
    {
        if (!Lottery) return 4;
        if (PhaseEnds is not { } end) return 0;
        if (now < end) return LottoPhase ?? 0;
        return LottoPhase == 1 && now < end.AddDays(4) ? 2 : 0;
    }
}

internal sealed class Paissa : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };
    private readonly CancellationTokenSource lifetime = new();
    private readonly HttpClient http = new()
    {
        BaseAddress = new Uri("https://paissadb.zhu.codes/"),
        Timeout = TimeSpan.FromSeconds(15)
    };

    public Paissa() => http.DefaultRequestHeaders.UserAgent.ParseAdd("Plotlight/0.1.17");

    public async Task<World[]> WorldsAsync() =>
        await http.GetFromJsonAsync<World[]>("worlds", Json, lifetime.Token).ConfigureAwait(false)
        ?? throw new JsonException("Empty world list");

    public async Task<World> WorldAsync(uint id) =>
        await http.GetFromJsonAsync<World>($"worlds/{id}", Json, lifetime.Token).ConfigureAwait(false)
        ?? throw new JsonException("Empty plot list");

    public void Dispose()
    {
        lifetime.Cancel();
        http.Dispose();
        lifetime.Dispose();
    }
}

















