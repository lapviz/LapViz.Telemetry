using System.Text;
using System.Text.Json;
using LapViz.Telemetry.Domain;
using LapViz.Telemetry.Services;

namespace LapViz.Telemetry.Tests.Services;

public class CircuitDatasetTests
{
    /// <summary>Every field of the format, plus a property the reader does not know.</summary>
    private const string FullCircuit =
        "{\"id\":\"circuits/full\",\"name\":\"Full Circuit\",\"location\":\"Somewhere\",\"code\":\"full\",\"country\":\"be\","
        + "\"type\":\"Open\",\"useDirection\":true,\"sectorTimeout\":90,\"zoom\":16,\"weather\":\"BEXX0001\",\"test\":true,"
        + "\"updated\":\"2026-10-28T17:46:12.281+00:00\",\"center\":[50.5,5.5],\"box\":[[50.6,5.4],[50.4,5.6]],"
        + "\"unknownField\":{\"nested\":[1,2,3]},"
        + "\"segments\":[[1,[50.51,5.51],[50.52,5.52]],[2,[50.53,5.53],[50.54,5.54]]]}";

    /// <summary>Only the required field: every optional field is omitted (default value).</summary>
    private const string MinimalCircuit = "{\"segments\":[[1,[50.1,5.1],[50.2,5.2]]]}";

    private const string TwoCircuits = "[\n" + FullCircuit + ",\n" + MinimalCircuit + "\n]\n";

    [Fact]
    public void Parse_Reads_Every_Field_And_Ignores_Unknown_Properties()
    {
        var circuits = CircuitDataset.Parse(TwoCircuits);

        Assert.Equal(2, circuits.Count);
        var c = circuits[0];
        Assert.Equal("circuits/full", c.Id);
        Assert.Equal("Full Circuit", c.Name);
        Assert.Equal("Somewhere", c.Location);
        Assert.Equal("full", c.Code);
        Assert.Equal("be", c.CountryCode);
        Assert.Equal(CircuitType.Open, c.Type);
        Assert.True(c.UseDirection);
        Assert.Equal(90, c.SectorTimeout);
        Assert.Equal(16, c.Zoom);
        Assert.Equal("BEXX0001", c.WeatherForecastCode);
        Assert.True(c.Test);
        Assert.Equal(new DateTimeOffset(2026, 10, 28, 17, 46, 12, 281, TimeSpan.Zero), c.Updated);

        // Coordinates are [lat, lon]
        Assert.Equal(50.5, c.Center.Latitude);
        Assert.Equal(5.5, c.Center.Longitude);

        // The box is [corner, corner]
        Assert.Equal(50.6, c.BoundingBox.Start.Latitude);
        Assert.Equal(5.4, c.BoundingBox.Start.Longitude);
        Assert.Equal(50.4, c.BoundingBox.End.Latitude);
        Assert.Equal(5.6, c.BoundingBox.End.Longitude);

        // Segments are [number, start, end]
        Assert.Equal(2, c.Segments.Count);
        Assert.Equal(1, c.Segments[0].Number);
        Assert.Equal(50.51, c.Segments[0].Boundary.Start.Latitude);
        Assert.Equal(5.52, c.Segments[0].Boundary.End.Longitude);
        Assert.Equal(2, c.Segments[1].Number);
        Assert.Equal(50.53, c.Segments[1].Boundary.Start.Latitude);
        Assert.Equal(5.54, c.Segments[1].Boundary.End.Longitude);
    }

    [Fact]
    public void Parse_Gives_Default_Values_To_Omitted_Optional_Fields()
    {
        var c = CircuitDataset.Parse("[" + MinimalCircuit + "]").Single();

        Assert.Null(c.Id);
        Assert.Null(c.Name);
        Assert.Null(c.Location);
        Assert.Null(c.Code);
        Assert.Null(c.CountryCode);
        Assert.Equal(CircuitType.Closed, c.Type); // "type" omitted: closed circuit
        Assert.False(c.UseDirection);
        Assert.Equal(0, c.SectorTimeout);
        Assert.Equal(0, c.Zoom);
        Assert.Null(c.WeatherForecastCode);
        Assert.False(c.Test);
        Assert.Equal(default, c.Updated);
        Assert.Null(c.Center);
        Assert.Null(c.BoundingBox);
        Assert.Equal(1, Assert.Single(c.Segments).Number);
    }

    [Fact]
    public void Parse_Reads_An_Explicit_Closed_Type()
    {
        var c = CircuitDataset.Parse("[{\"type\":\"Closed\",\"segments\":[]}]").Single();
        Assert.Equal(CircuitType.Closed, c.Type);
        Assert.Empty(c.Segments);
    }

