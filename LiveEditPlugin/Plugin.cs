using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace RepoSaveManagerNET;

/// <summary>
/// Receives desktop requests in Unity's update loop so game APIs run on the main thread.
/// </summary>
[BepInPlugin("com.kunlibertad.reposavemanager.liveedit", "RepoSaveManagerNET Live Edit", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private string? directory;
    private float nextPoll;
    private float nextCleanup;

    private void Awake()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            string path = LiveEditProtocol.DirectoryFor(process);
            Directory.CreateDirectory(path);
            directory = path;
        }
        catch (Exception error)
        {
            Logger.LogError(error);
        }
    }

    private void Update()
    {
        if (directory is null || Time.unscaledTime < nextPoll)
            return;

        nextPoll = Time.unscaledTime + 0.15f;
        try
        {
            foreach (string path in Directory.EnumerateFiles(directory, "request-*.json").Take(8))
                Reply(path);

            if (Time.unscaledTime < nextCleanup)
                return;

            nextCleanup = Time.unscaledTime + 30;
            foreach (string path in Directory.EnumerateFiles(directory, "response-*.json"))
                if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddMinutes(-1))
                    File.Delete(path);
        }
        catch (IOException)
        {
            // A request can disappear when the app times out or closes.
        }
        catch (UnauthorizedAccessException error)
        {
            Logger.LogError(error);
            directory = null;
        }
    }

    private void Reply(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        if (!Guid.TryParseExact(name.Substring("request-".Length), "N", out Guid id))
            return;

        string json;
        using (var request = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            if (request.Length > 4096)
            {
                File.Delete(path);
                return;
            }
            using var reader = new StreamReader(request);
            json = reader.ReadToEnd();
            // Claim the request before applying it. A response write failure cannot replay it.
            File.Delete(path);
        }

        LiveEditResponse response;
        try
        {
            var request = JsonConvert.DeserializeObject<LiveEditRequest>(json);
            if (request is null || request.Version != LiveEditProtocol.Version)
                response = new LiveEditResponse { Status = "Protocol" };
            else if (request.ExpiresAt < DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                return;
            else
                response = LiveGame.Handle(request);
        }
        catch (Exception error)
        {
            Logger.LogError(error);
            response = new LiveEditResponse { Status = "Error" };
        }

        string output = Path.Combine(directory!, $"response-{id:N}.json");
        string temporary = output + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonConvert.SerializeObject(response));
            File.Move(temporary, output);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
