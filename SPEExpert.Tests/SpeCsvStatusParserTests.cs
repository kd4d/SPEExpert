#nullable enable

using PgTg.AMP;
using SPEExpert.MyModel.Internal;
using Xunit;

namespace SPEExpert.Tests;

public class SpeCsvStatusParserTests
{
    [Fact]
    public void TryParse_maps_fields_from_sample_line()
    {
        var line = ",,O,R,,A,05,1,,,125.0,1.15,1.10,48.0,2.5,38,,,,N,N";
        Assert.True(SpeCsvStatusParser.TryParse(line, out var r));
        Assert.True(r.IsValid);
        Assert.Equal(AmpOperateState.Operate, r.AmpState);
        Assert.False(r.IsPtt);
        Assert.Equal("20m", r.BandName);
        Assert.Equal(125.0, r.ForwardPower);
        Assert.Equal(1.15, r.Swr);
        Assert.Equal(48.0, r.Voltage);
        Assert.Equal(2.5, r.Current);
        Assert.Equal(38, r.Temperature);
    }

    [Fact]
    public void TryParse_tx_line_sets_ptt()
    {
        var line = ",,O,T,,A,05,1,,,500,1.2,1.2,47,10,42,,,,N,N";
        Assert.True(SpeCsvStatusParser.TryParse(line, out var r));
        Assert.True(r.IsPtt);
    }

    [Fact]
    public void TryParse_rejects_short_line()
    {
        Assert.False(SpeCsvStatusParser.TryParse("a,b", out _));
    }

    /// <summary>Same shape as SpeEmulator EmulatorEngine.BuildCsvLine (receive, no --tx).</summary>
    [Fact]
    public void TryParse_emulator_default_csv_line()
    {
        var fields = new string[22];
        for (int i = 0; i < 22; i++)
            fields[i] = "";
        fields[2] = "O";
        fields[3] = "R";
        fields[5] = "A";
        fields[6] = "05";
        fields[7] = "1";
        fields[9] = "5";
        fields[10] = "0";
        fields[11] = "1.2";
        fields[12] = "1.2";
        fields[13] = "48";
        fields[14] = "5";
        fields[15] = "40";
        fields[18] = "N";
        fields[19] = "N";
        var line = string.Join(",", fields);

        Assert.True(SpeCsvStatusParser.TryParse(line, out var r));
        Assert.True(r.IsValid);
        Assert.Equal("20m", r.BandName);
        Assert.Equal(0, r.ForwardPower);
        Assert.Equal(40, r.Temperature);
    }
}
