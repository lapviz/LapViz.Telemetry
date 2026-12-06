using LapViz.Telemetry.Domain;
using LapViz.Telemetry.Sensors;

namespace LapViz.Telemetry.Tests;

public class EmbeddedResourcesTests
{
    [Fact]
    public async Task SimulatorGps_Replays_The_Compressed_Embedded_Session()
    {
        using var simulator = new SimulatorGps();
        var received = new TaskCompletionSource<GeoDataReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        simulator.DataReceived += (_, e) => received.TrySetResult(e);
        simulator.Error += (_, e) => received.TrySetException(e);

        simulator.Start();
        var first = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.InRange(first.Message.Latitude, 50.9, 51.1);   // Genk, Belgium
        Assert.InRange(first.Message.Longitude, 5.4, 5.6);
        Assert.Equal(TelemetryState.Receiving, simulator.State);
    }
}
