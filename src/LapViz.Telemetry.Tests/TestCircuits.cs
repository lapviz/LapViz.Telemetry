using LapViz.Telemetry.Domain;
using LapViz.Telemetry.Services;

namespace LapViz.Telemetry.Tests;

/// <summary>
/// The circuits the tests need: <c>TestData/circuits.json</c> holds a few lines of the open LapViz circuit data
/// (https://github.com/lapviz/LapViz.Circuits), copied verbatim and in the same order, so that circuit detection on the
/// sample sessions gives the same result as with the whole dataset.
/// </summary>
internal static class TestCircuits
{
    public static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "TestData", "circuits.json");

    /// <summary>New instances of the test circuits.</summary>
    public static IList<CircuitConfiguration> Load() => CircuitDataset.LoadFile(Path);

    /// <summary>A circuit service over the test circuits.</summary>
    public static StaticCircuitService Service() => new StaticCircuitService(Load());
}
