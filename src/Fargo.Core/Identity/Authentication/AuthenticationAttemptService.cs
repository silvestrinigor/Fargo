namespace Fargo.Core.Identity.Authentication;

/// <summary>
/// Rate limits authentication. Failures are counted since the last success and an attempt is
/// refused until the longest applicable lock expires, measured from the last failure:
/// 5 failures for the same IP and identifier lock for 5 minutes, 20 failures from one IP lock for
/// 1 minute, and 5 failures for one identifier lock for 15 minutes.
/// </summary>
public sealed class AuthenticationAttemptService(
    IAuthenticationAttemptRepository attemptRepository,
    TimeProvider timeProvider) : IAuthenticationAttemptService
{
    public async Task<AuthenticationAttemptAllowResults> IsAllowedAsync(string identifier, string ipAddress, CancellationToken cancellationToken)
    {
        var lastSuccessAuth = await attemptRepository.GetLastSuccessAuthenticationAttemptAsync(ipAddress, identifier, cancellationToken);

        var attemptCount = await attemptRepository.GetAuthenticationAttemptFailCountAsync(ipAddress, identifier, lastSuccessAuth?.OccurredAt ?? null, cancellationToken);

        var lastFailAuth = await attemptRepository.GetLastFailAuthenticationAttemptAsync(ipAddress, identifier, cancellationToken);

        var now = timeProvider.GetUtcNow();

        var retryAfter = TimeSpan.Zero;

        if (attemptCount.IpAddressAndUserIdentifierAttemptCount >= 5 &&
            lastFailAuth?.OccurredAt >= now - TimeSpan.FromMinutes(5))
        {
            var remaining = TimeSpan.FromMinutes(5) - (now - lastFailAuth.OccurredAt);
            retryAfter = Max(retryAfter, remaining);
        }

        if (attemptCount.IpAddressAttemptCount >= 20 &&
            lastFailAuth?.OccurredAt >= now - TimeSpan.FromMinutes(1))
        {
            var remaining = TimeSpan.FromMinutes(1) - (now - lastFailAuth.OccurredAt);
            retryAfter = Max(retryAfter, remaining);
        }

        if (attemptCount.ActorIdentifierAttemptCount >= 5 &&
            lastFailAuth?.OccurredAt >= now - TimeSpan.FromMinutes(15))
        {
            var remaining = TimeSpan.FromMinutes(15) - (now - lastFailAuth.OccurredAt);
            retryAfter = Max(retryAfter, remaining);
        }

        if (retryAfter > TimeSpan.Zero)
        {
            return new AuthenticationAttemptAllowResults(false, retryAfter);
        }

        return new AuthenticationAttemptAllowResults(true, TimeSpan.Zero);

        static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
    }

    public Task RegisterFailureAsync(string identifier, string ipAddress, CancellationToken cancellationToken)
    {
        var attempt = new AuthenticationAttempt(identifier, ipAddress, successful: false, timeProvider.GetUtcNow());

        attemptRepository.Add(attempt);

        return Task.CompletedTask;
    }

    public Task RegisterSuccessAsync(string identifier, string ipAddress, CancellationToken cancellationToken)
    {
        var attempt = new AuthenticationAttempt(identifier, ipAddress, successful: true, timeProvider.GetUtcNow());

        attemptRepository.Add(attempt);

        return Task.CompletedTask;
    }
}
