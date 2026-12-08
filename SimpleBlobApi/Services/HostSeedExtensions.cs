using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polly;
using System;
using System.Data.Common;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Services;

/// <summary>
/// Database initializer extension to <see cref="IHost"/>.
/// </summary>
public static class HostSeedExtensions
{
    /// <summary>
    /// Creates the databases if required, and seeds the stock user accounts.
    /// When the database service is not yet available (as it often happens
    /// when starting a Docker stack), the operation is retried after 10, 30
    /// and 60 seconds. An initial delay can also be set via the
    /// <c>SeedDelay</c> configuration value (seconds).
    /// </summary>
    /// <param name="host">The host.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The received host, to allow concatenation.</returns>
    /// <exception cref="ArgumentNullException">host</exception>
    public static async Task<IHost> SeedAsync(this IHost host,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(host);

        using IServiceScope scope = host.Services.CreateScope();
        IServiceProvider serviceProvider = scope.ServiceProvider;
        ILogger logger = serviceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(HostSeedExtensions));
        IConfiguration config =
            serviceProvider.GetRequiredService<IConfiguration>();

        int delay = config.GetValue<int>("SeedDelay");
        if (delay > 0)
        {
            logger.LogInformation("Waiting {Delay} seconds before seeding",
                delay);
            await Task.Delay(TimeSpan.FromSeconds(delay), cancel);
        }

        AppDatabaseInitializer initializer = new(serviceProvider);

        // retry when the database service is not yet available
        await Policy
            .Handle<DbException>()
            .Or<SocketException>()
            .Or<TimeoutException>()
            .WaitAndRetryAsync(
            [
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(60)
            ], (exception, timeSpan, attempt, _) =>
            {
                logger.LogWarning("Unable to initialize databases " +
                    "(attempt {Attempt}, retrying in {Delay}): {Message}",
                    attempt, timeSpan, exception.Message);
            })
            .ExecuteAsync(_ => initializer.SeedAsync(), cancel);

        logger.LogInformation("Databases ready");
        return host;
    }
}
