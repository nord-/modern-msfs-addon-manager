namespace AddonManager.App.ViewModels;

/// <summary>
/// Whether a drag has rested on one target long enough. WPF raises drag-over again and again, also while the pointer is still, so a
/// longer silence means the pointer left and the wait starts over; no timer can fire after the drag has ended.
/// </summary>
public sealed class HoverDelay
{
    private const long DelayMs = 500;
    private const long LeftMs = 300;

    private object? target;
    private long since;
    private long last;

    public bool Over(object over, long nowMs)
    {
        if (!ReferenceEquals(over, target) || nowMs - last > LeftMs)
            (target, since) = (over, nowMs);
        last = nowMs;
        return nowMs - since >= DelayMs;
    }
}
