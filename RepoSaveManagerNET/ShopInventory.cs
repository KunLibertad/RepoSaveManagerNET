using System.Globalization;
using System.Text.Json.Nodes;

namespace RepoSaveManagerNET;

/// <summary>
/// Stages shop purchases in a save's JSON. The editor owns backup and disk writes.
/// </summary>
internal sealed class ShopInventory(JsonObject stats)
{
    private const string Purchased = "itemsPurchased";
    private const string PurchasedTotal = "itemsPurchasedTotal";
    private const string UpgradePurchases = "itemsUpgradesPurchased";
    private const string Instances = "item";
    private const string Batteries = "itemStatBattery";
    private const string BatteryUpgrades = "itemBatteryUpgrades";
    private const string RunStats = "runStats";
    private const string Charge = "chargingStationChargeTotal";
    private const string Crystal = "Item Power Crystal";

    public int? Quantity(ShopItem item) => ReadCount(Purchased, item.Key);

    public bool MatchesCatalog()
    {
        if (stats[Instances] is not JsonObject instances)
            return !stats.ContainsKey(Instances);

        foreach (var (name, value) in instances)
        {
            int separator = name.LastIndexOf('/');
            if (separator > 0 && ShopCatalog.Find(name[..separator]) is ShopItem item &&
                (value is not JsonValue index || !index.TryGetValue(out int number) || number != item.Index))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Returns the number that can be added, or null if the required save data is malformed.
    /// </summary>
    public int? Available(ShopItem item)
    {
        if (Quantity(item) is not int count || ReadCount(PurchasedTotal, item.Key) is not int total)
            return null;

        int available = Math.Min(item.MaxAmount - count, (item.PurchaseLimit ?? int.MaxValue) - total);
        if (item.Category == ShopCategory.Upgrades)
        {
            if (ReadCount(UpgradePurchases, item.Key) is not int upgrades)
                return null;

            available = Math.Min(available, int.MaxValue - upgrades);
        }

        if (item.Physical)
        {
            if (!IsMap(Instances) || !IsMap(Batteries) || !IsMap(BatteryUpgrades))
                return null;

            available = Math.Min(available, int.MaxValue - LastInstanceNumber(item));
        }

        if (item.Key == Crystal && ReadCount(RunStats, Charge) is null)
            return null;

        return Math.Max(0, available);
    }

    public bool TryAdd(ShopItem item, int quantity)
    {
        if (!MatchesCatalog() || quantity < 1 || Available(item) is not int available || quantity > available)
            return false;

        Increment(Purchased, item.Key, quantity);
        Increment(PurchasedTotal, item.Key, quantity);

        if (item.Category == ShopCategory.Upgrades)
            Increment(UpgradePurchases, item.Key, quantity);

        if (item.Key == Crystal)
        {
            // The shop applies crystals to the truck charger immediately.
            long currentCharge = ReadCount(RunStats, Charge)!.Value;
            GetOrCreate(RunStats)[Charge] = (int)Math.Min(100, currentCharge + 17 * quantity);
        }

        if (item.Physical)
        {
            int last = LastInstanceNumber(item);
            var instances = GetOrCreate(Instances);
            var batteries = GetOrCreate(Batteries);
            for (int added = 1; added <= quantity; added++)
            {
                string instance = item.Key + "/" + (last + added).ToString(CultureInfo.InvariantCulture);
                instances[instance] = item.Index;
                batteries[instance] = 100;
            }
        }

        return true;
    }

    private int LastInstanceNumber(ShopItem item)
    {
        // A removed item can leave per-instance battery data. Preserve it and pick a new suffix.
        string prefix = item.Key + "/";
        int last = 0;
        foreach (string group in new[] { Instances, Batteries, BatteryUpgrades })
        {
            if (stats[group] is not JsonObject entries)
                continue;

            foreach (var (key, _) in entries)
                if (key.StartsWith(prefix, StringComparison.Ordinal) &&
                    int.TryParse(key.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                    last = Math.Max(last, number);
        }

        return last;
    }

    private bool IsMap(string group) => !stats.ContainsKey(group) || stats[group] is JsonObject;

    private int? ReadCount(string group, string key)
    {
        if (stats[group] is not JsonObject entries)
            return stats.ContainsKey(group) ? null : 0;

        if (!entries.TryGetPropertyValue(key, out JsonNode? node))
            return 0;

        return node is JsonValue value && value.TryGetValue(out int count) && count >= 0 ? count : null;
    }

    private void Increment(string group, string key, int quantity)
    {
        int count = ReadCount(group, key)!.Value;
        GetOrCreate(group)[key] = count + quantity;
    }

    private JsonObject GetOrCreate(string group)
    {
        if (stats[group] is JsonObject entries)
            return entries;

        entries = new JsonObject();
        stats[group] = entries;
        return entries;
    }
}
