using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using LapViz.Telemetry.Abstractions;
using LapViz.Telemetry.Domain;

namespace LapViz.Telemetry.Services;

/// <summary>
/// ICircuitService implementation backed by an in-memory, static list of circuits supplied by the application.
/// Detection is bounding-box based: the first circuit whose box contains the position wins.
/// </summary>
/// <remarks>
/// The library bundles no circuit and does no network access. The open LapViz circuit data is published in
/// <see href="https://github.com/lapviz/LapViz.Circuits">LapViz.Circuits</see>; read it with <see cref="CircuitDataset"/>:
/// <code>var service = new StaticCircuitService(CircuitDataset.LoadFile("circuits.json"));</code>
/// </remarks>
public class StaticCircuitService : ICircuitService
{
    /// <summary>In-memory list of circuits (immutable after construction).</summary>
    private readonly IList<CircuitConfiguration> _circuits;

    /// <summary>Index for fast case-insensitive lookups by code.</summary>
    private readonly Dictionary<string, CircuitConfiguration> _byCode;

    /// <summary>Reported last-update time (kept for compatibility with older clients).</summary>
    private readonly DateTimeOffset _updated =
        new DateTimeOffset(2023, 6, 21, 10, 30, 25, TimeSpan.Zero);

    private static readonly StringComparer CodeComparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// No longer supported: the library does not bundle a circuit dataset any more. Supply the circuits instead,
    /// e.g. <c>new StaticCircuitService(CircuitDataset.LoadFile(path))</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    [Obsolete(MigrationMessage, error: true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public StaticCircuitService()
    {
        throw new NotSupportedException(MigrationMessage);
    }

    /// <summary>
    /// Creates a service with a single circuit (useful for tests).
    /// </summary>
    public StaticCircuitService(CircuitConfiguration circuit)
    {
        if (circuit == null) throw new ArgumentNullException(nameof(circuit));
        _circuits = new List<CircuitConfiguration> { circuit };
        _byCode = BuildIndex(_circuits);
    }

    /// <summary>
    /// Creates a service with an explicit list of circuits (e.g., for DI).
    /// </summary>
    public StaticCircuitService(IEnumerable<CircuitConfiguration> circuits)
    {
        if (circuits == null) throw new ArgumentNullException(nameof(circuits));
        _circuits = circuits as IList<CircuitConfiguration> ?? circuits.ToList();
        _byCode = BuildIndex(_circuits);
    }

    /// <summary>
    /// Fast case-insensitive lookup by circuit code.
    /// </summary>
    public Task<CircuitConfiguration> GetByCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Task.FromResult<CircuitConfiguration>(null);

        return Task.FromResult(_byCode.TryGetValue(code, out var circuit) ? circuit : null);
    }

    /// <summary>
    /// Detect the circuit that contains the given GPS point, based on its bounding box.
    /// Returns the first match (order of _circuits matters if boxes overlap).
    /// </summary>
    public Task<CircuitConfiguration> Detect(GeoTelemetryData geoLocation)
    {
        if (geoLocation == null)
            return Task.FromResult<CircuitConfiguration>(null);

        CircuitConfiguration found = null;

        foreach (var circuit in _circuits)
        {
            if (circuit?.BoundingBox != null && circuit.BoundingBox.IsWithinBox(geoLocation))
            {
                found = circuit;
                break;
            }
        }

        return Task.FromResult(found);
    }

    /// <summary>
    /// Dummy sync: immediately reports 100% (kept for API compatibility).
    /// </summary>
    public Task Sync(double lat, double lon, int radius = 200)
    {
        OnSyncProgress(new CircuitSyncProgress { Progress = 1 });
        return Task.CompletedTask;
    }

    public event EventHandler<CircuitSyncProgress> SyncProgress;
    protected virtual void OnSyncProgress(CircuitSyncProgress e)
        => SyncProgress?.Invoke(this, e);

    /// <summary>
    /// Returns a fixed "last updated" timestamp, matching previous behavior.
    /// </summary>
    public DateTimeOffset Updated => _updated;

    /// <summary>
    /// Builds a case-insensitive dictionary keyed by CircuitConfiguration.Code.
    /// Missing/empty codes are ignored.
    /// </summary>
    private static Dictionary<string, CircuitConfiguration> BuildIndex(IEnumerable<CircuitConfiguration> circuits)
    {
        var dict = new Dictionary<string, CircuitConfiguration>(CodeComparer);
        foreach (var c in circuits)
        {
            if (c == null) continue;
            if (string.IsNullOrWhiteSpace(c.Code)) continue;
            // Last one wins if duplicates exist (keeps behavior deterministic)


            // Last one wins if duplicates exist (keeps behavior deterministic)
            dict[c.Code] = c;
        }


        return dict;
    }

    /// <summary>
    /// No longer supported: the library does not bundle a circuit dataset any more.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    [Obsolete(MigrationMessage, error: true)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public IList<CircuitConfiguration> InitializeCircuits()
        => throw new NotSupportedException(MigrationMessage);

    private const string MigrationMessage =
        "LapViz.Telemetry 2.0 no longer bundles a circuit dataset. Download data/circuits.json from "
        + "https://github.com/lapviz/LapViz.Circuits, then use new StaticCircuitService(CircuitDataset.LoadFile(path)). "
        + "See docs/MIGRATION-2.0.md.";
}
