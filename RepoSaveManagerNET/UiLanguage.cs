using System.Globalization;
using System.Resources;

namespace RepoSaveManagerNET;

/// <summary>
/// Looks up UI strings in the Strings resource files and stores the user's language preference.
/// </summary>
internal static class UiLanguage
{
    private static readonly ResourceManager Strings = new("RepoSaveManagerNET.Strings", typeof(UiLanguage).Assembly);
    private static readonly string PreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RepoSaveManagerNET", "language.txt");

    // Show each language in its own script so users can find it from any current locale.
    public static IReadOnlyList<(string Code, string Name)> Options { get; } =
    [
        ("es-MX", "Español"),
        ("en-US", "English"),
        ("ja-JP", "日本語"),
        ("ru-RU", "Русский"),
        ("de-DE", "Deutsch"),
        ("sv-SE", "Svenska"),
        ("zh-CN", "简体中文")
    ];

    // Use the selected culture for UI formatting. Save data still uses JSON formatting.
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo(Options[0].Code);

    public static void Load()
    {
        try
        {
            string saved = File.ReadAllText(PreferencePath).Trim();
            if (Options.Any(option => option.Code == saved))
                Culture = CultureInfo.GetCultureInfo(saved);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Use Spanish when there is no readable preference.
        }
    }

    public static void Select(string code)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath)!);
        File.WriteAllText(PreferencePath, code);
        Culture = CultureInfo.GetCultureInfo(code);
    }

    public static string T(string key) =>
        Strings.GetString(key, Culture) ?? throw new MissingManifestResourceException(key);

    public static string Format(string key, params object[] values) =>
        string.Format(Culture, T(key), values);
}