    [Fact]
    public void Parse_Reads_An_Empty_Array()
    {
        Assert.Empty(CircuitDataset.Parse("[]"));
    }

    [Fact]
    public void Parse_Accepts_A_Byte_Order_Mark()
    {
        var circuits = CircuitDataset.Parse("﻿" + TwoCircuits);
        Assert.Equal(new[] { "full", null }, circuits.Select(c => c.Code));
    }

    [Fact]
    public void Parse_Rejects_Invalid_Json()
    {
        Assert.ThrowsAny<JsonException>(() => CircuitDataset.Parse("[{"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_Reads_A_Utf8_Stream_With_Or_Without_Byte_Order_Mark(bool bom)
    {
        var bytes = new UTF8Encoding(bom).GetPreamble().Concat(Encoding.UTF8.GetBytes(TwoCircuits)).ToArray();
        using var stream = new MemoryStream(bytes);

        var circuits = CircuitDataset.Load(stream);

        Assert.Equal(2, circuits.Count);
        Assert.Equal("Full Circuit", circuits[0].Name);
        Assert.True(stream.CanRead); // left open
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadFile_Reads_A_Utf8_File_With_Or_Without_Byte_Order_Mark(bool bom)
    {
        var path = Path.Combine(Path.GetTempPath(), $"circuits-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, TwoCircuits, new UTF8Encoding(bom));

            var circuits = CircuitDataset.LoadFile(path);

            Assert.Equal(2, circuits.Count);
            Assert.Equal(CircuitType.Open, circuits[0].Type);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadFile_Throws_When_The_File_Does_Not_Exist()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");
        Assert.Throws<FileNotFoundException>(() => CircuitDataset.LoadFile(path));
    }

    [Fact]
    public void Null_Arguments_Throw()
    {
        Assert.Equal("utf8Json", Assert.Throws<ArgumentNullException>(() => CircuitDataset.Load(null!)).ParamName);
        Assert.Equal("path", Assert.Throws<ArgumentNullException>(() => CircuitDataset.LoadFile(null!)).ParamName);
        Assert.Equal("json", Assert.Throws<ArgumentNullException>(() => CircuitDataset.Parse(null!)).ParamName);
    }

    [Fact]
    public void Every_Call_Returns_New_Instances()
    {
        var first = CircuitDataset.Parse(TwoCircuits);
        var second = CircuitDataset.Parse(TwoCircuits);
        Assert.NotSame(first, second);
        Assert.NotSame(first[0], second[0]);
        Assert.NotSame(first[0].Segments[0], second[0].Segments[0]);

        Assert.NotSame(TestCircuits.Load()[0], TestCircuits.Load()[0]);
    }

    /// <summary>
    /// Lines of the real dataset (the test fixture, copied verbatim from the open LapViz circuit data) are read
    /// as before, when the library embedded them.
    /// </summary>
    [Fact]
    public void LoadFile_Reads_Lines_Of_The_Open_Circuit_Data()
    {
        var circuits = TestCircuits.Load();

        Assert.Equal(new[] { "mettet", "mariembourg", "nandrintest5" }, circuits.Select(c => c.Code));
        Assert.All(circuits, c =>
        {
            Assert.False(string.IsNullOrEmpty(c.CountryCode));
            Assert.NotNull(c.BoundingBox);
            Assert.NotEmpty(c.Segments);
        });

        var mettet = circuits.Single(c => c.Code == "mettet");
        Assert.Equal("Circuit Jules Tacheny Mettet", mettet.Name);
        Assert.Equal(CircuitType.Closed, mettet.Type);
        Assert.True(mettet.UseDirection);
        Assert.Equal(17, mettet.Zoom);
        Assert.Equal(3, mettet.Segments.Count);
        Assert.Equal(50.300443, mettet.Segments[2].Boundary.Start.Latitude);
        Assert.Equal(4.654117, mettet.Segments[2].Boundary.End.Longitude);
        Assert.Equal("circuits/mettet", mettet.Id);
        Assert.Equal("be", mettet.CountryCode);

        Assert.True(circuits.Single(c => c.Code == "nandrintest5").Test);
    }

    [Fact]
    public async Task Loaded_Circuits_Feed_A_StaticCircuitService()
    {
        var service = new StaticCircuitService(CircuitDataset.Parse(TwoCircuits));

        Assert.Equal("Full Circuit", (await service.GetByCode("FULL"))!.Name);
        Assert.Equal("full", (await service.Detect(new GeoTelemetryData(50.5, 5.5)))!.Code);
        Assert.Null(await service.Detect(new GeoTelemetryData(10, 10)));
    }
}
