using System;
using System.Diagnostics;
using System.IO;

namespace RepoSaveManagerNET;

/// <summary>
/// Defines the file exchange shared by the desktop app and the game plugin.
/// </summary>
internal static class LiveEditProtocol
{
    public const int Version = 1;
    public const int RequestLifetimeMs = 3000;

    // Include the start time so a reused PID cannot point the app to a previous run's files.
    public static string DirectoryFor(Process game) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RepoSaveManagerNET", "LiveEdit", $"{game.Id}-{game.StartTime.ToUniversalTime().Ticks}");
}

internal sealed class LiveEditRequest
{
    public int Version { get; set; } = LiveEditProtocol.Version;

    // The plugin compares this Unix timestamp in milliseconds before applying a request.
    public long ExpiresAt { get; set; }

    // Edits echo the context from the snapshot, which binds them to the current game session and level.
    public string Context { get; set; } = "";

    // An empty kind requests a snapshot. Edits identify a target by kind and ID.
    public string Kind { get; set; } = "";
    public string Id { get; set; } = "";
    public int Value { get; set; }
}

internal sealed class LiveEditResponse
{
    public string Status { get; set; } = "";
    public string Context { get; set; } = "";
    public string Slot { get; set; } = "";
    public LiveEditValue[] Values { get; set; } = Array.Empty<LiveEditValue>();
}

internal sealed class LiveEditValue
{
    public string Kind { get; set; } = "";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Value { get; set; }
    public int Minimum { get; set; }
    public int Maximum { get; set; }
}
