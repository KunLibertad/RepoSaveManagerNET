using System.Security.Cryptography;
using System.Threading.Channels;

namespace RepoSaveManagerNET;

/// <summary>
/// Keeps recent readable revisions of each game slot outside the game's save directory.
/// A single background worker serializes captures. Periodic scans cover missed file events.
/// </summary>
internal sealed class AutoBackupMonitor : IDisposable
{
    private const int PreviousRevisionsToKeep = 3;

    private readonly record struct FileStamp(long Length, DateTime LastWriteTimeUtc)
    {
        public static FileStamp? Read(string path)
        {
            var file = new FileInfo(path);
            return file.Exists ? new FileStamp(file.Length, file.LastWriteTimeUtc) : null;
        }
    }

    private readonly string gameFolder;
    private readonly string backupFolder;
    private readonly Channel<bool> changes = Channel.CreateBounded<bool>(1);
    private readonly object snapshotGate = new();
    private readonly Dictionary<string, (FileStamp Source, FileStamp? Backup)> captured = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private int resetWatcher;
    private int revision;
    private int disposed;
    private volatile bool hasErrors;

    public int Revision => Volatile.Read(ref revision);
    public bool HasErrors => hasErrors;

    public AutoBackupMonitor(string gameFolder, string backupFolder)
    {
        this.gameFolder = gameFolder;
        this.backupFolder = backupFolder;
        worker = Task.Run(WatchAsync);
    }

    private async Task WatchAsync()
    {
        CancellationToken cancellation = stop.Token;
        FileSystemWatcher? watcher = null;
        var previousPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool notified = true;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                if (Interlocked.Exchange(ref resetWatcher, 0) != 0 ||
                    (watcher is not null && !Directory.Exists(gameFolder)))
                {
                    watcher?.Dispose();
                    watcher = null;
                }
                watcher ??= TryWatch();

                try
                {
                    var paths = SaveFiles.GameSaves(gameFolder).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    bool changed = !paths.SetEquals(previousPaths);
                    foreach (string removed in previousPaths.Except(paths, StringComparer.OrdinalIgnoreCase))
                        captured.Remove(removed);
                    bool failed = false;
                    foreach (string path in paths)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        try
                        {
                            lock (snapshotGate)
                                changed |= Capture(path, notified);
                        }
                        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
                        {
                            // The game removed the slot during the scan. Keep its last snapshot.
                        }
                        catch (Exception error) when (SaveFiles.IsFileError(error))
                        {
                            failed = true;
                        }
                    }

                    previousPaths = paths;
                    hasErrors = failed;
                    if (changed)
                        Interlocked.Increment(ref revision);
                }
                catch (Exception error) when (SaveFiles.IsFileError(error))
                {
                    hasErrors = true;
                }

