# Migrating to LapViz.Telemetry 2.0

LapViz.Telemetry 2.0 no longer bundles a circuit dataset. The library times sessions on the circuits that your
application supplies, and it never touches the network. The open LapViz circuit data moved to its own repository,
[LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits).

## Why

- **Data and code have their own life.** Circuits change often, up to every day (new circuits, corrected lines); the library does
  not. An application should not need a new library version to get a new circuit, nor take circuit changes when it
  updates the library.
- **Licences.** The library stays under the MIT licence. The circuit data is published under
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), which fits data and asks for an attribution.
- **Smaller package, no hidden data.** The NuGet package contains code only. Your application decides which circuits
  it uses, where they come from and when they are refreshed.

## Breaking changes

| 1.x | 2.0 |
|---|---|
| `Resources/circuits.json` embedded in `LapViz.Telemetry.dll` | Removed. Get `data/circuits.json` from [LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits). |
| `new StaticCircuitService()` loaded the embedded dataset | Obsolete with an error: it no longer compiles, and throws `NotSupportedException` if called through reflection. |
| `StaticCircuitService.InitializeCircuits()` returned the embedded dataset | Obsolete with an error: it no longer compiles, and throws `NotSupportedException` if called through reflection. |
| `tools/update_circuits.py` and the weekly circuits sync workflow of this repository | Removed: they moved to LapViz.Circuits. |

New: `LapViz.Telemetry.Services.CircuitDataset` reads the format of `data/circuits.json`:

```csharp
IList<CircuitConfiguration> CircuitDataset.Load(Stream utf8Json);
IList<CircuitConfiguration> CircuitDataset.LoadFile(string path);
IList<CircuitConfiguration> CircuitDataset.Parse(string json);
```

It is the reader that 1.x used for its embedded file, unchanged: the same file gives the same circuits, in the same
order. Unknown properties are ignored, so newer versions of the data can add fields. The JSON Schema of the format is
published in LapViz.Circuits.

Nothing else changed: the other constructors of `StaticCircuitService`, `Detect`, `GetByCode`, `Sync` and `Updated`
behave as in 1.x.

## Before and after

Before (1.x):

```csharp
var circuits = new StaticCircuitService();
var circuit = await circuits.Detect(firstFix);
```

After (2.0), with `circuits.json` downloaded from
<https://raw.githubusercontent.com/lapviz/LapViz.Circuits/main/data/circuits.json>:

```csharp
using LapViz.Telemetry.Services;

var circuits = new StaticCircuitService(CircuitDataset.LoadFile("circuits.json"));
var circuit = await circuits.Detect(firstFix);
```

Detection still takes the first circuit whose zone (box) contains the position: keep the order of the file.

## Options for applications

- **Ship the file with the application** (offline use). Add `circuits.json` to your project, copied to the output or
  embedded as a resource, and read it with `CircuitDataset.LoadFile` or `CircuitDataset.Load(stream)`. This gives the
  1.x behaviour, with the circuits of the day you copied the file.
- **Refresh it from the manifest.** LapViz.Circuits publishes `data/manifest.json` next to the data
  (<https://raw.githubusercontent.com/lapviz/LapViz.Circuits/main/data/manifest.json>). An application can read it
  from time to time, download `data/circuits.json` when it changed, keep the copy locally, and fall back to the copy it
  shipped with when it is offline. The download and the cache belong to the application: the library does no network
  access. LapViz.Circuits documents a complete strategy (checksum, atomic replacement, offline fallback) in
  [docs/INTEGRATION.md](https://github.com/lapviz/LapViz.Circuits/blob/main/docs/INTEGRATION.md).
- **Supply circuits from your own source.** `StaticCircuitService` takes any list of `CircuitConfiguration`
  (`new StaticCircuitService(IEnumerable<CircuitConfiguration>)`), and `ICircuitService` can be implemented over a
  database or an API.

## Licence of the circuit data

The circuit data of LapViz.Circuits is published under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). When your application shows or redistributes it, credit
it as:

> Circuit data by LapViz.com — CC BY 4.0

The library itself stays under the MIT licence (see [LICENSE.md](../LICENSE.md)). Copies of `circuits.json` published
inside 1.x packages remain under the terms they were published with.

## Contributing circuits

New circuits and corrections are proposed on [lapviz.com](https://lapviz.com/circuitsubmit), no account needed, and
published in LapViz.Circuits (see [CONTRIBUTING.md](../CONTRIBUTING.md#circuits)).
