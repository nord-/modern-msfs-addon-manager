using AddonManager.Core.Content;
using AddonManager.Core.Gsx;

namespace AddonManager.Core.Tests.Gsx;

public sealed class GsxFileNameTests
{
    [Theory]
    [InlineData("epgd_LukSid.ini", "EPGD")]
    [InlineData("LPMA.ini", "LPMA")]
    [InlineData("eddf-virtualFRA_GSX_VDGS.ini", "EDDF")]
    [InlineData("EFHK-Epixeri.ini", "EFHK")]
    [InlineData("ESSA.INI", "ESSA")]
    [InlineData("3U2-x.ini", "3U2")]
    [InlineData("gsx.ini", "GSX")]
    [InlineData("ldsp.v2.ini", "LDSP")]
    public void Yields_the_icao_code(string file, string code)
    {
        Assert.True(GsxFileName.TryParse(file, out var actualCode));
        Assert.Equal(code, actualCode.Value);
    }

    [Theory]
    [InlineData("YALR1.ini")] // 5 characters are not matched by file name
    [InlineData("panel.ini")] // leading run of 5
    [InlineData("ab.ini")] // too short
    [InlineData("eham+x.ini")] // '+' is no separator
    public void Yields_no_icao_code(string file)
    {
        Assert.True(GsxFileName.TryParse(file, out var code));
        Assert.Equal(default(AirportCode), code);
    }

    [Theory]
    [InlineData("eham.ini.bak")]
    [InlineData("readme.txt")]
    [InlineData("gsx.cfg")]
    [InlineData("lpma.off")]
    [InlineData("essa-orbx.py")]
    public void Ignores_other_extensions(string file)
        => Assert.False(GsxFileName.TryParse(file, out _));
}
