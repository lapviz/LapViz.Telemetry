using LapViz.Telemetry.Utils;

namespace LapViz.Telemetry.Tests;

public class TimingFormattersTests
{
    [Theory]
    [InlineData(0, "0.000")]
    [InlineData(48.749, "48.749")]
    [InlineData(59.9994, "59.999")]
    [InlineData(59.9996, "1:00.000")]
    [InlineData(60, "1:00.000")]
    [InlineData(83.456, "1:23.456")]
    [InlineData(119.9996, "2:00.000")]
    [InlineData(3661.5, "61:01.500")]
    public void FormatLapTime_RoundsToTheMillisecondBeforeSplittingMinutes(double seconds, string expected)
    {
        Assert.Equal(expected, TimingFormatters.FormatLapTime(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void FormatLapTime_IsEmptyWithoutATime()
    {
        Assert.Equal("", TimingFormatters.FormatLapTime(null));
        Assert.Equal("", TimingFormatters.FormatLapTime(TimeSpan.FromSeconds(-1)));
    }

    [Theory]
    [InlineData("48.749", 48_749)]
    [InlineData("48,749", 48_749)]
    [InlineData("1:01.001", 61_001)]
    [InlineData("1:23.456", 83_456)]
    [InlineData("1:02:03.004", 3_723_004)]
    public void ParsedTimes_AreExactToTheTick(string value, int expectedMs)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), TimingFormatters.ParseLapTime(value));
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), TimingFormatters.ParseSessionTime(value));
    }

    [Fact]
    public void EveryMillisecondOfTwoMinutes_SurvivesFormattingAndParsing()
    {
        for (var ms = 0; ms <= 120_000; ms++)
        {
            var time = TimeSpan.FromTicks(ms * TimeSpan.TicksPerMillisecond);
            Assert.Equal(time, TimingFormatters.ParseLapTime(TimingFormatters.FormatLapTime(time)));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("DNF")]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("1e20")]
    public void ParseLapTime_IsNullWithoutATime(string value)
    {
        Assert.Null(TimingFormatters.ParseLapTime(value));
    }
}
