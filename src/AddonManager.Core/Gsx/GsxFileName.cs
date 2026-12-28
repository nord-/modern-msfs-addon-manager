using AddonManager.Core.Content;

namespace AddonManager.Core.Gsx;

/// <summary>The file-name rule of spec 8: whether a file is a GSX profile and which Airport code it yields.</summary>
public static class GsxFileName
{
    private const int MinCodeLength = 3;
    private const int MaxCodeLength = 4;

    /// <summary>The extension of a profile that is turned off (#53); GSX reads only <c>.ini</c>.</summary>
    public const string OffExtension = ".off";

    /// <summary>
    /// Returns false for any extension other than <c>.ini</c> and <c>.off</c>. For those it returns true and sets <paramref name="code"/> to the
    /// leading 3 or 4 letters/digits when they are followed by <c>-</c>, <c>_</c>, <c>.</c> or the end of the name, else to <c>default</c>.
    /// </summary>
    public static bool TryParse(string fileName, out AirportCode code)
    {
        code = default;
        var extension = Path.GetExtension(fileName);
        if (!extension.Equals(".ini", StringComparison.OrdinalIgnoreCase) && !extension.Equals(OffExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var run = 0;
        while (run < stem.Length && char.IsAsciiLetterOrDigit(stem[run]))
        {
            run++;
        }

        var endsRun = run == stem.Length || stem[run] is '-' or '_' or '.';
        if (run is >= MinCodeLength and <= MaxCodeLength && endsRun)
        {
            AirportCode.TryParse(stem[..run], out code);
        }

        return true;
    }
}
