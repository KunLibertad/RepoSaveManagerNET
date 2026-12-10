using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RepoSaveManagerNET;

/// <summary>
/// Locates game saves and snapshots and handles writes to their on-disk layouts.
/// </summary>
internal static partial class SaveFiles
{
    // A Windows rename can fail if this process still has the destination open.
    private static readonly object SharedFileAccess = new();

    // Serialize automatic snapshot deletion with capture and history rotation.
    internal static object AutomaticBackupAccess { get; } = new();

    public static string GameFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData", "LocalLow", "semiwork", "Repo", "saves");

    public static string AppDataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RepoSaveManagerNET");

    public static string BackupFolder { get; } = Path.Combine(AppDataFolder, "Backups");

    public static string AutoBackupFolder { get; } = Path.Combine(AppDataFolder, "AutomaticBackups");

    /// <summary>
    /// Finds slot files stored directly in the supplied directory or in a subfolder named after the slot.
    /// </summary>
    public static IEnumerable<string> GameSaves(string folder)
    {
        if (!Directory.Exists(folder))
            yield break;

        foreach (string path in Directory.EnumerateFiles(folder, "REPO_SAVE_*.es3"))
            if (IsSlot(path))
                yield return path;

        foreach (string directory in Directory.EnumerateDirectories(folder, "REPO_SAVE_*"))
        {
            string path = Path.Combine(directory, Path.GetFileName(directory) + ".es3");
            if (IsSlot(path) && File.Exists(path))
                yield return path;
        }
    }

    public static IEnumerable<string> Backups() => Directory.Exists(BackupFolder)
        ? Directory.EnumerateDirectories(BackupFolder).SelectMany(GameSaves)
        : [];

    public static IEnumerable<string> AutomaticBackups(string folder) =>
        GameSaves(folder).Concat(AutomaticHistory(folder));

    /// <summary>
    /// Enumerates prior revisions under History/&lt;slot&gt;/&lt;content hash&gt;, preserving the original slot layout.
    /// </summary>
    public static IEnumerable<string> AutomaticHistory(string folder, string? slotName = null)
    {
        string history = Path.Combine(folder, "History");
        if (slotName is not null)
            return HistoryForSlot(AutomaticHistoryFolder(folder, slotName));

        return Directory.Exists(history)
            ? Directory.EnumerateDirectories(history).SelectMany(HistoryForSlot)
            : [];
    }

    private static IEnumerable<string> HistoryForSlot(string folder) => Directory.Exists(folder)
        ? Directory.EnumerateDirectories(folder).SelectMany(GameSaves)
        : [];

    public static string AutomaticHistoryFolder(string folder, string slotName) =>
        Path.Combine(folder, "History", Path.GetFileNameWithoutExtension(slotName));

    internal static string DeletedRevisionPath(string path) => Path.ChangeExtension(path, ".deleted");

