using Microsoft.Extensions.Time.Testing;

namespace Downs.Database.Config.Tests.Unit;

// Moves the clock to the end of each delay as soon as the delay starts, so nothing really waits
internal sealed class InstantTimeProvider : FakeTimeProvider
{
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    )
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        Advance(dueTime);
        return timer;
    }
}
