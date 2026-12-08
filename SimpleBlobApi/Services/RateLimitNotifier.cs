using MessagingApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Services;

/// <summary>
/// Notifies the configured recipients (<c>Mailer:Recipients</c>) by email
/// when the rate limit is exceeded. Notifications are throttled, so that at
/// most one is sent in each <c>RateLimit:NotificationInterval</c> (default
/// 1 hour): otherwise, a client flooding the API would also flood the
/// recipients' mailboxes. Emails are sent in the background, without
/// delaying the rejected responses.
/// </summary>
public sealed class RateLimitNotifier
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<RateLimitNotifier> _logger;
    private readonly TimeSpan _interval;
    private long _lastTicks;

    /// <summary>
    /// Initializes a new instance of the <see cref="RateLimitNotifier"/> class.
    /// </summary>
    /// <param name="scopeFactory">The services scope factory.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="logger">The logger.</param>
    public RateLimitNotifier(IServiceScopeFactory scopeFactory,
        IConfiguration config, ILogger<RateLimitNotifier> logger)
    {
        _scopeFactory = scopeFactory
            ?? throw new ArgumentNullException(nameof(scopeFactory));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _interval = config.GetValue("RateLimit:NotificationInterval",
            TimeSpan.FromHours(1));
    }

    private bool TryAcquireSlot()
    {
        long now = DateTime.UtcNow.Ticks;
        long last = Interlocked.Read(ref _lastTicks);
        if (last > 0 && now - last < _interval.Ticks) return false;
        return Interlocked.CompareExchange(ref _lastTicks, now, last) == last;
    }

    /// <summary>
    /// Notifies that the rate limit was exceeded by the specified client.
    /// This returns immediately.
    /// </summary>
    /// <param name="partitionKey">The rate limit partition key (user name
    /// or IP address).</param>
    public void Notify(string partitionKey)
    {
        if (!_config.GetValue<bool>("Mailer:IsEnabled")) return;

        string[] recipients = _config.GetSection("Mailer:Recipients")
            .Get<string[]>()?
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .ToArray() ?? [];
        if (recipients.Length == 0 || !TryAcquireSlot()) return;

        _ = Task.Run(() => SendAsync(partitionKey, recipients));
    }

    private async Task SendAsync(string partitionKey, string[] recipients)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IMessageBuilderService builder = scope.ServiceProvider
                .GetRequiredService<IMessageBuilderService>();
            IMailerService mailer = scope.ServiceProvider
                .GetRequiredService<IMailerService>();

            Message? message = builder.BuildMessage("rate-limit-exceeded",
                new Dictionary<string, string>
                {
                    ["EventTime"] = DateTime.UtcNow.ToString("u",
                        CultureInfo.InvariantCulture),
                    ["Client"] = WebUtility.HtmlEncode(partitionKey)
                });
            if (message == null)
            {
                _logger.LogWarning("Unable to build rate limit notification " +
                    "message: template rate-limit-exceeded not found");
                return;
            }

            foreach (string recipient in recipients)
            {
                await mailer.SendEmailAsync(recipient, recipient, message);
                _logger.LogInformation("Rate limit notification sent to " +
                    "{Recipient}", recipient);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending rate limit notification");
        }
    }
}