                using var nextScan = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                nextScan.CancelAfter(hasErrors ? TimeSpan.FromMilliseconds(500) : TimeSpan.FromSeconds(2));
                notified = false;
                try
                {
                    await changes.Reader.ReadAsync(nextScan.Token).ConfigureAwait(false);
                    notified = true;
                }
                catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
                {
                    // No notification arrived before the periodic scan.
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            watcher?.Dispose();
        }
    }

    /// <summary>
    /// Removes an automatic snapshot. Deleting the latest also suppresses recapture of that revision.
    /// </summary>
    public void DeleteSnapshot(string path)
    {
        string expected = SaveFiles.SlotPath(backupFolder, Path.GetFileName(path), SaveFiles.IsNested(path));
        if (!SaveFiles.IsSlot(path))
            throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

        lock (snapshotGate)
        {
            if (!string.Equals(path, expected, StringComparison.OrdinalIgnoreCase))
            {
                if (!SaveFiles.AutomaticHistory(backupFolder, Path.GetFileName(path))
                    .Contains(path, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException(UiLanguage.T("InvalidSlot"));

                SaveFiles.DeleteHistoricalBackup(path);
                return;
            }

            byte[] snapshot = SaveFiles.ReadShared(path, out _);
            SaveFiles.WriteAtomically(DeletedRevisionPath(path), SHA256.HashData(snapshot));
            File.Delete(path);
        }
    }

    private bool Capture(string path, bool notified)
    {
        string destination = SaveFiles.SlotPath(backupFolder, Path.GetFileName(path), SaveFiles.IsNested(path));
        FileStamp? backupStamp = FileStamp.Read(destination);
        // Poll metadata first to avoid opening unchanged game files between watcher events.
        if (!notified && captured.TryGetValue(path, out var prior)
            && prior.Backup == backupStamp && prior.Source == FileStamp.Read(path))
            return false;

        byte[] data = SaveFiles.ReadShared(path, out DateTime lastWriteTimeUtc);
        var source = new FileStamp(data.LongLength, lastWriteTimeUtc);
        byte[]? previous = null;
        DateTime previousTimeUtc = default;
        if (backupStamp is not null)
        {
            previous = SaveFiles.ReadShared(destination, out previousTimeUtc);
            if (previous.AsSpan().SequenceEqual(data))
            {
                captured[path] = (source, new FileStamp(previous.LongLength, previousTimeUtc));
                return false;
            }
        }
        else
        {
            string marker = DeletedRevisionPath(destination);
            if (File.Exists(marker) && File.ReadAllBytes(marker).AsSpan().SequenceEqual(SHA256.HashData(data)))
            {
                captured[path] = (source, null);
                return false;
            }
        }

        // Validate the exact bytes being copied so partial writes can't replace a readable snapshot.
        SaveDocument.FromBytes(data);
        if (previous is not null)
            Archive(destination, previous, previousTimeUtc);

        SaveFiles.WriteAtomically(destination, data, lastWriteTimeUtc: lastWriteTimeUtc);
        File.Delete(DeletedRevisionPath(destination));
        captured[path] = (source, source);
        return true;
    }

    private void Archive(string destination, byte[] data, DateTime lastWriteTimeUtc)
    {
        string name = Path.GetFileName(destination);
        string history = SaveFiles.AutomaticHistoryFolder(backupFolder, name);
        string revisionFolder = Path.Combine(history, Convert.ToHexString(SHA256.HashData(data)));
        string snapshot = SaveFiles.SlotPath(revisionFolder, name, SaveFiles.IsNested(destination));
        if (!File.Exists(snapshot))
            SaveFiles.WriteAtomically(snapshot, data, lastWriteTimeUtc: lastWriteTimeUtc);

        // Always retain the revision being replaced, including when the user restored an older save.
        foreach (string expired in SaveFiles.AutomaticHistory(backupFolder, name)
            .Where(path => !string.Equals(path, snapshot, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetCreationTimeUtc)
            .Skip(PreviousRevisionsToKeep - 1))
            SaveFiles.DeleteHistoricalBackup(expired);
    }

    private static string DeletedRevisionPath(string path) => Path.ChangeExtension(path, ".deleted");

    private FileSystemWatcher? TryWatch()
    {
        if (!Directory.Exists(gameFolder))
            return null;

        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(gameFolder)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                    NotifyFilters.LastWrite | NotifyFilters.Size
            };
            watcher.Changed += OnChange;
            watcher.Created += OnChange;
            watcher.Deleted += OnChange;
            watcher.Renamed += OnChange;
            watcher.Error += (_, _) =>
            {
                Interlocked.Exchange(ref resetWatcher, 1);
                changes.Writer.TryWrite(true);
            };
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception error) when (SaveFiles.IsFileError(error) || error is ArgumentException)
        {
            watcher?.Dispose();
            return null;
        }
    }

    private void OnChange(object sender, FileSystemEventArgs change)
    {
        if (IsSavePath(change.FullPath) ||
            (change is RenamedEventArgs renamed && IsSavePath(renamed.OldFullPath)))
            changes.Writer.TryWrite(true);
    }

    private static bool IsSavePath(string path) => SaveFiles.IsSlot(path) || SaveFiles.IsSlot(path + ".es3");

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        stop.Cancel();
        _ = worker.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }
}
