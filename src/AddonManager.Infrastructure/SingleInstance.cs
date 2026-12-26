namespace AddonManager.Infrastructure;

/// <summary>
/// Lets only one instance of the app run per signed-in user. The first process creates a named auto-reset event in the <c>Local\</c>
/// namespace and waits on it; a second one finds it there, sets it and gets <c>null</c>. No admin rights are needed.
/// <see cref="Dispose"/> stops listening and releases the event so the name can be acquired again.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string AppName = "ModernMsfsAddonManager";

    private readonly EventWaitHandle _activate;
    private readonly RegisteredWaitHandle _registration;
    private bool _disposed;

    private SingleInstance(EventWaitHandle activate, RegisteredWaitHandle registration)
    {
        _activate = activate;
        _registration = registration;
    }

    /// <summary>
    /// Returns the guard if no other instance holds <paramref name="name"/>; otherwise wakes that one and returns null. The callback runs on a
    /// thread-pool thread each time a later start wakes this one. Throws <see cref="UnauthorizedAccessException"/> when the running instance is
    /// elevated, which this one may not signal.
    /// </summary>
    public static SingleInstance? AcquireOrSignal(string name, Action onActivationRequested)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(onActivationRequested);

        var activate = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, @"Local\" + name, out var createdNew);
        if (!createdNew)
        {
            using (activate)
                activate.Set();
            return null;
        }

        var registration = ThreadPool.RegisterWaitForSingleObject(
            activate,
            (_, _) => onActivationRequested(),
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        return new SingleInstance(activate, registration);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        _registration.Unregister(waitObject: null);
        _activate.Dispose();
    }
}
