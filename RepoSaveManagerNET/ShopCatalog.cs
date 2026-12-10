using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

internal enum ShopCategory { Weapons, Explosives, Equipment, Transport, Supplies, Upgrades }

internal sealed record ShopItem(
    string Key, string NameKey, ShopCategory Category, int Index, int MaxAmount,
    bool Physical = true, int? PurchaseLimit = null)
{
    public string Name => T(NameKey);
    public string Description => T(NameKey + (Category == ShopCategory.Upgrades ? "Desc" : "Effect"));
}

/// <summary>
/// Catalog metadata from the Steam build of R.E.P.O. v0.5.4. The index is the
/// position in the game's item dictionary, which may change between builds.
/// </summary>
internal static class ShopCatalog
{
    public const string Version = "v0.5.4";
    private const string SteamBuild = "26893562";

    public static IReadOnlyList<ShopItem> Items { get; } =
    [
        new("Item Cart Cannon", "CartCannon", ShopCategory.Weapons, 0, 1),
        new("Item Cart Laser", "CartLaser", ShopCategory.Weapons, 1, 1),
        new("Item Cart Medium", "MediumCart", ShopCategory.Transport, 2, 4),
        new("Item Cart Small", "PocketCart", ShopCategory.Transport, 3, 2),
        new("Item Drone Battery", "RechargeDrone", ShopCategory.Equipment, 4, 1),
        new("Item Drone Feather", "FeatherDrone", ShopCategory.Equipment, 5, 1),
        new("Item Drone Indestructible", "IndestructibleDrone", ShopCategory.Equipment, 6, 1),
        new("Item Drone Torque", "RollDrone", ShopCategory.Equipment, 7, 1),
        new("Item Drone Zero Gravity", "ZeroGravityDrone", ShopCategory.Equipment, 8, 1),
        new("Item Duck Bucket", "DuckBucket", ShopCategory.Equipment, 9, 1),
        new("Item Extraction Tracker", "ExtractionTracker", ShopCategory.Equipment, 10, 1),
        new("Item Grenade Duct Taped", "TapedGrenades", ShopCategory.Explosives, 11, 3),
        new("Item Grenade Explosive", "ExplosiveGrenade", ShopCategory.Explosives, 12, 3),
        new("Item Grenade Human", "HumanGrenade", ShopCategory.Explosives, 13, 3),
        new("Item Grenade Shockwave", "ShockwaveGrenade", ShopCategory.Explosives, 14, 3),
        new("Item Grenade Stun", "StunGrenade", ShopCategory.Explosives, 15, 3),
        new("Item Gun Handgun", "Handgun", ShopCategory.Weapons, 16, 1),
        new("Item Gun Laser", "PhotonBlaster", ShopCategory.Weapons, 17, 1),
        new("Item Gun Revolver", "HumanGun", ShopCategory.Weapons, 18, 1),
        new("Item Gun Shockwave", "PulsePistol", ShopCategory.Weapons, 19, 1),
        new("Item Gun Shotgun", "Shotgun", ShopCategory.Weapons, 20, 1),
        new("Item Gun Stun", "Boltzap", ShopCategory.Weapons, 21, 1),
        new("Item Gun Tranq", "TranqGun", ShopCategory.Weapons, 22, 1),
        new("Item Health Pack Large", "LargeHealthPack", ShopCategory.Supplies, 23, 3),
        new("Item Health Pack Medium", "MediumHealthPack", ShopCategory.Supplies, 24, 3),
        new("Item Health Pack Small", "SmallHealthPack", ShopCategory.Supplies, 25, 3),
        new("Item Leaf Blower", "LeafBlower", ShopCategory.Equipment, 26, 1),
        new("Item Melee Baseball Bat", "BaseballBat", ShopCategory.Weapons, 27, 1),
        new("Item Melee Frying Pan", "FryingPan", ShopCategory.Weapons, 28, 1),
        new("Item Melee Inflatable Hammer", "InflatableHammer", ShopCategory.Weapons, 29, 1),
        new("Item Melee Sledge Hammer", "SledgeHammer", ShopCategory.Weapons, 30, 1),
        new("Item Melee Stun Baton", "Prodzap", ShopCategory.Weapons, 31, 1),
        new("Item Melee Sword", "Sword", ShopCategory.Weapons, 32, 1),
        new("Item Melee Whip", "AdventureCable", ShopCategory.Weapons, 33, 1),
        new("Item Mine Explosive", "ExplosiveMine", ShopCategory.Explosives, 34, 3),
        new("Item Mine Shockwave", "ShockwaveMine", ShopCategory.Explosives, 35, 3),
        new("Item Mine Stun", "Trapzap", ShopCategory.Explosives, 36, 3),
        new("Item Orb Battery", "RechargeOrb", ShopCategory.Equipment, 37, 1),
        new("Item Orb Zero Gravity", "ZeroGravityOrb", ShopCategory.Equipment, 38, 1),
        new("Item Phase Bridge", "PhaseBridge", ShopCategory.Equipment, 39, 1),
        new("Item Power Crystal", "PowerCrystal", ShopCategory.Supplies, 40, 10, Physical: false),
        new("Item ReviveItem", "Defibro", ShopCategory.Supplies, 41, 1),
        new("Item Rubber Duck", "RubberDuck", ShopCategory.Equipment, 42, 1),
        new("Item Staff Torque", "RollStaff", ShopCategory.Equipment, 43, 1),
        new("Item Staff Void", "VoidStaff", ShopCategory.Equipment, 44, 1),
        new("Item Staff Zero Gravity", "ZeroGravityStaff", ShopCategory.Equipment, 45, 1),
        new("Item Upgrade Death Head Battery", "HeadUpgrade", ShopCategory.Upgrades, 46, 10),
        new("Item Upgrade Map Player Count", "MapUpgrade", ShopCategory.Upgrades, 47, 1, PurchaseLimit: 1),
        new("Item Upgrade Player Crouch Rest", "CrouchUpgrade", ShopCategory.Upgrades, 48, 10),
        new("Item Upgrade Player Energy", "StaminaUpgrade", ShopCategory.Upgrades, 49, 10),
        new("Item Upgrade Player Extra Jump", "ExtraJumpUpgrade", ShopCategory.Upgrades, 50, 10),
        new("Item Upgrade Player Grab Range", "RangeUpgrade", ShopCategory.Upgrades, 51, 10),
        new("Item Upgrade Player Grab Strength", "StrengthUpgrade", ShopCategory.Upgrades, 52, 10),
        new("Item Upgrade Player Health", "HealthUpgrade", ShopCategory.Upgrades, 53, 10),
        new("Item Upgrade Player Sprint Speed", "SpeedUpgrade", ShopCategory.Upgrades, 54, 10),
        new("Item Upgrade Player Tumble Climb", "ClimbUpgrade", ShopCategory.Upgrades, 55, 10),
        new("Item Upgrade Player Tumble Launch", "LaunchUpgrade", ShopCategory.Upgrades, 56, 10),
        new("Item Upgrade Player Tumble Wings", "WingsUpgrade", ShopCategory.Upgrades, 57, 10),
        new("Item Valuable Tracker", "ValuableTracker", ShopCategory.Equipment, 58, 1),
        new("Item Vehicle Semiscooter Small", "Scout", ShopCategory.Transport, 59, 2),
        new("Item Vehicle Semiscooter", "Hauler", ShopCategory.Transport, 60, 1),
        new("Item WalkieTalkieBox", "Walkies", ShopCategory.Equipment, 61, 2),
    ];

    private static readonly Dictionary<string, ShopItem> ByKey =
        Items.ToDictionary(item => item.Key, StringComparer.Ordinal);

    public static ShopItem? Find(string key) => ByKey.GetValueOrDefault(key);

    public static bool InstalledBuildMatches()
    {
        string defaultSteam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        string? registeredSteam = ReadSteamPath();

        return new[] { registeredSteam, defaultSteam }
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(Libraries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Any(HasMatchingBuild);
    }

    private static string? ReadSteamPath()
    {
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private static IEnumerable<string> Libraries(string steamRoot)
    {
        yield return steamRoot;
        string? config = ReadText(Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf"));
        if (config is null)
            yield break;

        foreach (Match entry in Regex.Matches(config, """(?m)^\s*"path"\s*"([^"]+)"\s*$"""))
            yield return entry.Groups[1].Value.Replace(@"\\", @"\");
    }

    private static bool HasMatchingBuild(string library)
    {
        string? manifest = ReadText(Path.Combine(library, "steamapps", "appmanifest_3241660.acf"));
        return manifest is not null
            && Regex.Match(manifest, """(?m)^\s*"buildid"\s*"([0-9]+)"\s*$""").Groups[1].Value == SteamBuild;
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
