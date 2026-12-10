using System.Text.Json.Nodes;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

internal enum SaveFieldGroup
{
    Gameplay,
    Information,
    Technical
}

/// <summary>
/// Maps known ES3 paths to editor labels without changing the keys stored in the save.
/// </summary>
internal sealed record SaveFieldDisplay(string Name, string Description, SaveFieldGroup Group)
{
    private static readonly Dictionary<string, string> UpgradeNames = new(StringComparer.Ordinal)
    {
        ["playerUpgradeHealth"] = "HealthUpgrade",
        ["playerUpgradeStamina"] = "StaminaUpgrade",
        ["playerUpgradeSpeed"] = "SpeedUpgrade",
        ["playerUpgradeStrength"] = "StrengthUpgrade",
        ["playerUpgradeRange"] = "RangeUpgrade",
        ["playerUpgradeCrouchRest"] = "CrouchUpgrade",
        ["playerUpgradeExtraJump"] = "ExtraJumpUpgrade",
        ["playerUpgradeLaunch"] = "LaunchUpgrade",
        ["playerUpgradeTumbleClimb"] = "ClimbUpgrade",
        ["playerUpgradeTumbleWings"] = "WingsUpgrade",
        ["playerUpgradeMapPlayerCount"] = "MapUpgrade",
        ["playerUpgradeDeathHeadBattery"] = "HeadUpgrade",
        ["playerUpgradeThrow"] = "ThrowUpgrade"
    };

    public static SaveFieldDisplay Describe(string[] keys, string path, JsonObject? playerNames) => keys switch
    {
        ["teamName", "value"] => Create("Team", "TeamDesc", SaveFieldGroup.Information),
        ["teamNameChanged", "value"] => Create("TeamRenamed", "TeamRenamedDesc", SaveFieldGroup.Information),
        ["dateAndTime", "value"] => Create("SaveDate", "SaveDateDesc", SaveFieldGroup.Information),
        ["timePlayed", "value"] => Create("PlayTime", "PlayTimeDesc", SaveFieldGroup.Information),
        ["saveVersion", "value"] => Create("SaveVersion", "SaveVersionDesc", SaveFieldGroup.Technical),
        ["playerNames", "value", var id] =>
            Create("PlayerName", "PlayerNameDesc", SaveFieldGroup.Information, id),
        ["dictionaryOfDictionaries", "value", "runStats", "level"] =>
            Create("CurrentLevel", "CurrentLevelDesc"),
        ["dictionaryOfDictionaries", "value", "runStats", "currency"] => Create("Money", "MoneyDesc"),
        ["dictionaryOfDictionaries", "value", "runStats", "lives"] => Create("Lives", "LivesDesc"),
        ["dictionaryOfDictionaries", "value", "runStats", "chargingStationCharge"] =>
            Create("Crystals", "CrystalsDesc"),
        ["dictionaryOfDictionaries", "value", "runStats", "chargingStationChargeTotal"] =>
            Create("TruckCharge", "TruckChargeDesc"),
        ["dictionaryOfDictionaries", "value", "runStats", "totalHaul"] =>
            Create("Haul", "HaulDesc", SaveFieldGroup.Information),
        ["dictionaryOfDictionaries", "value", "runStats", "save level"] =>
            Create("Checkpoint", "CheckpointDesc", SaveFieldGroup.Technical),
        ["dictionaryOfDictionaries", "value", "playerHealth", var id] =>
            Create("CurrentHealth", "CurrentHealthDesc", detail: PlayerName(playerNames, id)),
        ["dictionaryOfDictionaries", "value", var stat, var id] when UpgradeNames.TryGetValue(stat, out string? name) =>
            Create(name, name + "Desc", detail: PlayerName(playerNames, id)),
        ["dictionaryOfDictionaries", "value", "itemsPurchased", var item] =>
            Create("Purchased", "PurchasedDesc", detail: ItemName(item)),
        ["dictionaryOfDictionaries", "value", "itemsPurchasedTotal", var item] =>
            Create("PurchasedTotal", "PurchasedTotalDesc", detail: ItemName(item)),
        ["dictionaryOfDictionaries", "value", "itemsUpgradesPurchased", var item] =>
            Create("UpgradePurchases", "UpgradePurchasesDesc", detail: ItemName(item)),
        ["dictionaryOfDictionaries", "value", "itemStatBattery", var item] =>
            Create("ItemBattery", "ItemBatteryDesc", detail: ItemCopyName(item)),
        ["dictionaryOfDictionaries", "value", "item", var item] =>
            Create("ItemId", "ItemIdDesc", SaveFieldGroup.Technical, ItemCopyName(item)),
        _ => new(path, T("UnknownDescription"), SaveFieldGroup.Technical)
    };

    private static SaveFieldDisplay Create(
        string name, string description, SaveFieldGroup group = SaveFieldGroup.Gameplay, string? detail = null) =>
        new(detail is null ? T(name) : Format("QualifiedField", T(name), detail), T(description), group);

    private static string PlayerName(JsonObject? players, string id) =>
        players?[id] is JsonValue value && value.TryGetValue<string>(out string? name)
            && !string.IsNullOrWhiteSpace(name) ? name : id;

    private static string ItemName(string key) =>
        ShopCatalog.Find(key)?.Name ?? (key.StartsWith("Item ", StringComparison.Ordinal) ? key[5..] : key);

    internal static string ItemCopyName(string key)
    {
        int separator = key.LastIndexOf('/');
        return separator > 0 && int.TryParse(key.AsSpan(separator + 1), out int copy)
            ? Format("CopyNumber", ItemName(key[..separator]), copy)
            : ItemName(key);
    }
}
