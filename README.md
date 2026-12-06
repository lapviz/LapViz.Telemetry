# `LapViz.Telemetry`

_[![NuGet Version](https://img.shields.io/nuget/v/LapViz.Telemetry.svg?style=flat&label=NuGet%3A%20LapViz.Telemetry)](https://www.nuget.org/packages/LapViz.Telemetry/)_  

A .NET library that provides the core building blocks for **motorsport telemetry and timing**.  
It powers the LapViz applications (the lap timer app, Stopwatch and [lapviz.com](https://lapviz.com)) and includes a reference client for [OpenLiveTiming.com](https://openlivetiming.com), our **open live timing platform**.

Overview for developers, API and the other LapViz apps: **[lapviz.com/developers](https://lapviz.com/developers)**.

Open your `.xrk`, `.vbo`, `.rcz` files in the browser at **[lapviz.com](https://lapviz.com)**: no install, laps, channels and a 3D replay
([all supported formats](https://lapviz.com/formats)).

---

## Table of Contents

1. [Features](#features)  
2. [Installing](#installing)  
3. [Documentation](#documentation)  
4. [Examples](#examples)  
5. [Community](#community)  
6. [Code of Conduct](#code-of-conduct)  
7. [License](#license)

---

## Features

* 🏎 **Core telemetry domain model**  
  Sessions, laps, drivers, devices, telemetry events, and channels.

* ⏱ **Timing utilities**  
  Work with laps, sectors, positions, timestamps, and live updates.

* 🕒 **Several sessions on one clock**  
  `SessionTimeline` puts the sessions of the drivers of one run (several lap timers or data loggers on the same circuit
  at the same time) on one clock: it groups the sessions of a run (`GroupRuns`), corrects device clocks off by whole days,
  hours or half hours (local time written as UTC, a missing date) or by a manual offset, ranks them at each finish line
  crossing with `PassingTimingSession` (positions, laps, best laps, gaps), and writes the run as a race timeline
  (`format: "lapviz-race"`, read by the LapViz 3D replay).

* 🏁 **Timing from passings**  
  `PassingTimingSession` times a session from the passings of transponders (decoder loops), LapViz devices
  or line crossings: laps and sectors, minimum and maximum lap time, duplicates and missed loops, start signal or first crossing,
  checkered flag by laps, time or hand, red flag (suspension and restart, clock stopped), minimum pit stop time,
  penalties, classification by best lap or as a race, and the race model of
  OpenLiveTiming (`RaceSessionState`). Passings and commands form a journal: the result is the same whatever their
  order of arrival.
  `TimingJournal` writes and replays them (NDJSON), `PassingSimulator` generates the passings of a field (missed and
  duplicated passings, pit stops) and `LapViz.Telemetry.Timing.P3` reads and writes the MYLAPS P3 decoder protocol
  (framing, escaping, CRC, passing and status records; not yet checked against a real decoder).

* 📦 **Open file format**  
  The LapViz format (`.lvz`) stores a session: every channel at its own rate and full resolution, with its units, laps and sectors of
  several timing sources, driver, vehicle, device, circuit, setup sheet and notes. It is open and documented in
  [docs/lapviz-format.md](docs/lapviz-format.md), with a [JSON Schema](docs/lapviz-format.schema.json) of its manifest,
  [example files](docs/examples) and a [reader in plain Python](tools/python/lvz.py); `LapVizFile` reads and writes it,
  and the readers of the other formats convert to it (`LapVizFile.FromDeviceSessionData`).

* 🗺 **Circuits supplied by your application**  
  GPS sessions are timed on the start/finish and sector lines of circuits that your application supplies: the library
  bundles no circuit data and does no network access. The open LapViz circuit data (more than 250 circuits, CC BY 4.0)
  is published in [LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits); `CircuitDataset` reads its
  `data/circuits.json` (see [the example below](#time-a-gps-session-on-the-open-circuit-data)). Missing a circuit, or
  found a wrong line? [Propose it on lapviz.com](https://lapviz.com/circuitsubmit), no account needed (see
  [CONTRIBUTING.md](CONTRIBUTING.md#circuits)). Upgrading from 1.x: see [docs/MIGRATION-2.0.md](docs/MIGRATION-2.0.md).

* 📍 **Sessions aligned on a reference trajectory**  
  The GPS of a session is a few metres off, by a different amount every session, even between two identical lap
  timers on the same day: two sessions drawn on a map, or a session and its ghost in a replay, do not sit on the same
  line, and the sector times are wrong by up to a few tenths. `TrajectoryAligner` finds that error from the trajectory
  alone, against a `ReferenceTrajectory` of the circuit (good laps averaged, or a line surveyed with a high precision
  receiver), and refuses what does not follow it (another layout, too few positions). `PositionCorrection` applies it
  without changing the recorded positions, after removing the offset of the GPS antenna on the vehicle
  (`AntennaOffset`: a lap timer on the steering wheel, an antenna on the floor pan, left or right), which turns with
  the vehicle and which no shift of the whole trajectory can remove. A GPS whose error moves during the session (a
  phone) is followed over windows of time (`EstimateDrift`). The LapViz file carries the correction next to the samples
  (`SetPositionCorrection`, `GetPositionCorrection`).

* 🌐 **Open live timing client**  
  Built-in SignalR client for [OpenLiveTiming.com](https://openlivetiming.com), serving as both a **ready-to-use client** and **reference integration** for laptimer apps or timekeeping systems. We also plan to release our own iOS & Android Laptimer (primarily used for tests) as open source, to encourage integration with existing laptimers, whether hardware-based or app-based.

---

## Installing

The fastest way to get started is by installing the NuGet package:

```bash
dotnet add package LapViz.Telemetry
```

---

## Documentation

Detailed documentation and API references are available on the project website:  
👉 [https://lapviz.com/swagger/index.html](https://lapviz.com/swagger/index.html)

---

## Examples

The snippets below target the current API (`LapViz.Telemetry.IO`). The [example files](docs/examples) of the format
are a good input to try them.

### Read a session and print its laps

```csharp
using System;
using System.Linq;
using LapViz.Telemetry.IO;

var file = LapVizFile.Read("session.lvz");
Console.WriteLine($"{file.Session.Driver} at {file.Session.Circuit?.Name}, {file.Session.Start:yyyy-MM-dd HH:mm}");

// The laps of the logger when it timed them, else those of another timing source
var timing = file.PreferredTiming;
if (timing != null)
{
    foreach (var lap in timing.Laps.Where(x => x.IsComplete))
        Console.WriteLine($"Lap {lap.Number}: {TimeSpan.FromSeconds(lap.Duration!.Value):m\\:ss\\.fff}");

    // Fastest lap, leaving out invalid laps and those that start or end in the pits
    var best = timing.Laps
        .Where(x => x.IsValid && !x.HasFlag(LapVizLapFlags.PitOut) && !x.HasFlag(LapVizLapFlags.PitIn))
        .OrderBy(x => x.Duration)
        .FirstOrDefault();
    Console.WriteLine($"Best: {best}");
}

// Channels, by group of samples (each group has its own rate)
foreach (var group in file.Groups)
    Console.WriteLine($"{group.Name}: {string.Join(", ", group.Channels.Select(x => $"{x.Name} ({x.Unit})"))}");
```

With [docs/examples/binary.lvz](docs/examples/binary.lvz) it prints:

```text
Alex Example at Example oval (fictitious), 2026-09-12 10:00
Lap 0: 0:18.000
Lap 1: 1:01.240
Lap 2: 1:00.115
Best: Lap 2: 60.115 s
main: Latitude (deg), Longitude (deg), GPS Speed (km/h), RPM (rpm), Gear ()
```

### Write a session

```csharp
using System;
using System.IO;
using LapViz.Telemetry.IO;

var session = new LapVizFile(DateTimeOffset.Now);
session.Session.Driver = "Alex";

// Time of the samples in microseconds since the start, then one value per sample and channel
session.SetTime(new long[] { 0, 100_000, 200_000 });
session.AddChannel(new LapVizChannel("Speed", "km/h"), new[] { 92.4, 93.1, 93.8 });

// Lap start and duration in seconds since the start of the session
var laps = new LapVizTimingSource { Source = "My lap timer", IsDevice = true };
laps.Laps.Add(new LapVizLap { Number = 1, Start = 0, Duration = 61.240 });
laps.Laps.Add(new LapVizLap { Number = 2, Start = 61.240, Duration = 60.115 });
session.Timing.Add(laps);

using (var stream = File.Create("session.lvz"))
    session.Write(stream);
```

### Time a GPS session on the open circuit data

Download [data/circuits.json](https://raw.githubusercontent.com/lapviz/LapViz.Circuits/main/data/circuits.json) from
[LapViz.Circuits](https://github.com/lapviz/LapViz.Circuits) and ship it with your application (or supply circuits
from your own source: `StaticCircuitService` takes any list of `CircuitConfiguration`).

```csharp
using System;
using System.Linq;
using LapViz.Telemetry.Domain;
using LapViz.Telemetry.Services;
using Microsoft.Extensions.Logging.Abstractions;

var circuits = new StaticCircuitService(CircuitDataset.LoadFile("circuits.json"));

// fixes: the GeoTelemetryData of a session (a reader of the formats, a GPS sensor...)
var circuit = await circuits.Detect(fixes.First());   // first circuit whose zone contains the position

var timer = new LapTimerService(NullLogger<LapTimerService>.Instance, new LapTimerConfig { AutoStartDetection = true });
timer.SetCircuit(circuit);
foreach (var fix in fixes)
    timer.AddGeolocation(fix);

foreach (var lap in timer.ActiveSession.Events.Where(e => e.Type == SessionEventType.Lap))
    Console.WriteLine($"Lap {lap.LapNumber}: {lap.Time:m\\:ss\\.fff}");
```

The circuit data is under CC BY 4.0: credit it as "Circuit data by LapViz.com — CC BY 4.0".

### Put the sessions of one run on one clock

```csharp
using System;
using System.Linq;
using LapViz.Telemetry.Timing;

// One TimelineSession per driver: its laps (SessionDataEvent of type Lap: end time and lap time)
var runs = SessionTimeline.GroupRuns(sessions, TimeSpan.FromMinutes(10));
var timeline = SessionTimeline.Build(runs[0]);   // practice rules by default (best lap)

foreach (var crossing in timeline.Crossings.Where(c => c.Lap > 0))
    Console.WriteLine($"{crossing.Time:HH:mm:ss} {crossing.Key} lap {crossing.Lap} P{crossing.Position}");

// Device clocks that were corrected, and the run as a race timeline for a 3D replay
foreach (var (key, offset) in timeline.Offsets.Where(o => o.Value != TimeSpan.Zero))
    Console.WriteLine($"{key}: clock moved by {offset}");
var json = timeline.ToRaceTimelineJson("Club day", "Senior", "Practice 1", "Genk", "genk");
```

### Align the sessions of a circuit on a reference

```csharp
using LapViz.Telemetry.Positioning;

// The typical trajectory of the circuit: good laps of one session, averaged (or ReferenceTrajectory.FromLine for a survey)
var reference = ReferenceTrajectory.FromLaps(bestLaps);

// The GPS error of another session, its antenna 0.4 m to the left of the driver
var antenna = new AntennaOffset(forward: 0, right: -0.4);
var result = TrajectoryAligner.Align(reference, session.Positions, antenna);
if (result.IsAligned)
{
    // New positions in the frame of the reference; the recorded ones are left as they are
    var aligned = result.Correction!.Apply(session.Positions);
    Console.WriteLine($"{result.East:0.00} m east, {result.North:0.00} m north (residual {result.Residual:0.00} m)");
}
else
{
    Console.WriteLine($"Not aligned: {result.Status}");
}
```

Save the correction next to the session rather than the corrected positions: it can then be replaced, by a manual
alignment or a better reference, or removed. A LapViz file keeps it in its manifest, the samples as recorded:

```csharp
file.SetPositionCorrection(result.Correction, source: "auto", reference: "genk@3");
var shown = file.GetPositionCorrection()?.Apply(positions) ?? positions;

// A phone: follow an error that moves during the session
var drifting = TrajectoryAligner.Align(reference, positions, options: new AlignmentOptions { EstimateDrift = true });
```

The format itself is described in [docs/lapviz-format.md](docs/lapviz-format.md). For a complete application (a lap timer
and a live timing client on the command line), see [samples/LapViz.Telemetry.CLI](samples/LapViz.Telemetry.CLI).

---

## Community

LapViz.Telemetry is more than just a library — it’s the foundation for building an **open ecosystem** around live motorsport timing.  

We encourage developers, track owners, and timekeepers worldwide to integrate with [OpenLiveTiming.com](https://openlivetiming.com) and help shape the future of accessible timing solutions.

- 🌐 [LapViz for developers](https://lapviz.com/developers) and [the LapViz apps](https://lapviz.com/apps)
- 💬 [Join our Discord Community](https://discord.gg/S6pnw2Dpa2)
- 🤝 Contribute by reading our [Contributing Guidelines](CONTRIBUTING.md)

---

## Code of Conduct

This project has adopted the [Contributor Covenant](CODE_OF_CONDUCT.md) to clarify expected behavior in our community.

---

## License

Copyright © Mengal SRL

`LapViz.Telemetry` is provided as-is under the MIT license.  
For more information, see [LICENSE](LICENSE).
