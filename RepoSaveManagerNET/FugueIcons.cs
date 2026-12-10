namespace RepoSaveManagerNET;

/// <summary>
/// Loads embedded Fugue icons once and shares them across the main window and editor.
/// </summary>
internal static class FugueIcons
{
    private static readonly Dictionary<string, Image> Images = new();

    public static Image Get(string name)
    {
        if (Images.TryGetValue(name, out Image? image))
            return image;

        using Stream stream = typeof(FugueIcons).Assembly.GetManifestResourceStream(
            $"RepoSaveManagerNET.icons.{name}.png")!;
        using var bitmap = new Bitmap(stream);
        // The copy stays usable after the resource stream is closed.
        image = new Bitmap(bitmap);
        Images.Add(name, image);
        return image;
    }
}
