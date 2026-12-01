using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace LapViz.Telemetry.CLI.Commands;
public sealed class LaptimerSettings : CommandSettings
{
    public const string DefaultCircuitsFile = "circuits.json";

    /// <summary>Where to download the open LapViz circuit data.</summary>
    public const string CircuitsDownloadUrl = "https://raw.githubusercontent.com/lapviz/LapViz.Circuits/main/data/circuits.json";

    [CommandOption("--input|-i")]
    [Description("Path of the session file to replay as a race. If not set, simulator is used.")]
    public string? SessionFile { get; init; }

    [CommandOption("--circuits <PATH>")]
    [Description("Path of the circuits file (data/circuits.json of https://github.com/lapviz/LapViz.Circuits). "
        + "Defaults to circuits.json in the current directory.")]
    [DefaultValue(DefaultCircuitsFile)]
    public string CircuitsFile { get; init; } = DefaultCircuitsFile;

    [CommandOption("--session-id|-s")]
    [Description("Sets the session ID for live timing.")]
    public string? SessionId { get; init; }

    [CommandOption("--device-id|-d")]
    [Description("Sets the device ID for live timing.")]
    [DefaultValue("Default")]
    public string? DeviceId { get; init; }

    [CommandOption("--create|-c")]
    [Description("Specify if a session must be created.")]
    public bool CreateSession { get; init; }

    [CommandOption("--hub|-h")]
    [Description("LiveTiming hub URL, for example https://lapviz.com/lt")]
    public string Hub { get; init; } = "https://lapviz.com/lt";

    public override ValidationResult Validate()
    {
        if (!File.Exists(CircuitsFile))
        {
            return ValidationResult.Error(
                $"Circuits file not found: {Path.GetFullPath(CircuitsFile)}. Download the open LapViz circuit data "
                + $"from {CircuitsDownloadUrl} (see https://github.com/lapviz/LapViz.Circuits) and save it as "
                + $"{DefaultCircuitsFile} in the current directory, or pass its path with --circuits.");
        }

        return ValidationResult.Success();
    }
}
