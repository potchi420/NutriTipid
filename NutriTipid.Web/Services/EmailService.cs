using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace NutriTipid.Web.Services;

/// <summary>
/// The "Email" section of the settings. User and Password belong in user secrets (locally) or environment variables
/// (online), never in appsettings.json. With Gmail the password is an app password, not the account's own.
/// </summary>
public class EmailOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }
    /// <summary>Sender address, the user name when empty.</summary>
    public string? From { get; set; }
    public string FromName { get; set; } = "NutriTipid";

    public string? Sender => string.IsNullOrWhiteSpace(From) ? User : From;

    public bool Configured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(Sender);
}

public record EmailMessage(string To, string Subject, string Text);

/// <summary>
/// Emails wait here and are sent in the background, so a page answers equally fast whether an address has an account
/// or not. The texts can hold a password key, so they are never logged.
/// </summary>
public class EmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(200);

    public bool Add(EmailMessage message) => _channel.Writer.TryWrite(message);

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken stop) => _channel.Reader.ReadAllAsync(stop);
}

public class EmailWorker : BackgroundService
{
    private readonly EmailQueue _queue;
    private readonly EmailOptions _options;
    private readonly ILogger<EmailWorker> _logger;

    public EmailWorker(EmailQueue queue, IOptions<EmailOptions> options, ILogger<EmailWorker> logger)
    {
        _queue = queue;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    await SendAsync(message, stoppingToken);
                    break;
                }
                catch (Exception e) when (e is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError("An email could not be sent (try {Attempt}): {Reason}", attempt, e.InnerException?.Message ?? e.Message);
                    if (attempt == 1) await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
        }
    }

    private async Task SendAsync(EmailMessage message, CancellationToken stop)
    {
        using var client = new SmtpClient(_options.Host, _options.Port) { EnableSsl = _options.UseSsl };
        if (!string.IsNullOrEmpty(_options.User)) client.Credentials = new NetworkCredential(_options.User, _options.Password);
        using var mail = new MailMessage(new MailAddress(_options.Sender!, _options.FromName), new MailAddress(message.To))
        {
            Subject = message.Subject,
            Body = message.Text,
        };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        await client.SendMailAsync(mail, limit.Token);
    }
}

/// <summary>
/// Limits on asking for a password key: one a minute and five an hour per address, two hundred an hour per visitor (a campus
/// network can share one address). Counts
/// addresses without an account the same way, so the limit tells nothing about who has one.
/// </summary>
public class KeyThrottle
{
    public const string TooSoon = "Wait a minute before asking for another key.";
    public const string TooMany = "Too many keys were asked for. Try again in an hour.";

    private readonly object _lock = new();
    private readonly Dictionary<string, List<DateTime>> _asked = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Null when the key may be sent (and counts it), else the message to show.</summary>
    public string? Refuse(string email, string? visitor, DateTime now)
    {
        lock (_lock)
        {
            foreach (var key in _asked.Keys.ToList())
            {
                _asked[key].RemoveAll(t => now - t >= TimeSpan.FromHours(1));
                if (_asked[key].Count == 0) _asked.Remove(key);
            }
            var mine = Get("mail:" + email.Trim());
            var from = Get("ip:" + (visitor ?? "unknown"));
            if (mine.Count > 0 && now - mine[^1] < TimeSpan.FromMinutes(1)) return TooSoon;
            if (mine.Count >= 5 || from.Count >= 200) return TooMany;
            mine.Add(now);
            from.Add(now);
            return null;
        }
    }

    private List<DateTime> Get(string key)
    {
        if (!_asked.TryGetValue(key, out var list)) _asked[key] = list = new List<DateTime>();
        return list;
    }
}
