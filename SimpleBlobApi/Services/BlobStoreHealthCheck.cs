using Microsoft.Extensions.Diagnostics.HealthChecks;
using SimpleBlob.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlobApi.Services;

/// <summary>
/// Health check for the BLOB store: it is healthy when its database
/// is reachable.
/// </summary>
/// <param name="store">The store.</param>
public sealed class BlobStoreHealthCheck(ISimpleBlobStore store) : IHealthCheck
{
    private readonly ISimpleBlobStore _store = store
        ?? throw new ArgumentNullException(nameof(store));

    /// <summary>
    /// Runs the health check.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Result.</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return await _store.PingAsync(cancellationToken)
            ? HealthCheckResult.Healthy("BLOB store reachable")
            : new HealthCheckResult(context.Registration.FailureStatus,
                "BLOB store not reachable");
    }
}