    /// <summary>
    /// Deletes a snapshot even when monitoring is disabled. A deleted latest revision stays suppressed
    /// until the game save contents change.
    /// </summary>
    public static void DeleteAutomaticBackup(string backupFolder, string path)
    {
        if (!IsSlot(path))
            throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

        string name = Path.GetFileName(path);
        string latest = SlotPath(backupFolder, name, IsNested(path));
        lock (AutomaticBackupAccess)
        {
            if (string.Equals(path, latest, StringComparison.OrdinalIgnoreCase))
            {
                byte[] snapshot = ReadShared(path, out _);
                WriteAtomically(DeletedRevisionPath(path), SHA256.HashData(snapshot));
                File.Delete(path);
                return;
            }

            if (!AutomaticHistory(backupFolder, name).Contains(path, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

            DeleteHistoricalBackup(path);
        }
    }

    public static void DeleteHistoricalBackup(string path)
    {
        File.Delete(path);
        string directory = Path.GetDirectoryName(path)!;
        if (IsNested(path))
        {
            DeleteEmptyDirectory(directory);
            directory = Path.GetDirectoryName(directory)!;
        }
        DeleteEmptyDirectory(directory);
    }

    private static void DeleteEmptyDirectory(string directory)
    {
        if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            Directory.Delete(directory);
    }

    /// <summary>
    /// Removes a game slot and the numbered recovery copies R.E.P.O. keeps beside it.
    /// </summary>
    public static void DeleteGameSlot(string path)
    {
        if (!IsSlot(path))
            throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

        string directory = Path.GetDirectoryName(path)!;
        string prefix = Path.GetFileNameWithoutExtension(path) + "_BACKUP";

        // Remove recovery copies first so a failure leaves the main slot available.
        if (Directory.Exists(directory))
        {
            foreach (string backup in Directory.GetFiles(directory, prefix + "*.es3"))
            {
                string name = Path.GetFileNameWithoutExtension(backup);
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    name.Length > prefix.Length && name[prefix.Length..].All(char.IsAsciiDigit))
                    File.Delete(backup);
            }
        }

        File.Delete(path);
    }

    /// <summary>
    /// Copies a slot into its own snapshot directory while preserving its original layout.
    /// </summary>
    public static void Backup(string path, bool nested)
        => Backup(path, nested, BackupFolder);

    private static void Backup(string path, bool nested, string backupFolder)
    {
        if (!IsSlot(path))
            throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

        string snapshot = Path.Combine(backupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        string destination = SlotPath(snapshot, Path.GetFileName(path), nested);
        WriteAtomically(destination, File.ReadAllBytes(path), overwrite: false);
    }

    /// <summary>
    /// Validates a snapshot, then restores it to the matching slot layout.
    /// </summary>
    public static void Restore(string snapshot, string gameFolder, string backupFolder)
    {
        byte[] data = ReadShared(snapshot, out _);
        SaveDocument.FromBytes(data);

        string name = Path.GetFileName(snapshot);
        string destination = SlotPath(gameFolder, name, IsNested(snapshot));
        string otherLayout = SlotPath(gameFolder, name, !IsNested(snapshot));
        // Restore over a live slot stored in the other layout to avoid creating a duplicate.
        if (!File.Exists(destination) && File.Exists(otherLayout))
            destination = otherLayout;

        if (File.Exists(destination))
            Backup(destination, IsNested(destination), backupFolder);
        WriteAtomically(destination, data);
    }

    public static string SlotPath(string folder, string name, bool nested) => nested
        ? Path.Combine(folder, Path.GetFileNameWithoutExtension(name), name)
        : Path.Combine(folder, name);

    public static bool IsNested(string path) => string.Equals(
        Path.GetFileName(Path.GetDirectoryName(path)), Path.GetFileNameWithoutExtension(path),
        StringComparison.OrdinalIgnoreCase);

    public static bool IsSlot(string path) => SlotPattern().IsMatch(Path.GetFileName(path));

    internal static bool IsFileError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException
            or CryptographicException or JsonException;

    internal static byte[] ReadShared(string path, out DateTime lastWriteTimeUtc)
    {
        // Allow the game to keep writing, renaming or deleting the file while we capture it.
        using var buffer = new MemoryStream();
        lock (SharedFileAccess)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            file.CopyTo(buffer);
            lastWriteTimeUtc = File.GetLastWriteTimeUtc(file.SafeFileHandle);
        }
        return buffer.ToArray();
    }

    /// <summary>
    /// Writes the complete contents to a temporary sibling file before moving it into place.
    /// </summary>
    public static void WriteAtomically(string path, byte[] data, bool overwrite = true, DateTime? lastWriteTimeUtc = null)
    {
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporary, data);
            if (lastWriteTimeUtc is DateTime timestamp)
                File.SetLastWriteTimeUtc(temporary, timestamp);
            lock (SharedFileAccess)
                File.Move(temporary, path, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    // Slot names use the REPO_SAVE_ prefix and a timestamp such as 2026_12_09_14_30_00.
    [GeneratedRegex(@"^REPO_SAVE_[0-9]{4}(_[0-9]{2}){5}\.es3$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SlotPattern();
}
