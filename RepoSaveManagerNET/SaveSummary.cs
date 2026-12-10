using System.Text.Json.Nodes;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

/// <summary>
/// Builds a tooltip from fields present in the selected save. Older saves may omit some statistics.
/// </summary>
internal static class SaveSummary
{
    public static string Tooltip(SaveDocument document, string path)
    {
        List<string> lines = [];
        Add(lines, "Team", document.Value("teamName"));
        Add(lines, "Level", document.Stats?["level"]);
        Add(lines, "Money", document.Stats?["currency"]);
        Add(lines, "Haul", document.Stats?["totalHaul"]);
        Add(lines, "TruckCharge", document.Stats?["chargingStationChargeTotal"], "%");

        if (document.StatGroup("playerHealth") is { Count: > 0 } health)
        {
            var names = document.Value("playerNames") as JsonObject;
            string players = string.Join(", ", health.Select(player =>
                $"{names?[player.Key]?.ToString() ?? player.Key} ({player.Value})"));
            lines.Add(Format("QualifiedField", T("CurrentHealth"), players));
        }

        if (document.StatGroup("itemStatBattery") is { Count: > 0 } batteries)
        {
            string charges = string.Join(", ", batteries.Select(item => item.Value).OfType<JsonValue>()
                .Select(value => value.TryGetValue<int>(out int charge) ? (int?)charge : null)
                .OfType<int>().Order().GroupBy(charge => charge)
                .Select(group => group.Count() == 1 ? $"{group.Key}%" : $"{group.Count()} × {group.Key}%"));
            if (charges.Length > 0)
                lines.Add(Format("QualifiedField", T("ItemBattery"), charges));
        }

        lines.Add(path);
        return string.Join(Environment.NewLine, lines);
    }

    private static void Add(List<string> lines, string label, JsonNode? value, string suffix = "")
    {
        if (value is JsonValue scalar && !string.IsNullOrWhiteSpace(scalar.ToString()))
            lines.Add(Format("QualifiedField", T(label), scalar.ToString() + suffix));
    }
}
