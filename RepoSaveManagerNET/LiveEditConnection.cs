using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace RepoSaveManagerNET;

/// <summary>
/// Exchanges one request and response with the local game plugin. A timed-out edit has an unknown
/// outcome because the game may have applied it before the response arrived.
/// </summary>
internal static class LiveEditConnection
{
    public static async Task<LiveEditResponse> SendAsync(LiveEditRequest request, CancellationToken cancellationToken)
    {
        string? directory = FindBridge(out string status);
        if (directory is null)
            return new LiveEditResponse { Status = status };

        string id = Guid.NewGuid().ToString("N");
        string input = Path.Combine(directory, $"request-{id}.json");
        string output = Path.Combine(directory, $"response-{id}.json");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(LiveEditProtocol.RequestLifetimeMs + 500);
        request.ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + LiveEditProtocol.RequestLifetimeMs;
        SaveFiles.WriteAtomically(input, JsonSerializer.SerializeToUtf8Bytes(request), overwrite: false);
        try
        {
            while (!File.Exists(output))
                await Task.Delay(100, timeout.Token);

            using var file = new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return await JsonSerializer.DeserializeAsync<LiveEditResponse>(file, cancellationToken: timeout.Token)
                ?? new LiveEditResponse { Status = "Protocol" };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new LiveEditResponse { Status = string.IsNullOrEmpty(request.Kind) ? "Offline" : "UnknownResult" };
        }
        finally
        {
            // The game may have already consumed the request or may be responding as the dialog closes.
            RemoveExchangeFile(input);
            RemoveExchangeFile(output);
        }
    }

    private static string? FindBridge(out string status)
    {
        string? directory = null;
        status = "Offline";
        Process[] games = Process.GetProcessesByName("REPO");
        try
        {
            foreach (Process game in games)
            {
                string path;
                try
                {
                    path = LiveEditProtocol.DirectoryFor(game);
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception)
                {
                    continue;
                }

                if (!Directory.Exists(path))
                    continue;
                if (directory is not null)
                {
                    status = "Multiple";
                    return null;
                }
                directory = path;
            }
            return directory;
        }
        finally
        {
            foreach (Process game in games)
                game.Dispose();
        }
    }

    private static void RemoveExchangeFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A timed-out request expires in the plugin even if it cannot be deleted here.
        }
        catch (UnauthorizedAccessException)
        {
            // The plugin periodically removes orphaned responses.
        }
    }
}
