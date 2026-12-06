using System.IO.Compression;
using System.Text;
using LapViz.Telemetry.IO;
using LapViz.Telemetry.Positioning;
using LapViz.Telemetry.Tests.IO;

namespace LapViz.Telemetry.Tests.Positioning;

/// <summary>The antenna and the alignment of a session in the LapViz file: written, read, and the samples left as recorded.</summary>
public class LapVizFilePositioningTests
{
    [Fact]
    public void The_Correction_Is_Written_And_Read_Back()
    {
        var file = LapVizFileTests.Sample();
        var start = file.Session.Start;
        var correction = new PositionCorrection(-1.25, 2.5, new AntennaOffset(0.6, -0.4), new[]
        {
            new DriftPoint(start.AddSeconds(45), -1, 2.25),
            new DriftPoint(start.AddSeconds(75.5), -1.5, 2.75),
        });
        file.SetPositionCorrection(correction, "auto", "genk@3");
        var latitudes = file.Groups[0].Values(0).ToArray();

        var read = LapVizFile.Read(new MemoryStream(file.ToBytes()));
        var back = read.GetPositionCorrection()!;

        Assert.Equal(-1.25, back.East);
        Assert.Equal(2.5, back.North);
        Assert.Equal(new AntennaOffset(0.6, -0.4), back.Antenna);
        Assert.Equal(2, back.Drift.Count);
        Assert.Equal(start.AddSeconds(75.5), back.Drift[1].Time);
        Assert.Equal(2.75, back.Drift[1].North);
        Assert.Equal("auto", read.Session.Alignment!.Source);
        Assert.Equal("genk@3", read.Session.Alignment.Reference);
        Assert.Equal(latitudes, read.Groups[0].Values(0));
    }

    [Fact]
    public void A_File_Without_Correction_Has_None()
    {
        var read = LapVizFile.Read(new MemoryStream(LapVizFileTests.Sample().ToBytes()));

        Assert.Null(read.GetPositionCorrection());
        Assert.DoesNotContain("alignment", Manifest(LapVizFileTests.Sample().ToBytes()));
    }

    [Fact]
    public void An_Antenna_Alone_Is_Kept_Without_Alignment()
    {
        var file = LapVizFileTests.Sample();
        file.SetPositionCorrection(new PositionCorrection(0, 0, new AntennaOffset(0, 0.35)));

        var bytes = file.ToBytes();
        var back = LapVizFile.Read(new MemoryStream(bytes)).GetPositionCorrection()!;

        Assert.DoesNotContain("alignment", Manifest(bytes));
        Assert.Equal(0.35, back.Antenna.Right);
        Assert.Equal(0, back.East);
    }

    [Fact]
    public void Removing_The_Correction_Removes_Both()
    {
        var file = LapVizFileTests.Sample();
        file.SetPositionCorrection(new PositionCorrection(1, 1, new AntennaOffset(0.5, 0)));

        file.SetPositionCorrection(null);

        Assert.Null(file.Session.Antenna);
        Assert.Null(file.Session.Alignment);
    }

    [Theory]
    [InlineData("\"alignment\": { \"east\": 1 }", false, false)]
    [InlineData("\"alignment\": { \"east\": \"1\", \"north\": 2 }", false, false)]
    [InlineData("\"antenna\": { \"forward\": 25 }", false, false)]
    [InlineData("\"antenna\": { \"right\": -0.4 }", true, false)]
    [InlineData("\"alignment\": { \"east\": 1, \"north\": 2, \"drift\": [ { \"time\": 3, \"east\": 1 }, { \"time\": 4, \"east\": 1, \"north\": 2 } ] }", false, true)]
    public void Members_That_Are_Not_Valid_Are_Ignored(string member, bool antenna, bool alignment)
    {
        var bytes = WithManifest(LapVizFileTests.Sample().ToBytes(), json => json.Replace("\"notes\":", member + ", \"notes\":", StringComparison.Ordinal));

        var read = LapVizFile.Read(new MemoryStream(bytes));

        Assert.Equal(antenna, read.Session.Antenna != null);
        Assert.Equal(alignment, read.Session.Alignment != null);
        if (alignment)
            Assert.Single(read.Session.Alignment!.Drift);
    }

    private static string Manifest(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        using var reader = new StreamReader(zip.GetEntry(LapVizFile.ManifestEntry)!.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] WithManifest(byte[] bytes, Func<string, string> change)
    {
        var json = change(Manifest(bytes));
        var stream = new MemoryStream();
        stream.Write(bytes, 0, bytes.Length);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            zip.GetEntry(LapVizFile.ManifestEntry)!.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(LapVizFile.ManifestEntry).Open(), new UTF8Encoding(false));
            writer.Write(json);
        }

        return stream.ToArray();
    }
}
