using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using LapViz.Telemetry.Domain;

namespace LapViz.Telemetry.Services;

/// <summary>
/// Reads a circuit dataset in the compact JSON format of the open LapViz circuit data
/// (<c>data/circuits.json</c> of <see href="https://github.com/lapviz/LapViz.Circuits">LapViz.Circuits</see>,
/// where the JSON Schema of the format is published). The library does no network access: the application
/// supplies the file or the text, e.g. to <see cref="StaticCircuitService(IEnumerable{CircuitConfiguration})"/>.
/// </summary>
/// <remarks>
/// <para>The document is a JSON array with one object per circuit:</para>
/// <list type="bullet">
///   <item>optional fields are omitted when they hold their default value (<c>id</c>, <c>name</c>, <c>location</c>,
///   <c>code</c>, <c>country</c>, <c>type</c>, <c>useDirection</c>, <c>sectorTimeout</c>, <c>zoom</c>,
///   <c>weather</c>, <c>test</c>, <c>updated</c>, <c>center</c>, <c>box</c>);</item>
///   <item>coordinates are <c>[lat, lon]</c>;</item>
///   <item><c>segments</c> (required) holds the timing lines as <c>[number, start, end]</c>;</item>
///   <item><c>box</c>, the detection zone, is <c>[corner, corner]</c> (two opposite corners);</item>
///   <item><c>type</c> is <c>"Open"</c> for a circuit that is not closed (start and finish lines differ), and is
///   omitted for a closed circuit.</item>
/// </list>
/// <para>Unknown properties are ignored, so newer versions of the data can add fields. A leading UTF-8 byte order
/// mark is accepted. Every call returns new instances.</para>
/// </remarks>
public static class CircuitDataset
{
    /// <summary>
    /// Reads the circuits of a UTF-8 JSON stream. The stream is read to its end and left open.
    /// </summary>
    /// <param name="utf8Json">UTF-8 JSON document (a leading byte order mark is accepted).</param>
    /// <returns>The circuits, in the order of the document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="utf8Json"/> is null.</exception>
    /// <exception cref="JsonException">The document is not valid JSON.</exception>
    public static IList<CircuitConfiguration> Load(Stream utf8Json)
    {
        if (utf8Json == null) throw new ArgumentNullException(nameof(utf8Json));

        using (var document = JsonDocument.Parse(utf8Json))
            return Read(document);
    }

    /// <summary>
    /// Reads the circuits of a UTF-8 JSON file, e.g. a copy of <c>data/circuits.json</c> of LapViz.Circuits.
    /// </summary>
    /// <param name="path">Path of the file.</param>
    /// <returns>The circuits, in the order of the file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="JsonException">The file is not valid JSON.</exception>
    public static IList<CircuitConfiguration> LoadFile(string path)
    {
        if (path == null) throw new ArgumentNullException(nameof(path));

        using (var stream = File.OpenRead(path))
            return Load(stream);
    }

    /// <summary>
    /// Reads the circuits of a JSON text.
    /// </summary>
    /// <param name="json">JSON document (a leading byte order mark is accepted).</param>
    /// <returns>The circuits, in the order of the document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="JsonException">The text is not valid JSON.</exception>
    public static IList<CircuitConfiguration> Parse(string json)
    {
        if (json == null) throw new ArgumentNullException(nameof(json));

        if (json.Length > 0 && json[0] == '﻿')
            json = json.Substring(1);

        using (var document = JsonDocument.Parse(json))
            return Read(document);
    }

    private static List<CircuitConfiguration> Read(JsonDocument document)
    {
        var circuits = new List<CircuitConfiguration>();
        foreach (var element in document.RootElement.EnumerateArray())
            circuits.Add(ReadCircuit(element));
        return circuits;
    }

    /// <summary>
    /// Reads one circuit of the compact format: optional fields are omitted when they hold
    /// their default value, coordinates are <c>[lat, lon]</c> and segments <c>[number, start, end]</c>.
    /// </summary>
    private static CircuitConfiguration ReadCircuit(JsonElement e)
    {
        var circuit = new CircuitConfiguration
        {
            Id = OptString(e, "id"),
            Name = OptString(e, "name"),
            Location = OptString(e, "location"),
            Code = OptString(e, "code"),
            CountryCode = OptString(e, "country"),
            Type = e.TryGetProperty("type", out var type)
                ? (CircuitType)Enum.Parse(typeof(CircuitType), type.GetString() ?? nameof(CircuitType.Closed), ignoreCase: false)
                : CircuitType.Closed,
            UseDirection = e.TryGetProperty("useDirection", out var useDirection) && useDirection.GetBoolean(),
            SectorTimeout = e.TryGetProperty("sectorTimeout", out var sectorTimeout) ? sectorTimeout.GetInt32() : 0,
            Zoom = e.TryGetProperty("zoom", out var zoom) ? zoom.GetInt32() : 0,
            WeatherForecastCode = OptString(e, "weather"),
            Test = e.TryGetProperty("test", out var test) && test.GetBoolean(),
            Updated = e.TryGetProperty("updated", out var updated) ? updated.GetDateTimeOffset() : default,
            Center = e.TryGetProperty("center", out var center) ? ReadPoint(center) : null,
            BoundingBox = e.TryGetProperty("box", out var box) ? ReadLine(box[0], box[1]) : null
        };

        foreach (var segment in e.GetProperty("segments").EnumerateArray())
        {
            circuit.Segments.Add(new CircuitSegment
            {
                Number = segment[0].GetInt32(),
                Boundary = ReadLine(segment[1], segment[2])
            });
        }

        return circuit;
    }

    private static string OptString(JsonElement e, string name)
        => e.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static GeoCoordinates ReadPoint(JsonElement point)
        => new GeoCoordinates(point[0].GetDouble(), point[1].GetDouble());

    private static CircuitGeoLine ReadLine(JsonElement start, JsonElement end)
        => new CircuitGeoLine(ReadPoint(start), ReadPoint(end));
}
