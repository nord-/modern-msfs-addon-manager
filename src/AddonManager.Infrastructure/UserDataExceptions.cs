namespace AddonManager.Infrastructure;

/// <summary>
/// A user data file that cannot be used. The message names the file and is fit to show. <see cref="IsDamaged"/> marks a file that is damaged or
/// not ours, which nothing but deleting it mends.
/// </summary>
public sealed class UserDataException(string message, string filePath, bool isDamaged = false, Exception? inner = null) : IOException(message, inner)
{
    public string FilePath { get; } = filePath;

    public bool IsDamaged { get; } = isDamaged;

    internal static UserDataException Locked(string filePath)
        => new($"'{filePath}' is locked by another program. Close it and try again.", filePath);

    internal static UserDataException Damaged(string filePath, string? detail = null)
        => new(detail is null ? $"'{filePath}' is damaged." : $"'{filePath}' is damaged. {detail}", filePath, isDamaged: true);

    internal static UserDataException Unusable(string filePath, Exception inner)
        => new($"'{filePath}' cannot be used: {inner.Message}", filePath, inner: inner);
}
