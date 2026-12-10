using System.Text;

namespace RepoSaveManagerNET;

/// <summary>
/// Stores the local opt-in for monitoring. A missing or unreadable preference leaves monitoring disabled.
/// </summary>
internal static class AutoBackupPreference
{
    private static readonly string PathToPreference = Path.Combine(SaveFiles.AppDataFolder, "auto-backup.txt");

    public static bool Load()
    {
        try
        {
            return bool.TryParse(File.ReadAllText(PathToPreference), out bool enabled) && enabled;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Save(bool enabled) =>
        SaveFiles.WriteAtomically(PathToPreference, Encoding.UTF8.GetBytes(enabled.ToString()));
}
