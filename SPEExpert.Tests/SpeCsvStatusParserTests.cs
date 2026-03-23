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
}
