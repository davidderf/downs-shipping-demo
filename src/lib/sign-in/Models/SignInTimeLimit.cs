namespace Downs.SignIn.Models;

/// <summary>
/// Stops waiting for the database after a minute. A paused database needs most of that to wake.
/// </summary>
internal sealed class SignInTimeLimit : IDisposable
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(60);

    private readonly CancellationTokenSource _timeout;
    private readonly CancellationTokenSource _either;

    public SignInTimeLimit(TimeProvider timeProvider, CancellationToken requestAborted)
    {
        _timeout = new(MaxWait, timeProvider);
        _either = CancellationTokenSource.CreateLinkedTokenSource(_timeout.Token, requestAborted);
    }

    public CancellationToken Token => _either.Token;

    public void Dispose()
    {
        _either.Dispose();
        _timeout.Dispose();
    }
}
