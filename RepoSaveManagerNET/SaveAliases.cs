using System.Text;

namespace RepoSaveManagerNET;

/// <summary>
/// Stores display names by slot filename so the game save and each backup share an alias.
/// </summary>
internal static class SaveAliases
{
    public const int MaxLength = 80;

    private static string AliasPath(string slot) => Path.Combine(
        SaveFiles.AppDataFolder, "Aliases",
        Path.GetFileNameWithoutExtension(slot) + ".txt");

    public static string? Get(string slot)
    {
        try
        {
            return File.ReadAllText(AliasPath(slot));
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public static void Set(string slot, string alias)
    {
        string path = AliasPath(slot);
        string text = alias.Trim();
        if (text.Length == 0)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        else
            SaveFiles.WriteAtomically(path, Encoding.UTF8.GetBytes(text));
    }
}
