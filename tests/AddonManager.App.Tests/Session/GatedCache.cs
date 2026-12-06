using AddonManager.Core.Content;

namespace AddonManager.App.Tests.Session;

/// <summary>
/// The scan cache with <see cref="LoadAll"/> held while the gate is closed. Every run loads the cache first, before its discovery, so closing
/// the gate holds a run before it can save anything; it can also fail the next load once.
/// </summary>
public sealed class GatedCache(IScanCache inner) : IScanCache
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly ManualResetEventSlim gate = new(initialState: true);
    private int waiting;
    private Exception? failure;

    /// <summary>How many <see cref="LoadAll"/> calls are waiting on the closed gate right now.</summary>
    public int Waiting => Volatile.Read(ref waiting);

    public void Close() => gate.Reset();

    public void Open() => gate.Set();

    /// <summary>The next <see cref="LoadAll"/> throws this, once, after the gate lets it through.</summary>
    public void FailNextLoad(Exception exception) => Volatile.Write(ref failure, exception);

    public IReadOnlyList<PackageContent> LoadAll()
    {
        Interlocked.Increment(ref waiting);
        try
        {
            if (!gate.Wait(Timeout))
                throw new TimeoutException("The test never opened the gate.");
        }
        finally
        {
            Interlocked.Decrement(ref waiting);
        }

        if (Interlocked.Exchange(ref failure, null) is { } armed)
            throw armed;
        return inner.LoadAll();
    }

    public void Upsert(IReadOnlyList<PackageContent> contents) => inner.Upsert(contents);

    public void Remove(IReadOnlyCollection<string> paths) => inner.Remove(paths);
}
