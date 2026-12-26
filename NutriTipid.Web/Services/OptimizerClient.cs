using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace NutriTipid.Web.Services;

/// <summary>The "Optimizer" section of appsettings.json. The key belongs in user secrets or an environment variable.</summary>
public class OptimizerOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "http://127.0.0.1:5001";
    /// <summary>Sent as X-Optimizer-Key, the same value as OPTIMIZER_KEY of the Flask service. Empty = none.</summary>
    public string? Key { get; set; }
    public double TimeoutSeconds { get; set; } = 8;
}

/// <summary>Remembers that the service did not answer, so the next pages do not wait for it again.</summary>
public class OptimizerState
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(30);
    private long _until;

    public bool Resting => DateTime.UtcNow.Ticks < Interlocked.Read(ref _until);

    public void Failed() => Interlocked.Exchange(ref _until, DateTime.UtcNow.Add(Pause).Ticks);

    public void Answered() => Interlocked.Exchange(ref _until, 0);
}

/// <summary>
/// Calls the Flask optimization service: POST /optimize (scipy.optimize.milp) and POST /rank (swap ranker). Every
/// method answers null when the service is off, slow or answers with an error. The caller then uses the C# planner.
/// </summary>
public class OptimizerClient
{
    private readonly HttpClient _http;
    private readonly OptimizerState _state;
    private readonly OptimizerOptions _options;
    private readonly ILogger<OptimizerClient> _logger;

    public OptimizerClient(HttpClient http, OptimizerState state, IOptions<OptimizerOptions> options, ILogger<OptimizerClient> logger)
    {
        _http = http;
        _state = state;
        _options = options.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _http.Timeout = TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 1, 60));
        if (!string.IsNullOrEmpty(_options.Key)) _http.DefaultRequestHeaders.Add("X-Optimizer-Key", _options.Key);
    }

    public bool Enabled => _options.Enabled;

    public Task<OptimizeResult?> OptimizeAsync(OptimizeRequest request) => PostAsync<OptimizeRequest, OptimizeResult>("optimize", request);

    public async Task<List<RankedDish>?> RankAsync(RankRequest request)
    {
        return (await PostAsync<RankRequest, RankResult>("rank", request))?.Items;
    }

    /// <summary>For the admin console: asks the service itself, also while it is resting.</summary>
    public async Task<bool> OnlineAsync()
    {
        if (!_options.Enabled) return false;
        try
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var answer = await _http.GetAsync("health", stop.Token);
            if (answer.IsSuccessStatusCode) _state.Answered();
            return answer.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<TOut?> PostAsync<TIn, TOut>(string path, TIn body) where TOut : class
    {
        if (!_options.Enabled || _state.Resting) return null;
        try
        {
            using var answer = await _http.PostAsJsonAsync(path, body);
            if (answer.IsSuccessStatusCode)
            {
                var result = await answer.Content.ReadFromJsonAsync<TOut>();
                _state.Answered();
                return result;
            }
            var text = await answer.Content.ReadAsStringAsync();
            _logger.LogWarning("The optimizer answered {Status} to {Path}: {Message}", (int)answer.StatusCode, path,
                text.Length > 300 ? text.Substring(0, 300) : text);
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            _state.Failed();
            _logger.LogWarning("The optimizer at {Url} did not answer ({Reason}). Using the C# planner for now.", _options.BaseUrl, e.Message);
            return null;
        }
    }
}

// ---------- POST /optimize ----------

public class OptimizeRequest
{
    public OptimizeRefs Refs { get; set; } = new();
    /// <summary>The breakfast from home.</summary>
    public OptimizeFood Base { get; set; } = new();
    public OptimizeFood? Rice { get; set; }
    public int MaxCups { get; set; }
    public List<OptimizeFood> Dishes { get; set; } = new();
    public List<OptimizeDay> Days { get; set; } = new();
}

public class OptimizeRefs
{
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Iron { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
    public double SodiumLimit { get; set; }
    public double IronWeight { get; set; }
}

/// <summary>A dish of the pool, or a meal that stays (rice included).</summary>
public class OptimizeFood
{
    public int? Id { get; set; }
    /// <summary>ulam (comes with rice), ricemeal or snack.</summary>
    public string? Kind { get; set; }
    /// <summary>liver or processed: limited per week.</summary>
    public string? Tag { get; set; }
    public double Recent { get; set; }
    public bool Packed { get; set; }
    public double Price { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Sodium { get; set; }
    public double Iron { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
}

public class OptimizeDay
{
    public bool Build { get; set; }
    public double Budget { get; set; }
    public bool HomeBreakfast { get; set; }
    public bool OneSnack { get; set; }
    public List<int> Unavailable { get; set; } = new();
    /// <summary>Five slots, null = to be filled.</summary>
    public OptimizeFood?[] Stay { get; set; } = new OptimizeFood?[5];
}

public class OptimizeResult
{
    public string Solver { get; set; } = string.Empty;
    /// <summary>settled = no pair of days could be improved any more, else time limit.</summary>
    public string Status { get; set; } = string.Empty;
    public int Ms { get; set; }
    public List<OptimizedDay> Days { get; set; } = new();
}

public class OptimizedDay
{
    public bool Built { get; set; }
    public double Fnri { get; set; }
    public List<OptimizedSlot> Slots { get; set; } = new();
}

/// <summary>One of: a meal that stays (its old slot), a dish with its cups of rice, or nothing fits.</summary>
public class OptimizedSlot
{
    public int? Stay { get; set; }
    public int? Id { get; set; }
    public int Cups { get; set; }
    public bool Packed { get; set; }
}

// ---------- POST /rank ----------

public class RankRequest
{
    public RankFood Current { get; set; } = new();
    /// <summary>What the student ate or swapped to lately.</summary>
    public List<RankFood> Liked { get; set; } = new();
    public List<RankFood> Candidates { get; set; } = new();
    public int Top { get; set; } = 5;
}

public class RankFood
{
    public int Id { get; set; }
    public int Cups { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double Sodium { get; set; }
    public double Iron { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
    public double Price { get; set; }
    /// <summary>The planner's score of the day with this dish in it.</summary>
    public double DayScore { get; set; }
    /// <summary>Energy from carbohydrate over the day with this dish in it, 0 to 1.</summary>
    public double CarbShare { get; set; }
}

public class RankResult
{
    public List<RankedDish> Items { get; set; } = new();
}

public record RankedDish(int Id, int Cups, double Score);
