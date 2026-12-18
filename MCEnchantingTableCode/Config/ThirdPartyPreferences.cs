using System.Text.Json;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

namespace MCEnchantingTable.MCEnchantingTableCode.Config;

internal sealed class ThirdPartyPreferences
{
    public bool Enabled { get; set; } = true;
    public int PerBookPercent { get; set; } = 4;
    public int Cap { get; set; } = 15;
    public int DecayPercent { get; set; } = 50;
    public Dictionary<string, bool> Sources { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, bool> EnabledModels { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Positions { get; } = new(StringComparer.Ordinal);

    internal ThirdPartySettings Snapshot() => new(Enabled, PerBookPercent / 100d, Cap, DecayPercent / 100d,
        Sources: new(Sources, StringComparer.Ordinal), Models: new(Positions, StringComparer.Ordinal))
        { EnabledModels = new(EnabledModels, StringComparer.Ordinal) };

    internal static void Set<T>(Dictionary<string, T> map, string key, T value, T defaultValue)
    {
        if (EqualityComparer<T>.Default.Equals(value, defaultValue)) map.Remove(key);
        else map[key] = value;
    }

    internal string Serialize() => JsonSerializer.Serialize(this);

    internal static ThirdPartyPreferences Read(string json, Action<string> warn)
    {
        var result = new ThirdPartyPreferences();
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { warn("Expected an object."); return result; }
            result.Enabled = ReadValue(root, nameof(Enabled), true, Boolean);
            result.PerBookPercent = ReadValue(root, nameof(PerBookPercent), 4, e => Integer(e, 100));
            result.Cap = ReadValue(root, nameof(Cap), 15, e => Integer(e, 999));
            result.DecayPercent = ReadValue(root, nameof(DecayPercent), 50, e => Integer(e, 100));
            ReadMap(nameof(Sources), result.Sources, true, Boolean);
            ReadMap(nameof(EnabledModels), result.EnabledModels, true, Boolean, preserveExplicit: true);
            ReadMap(nameof(Positions), result.Positions, 7, e => Integer(e, 7));

            void ReadMap<T>(string name, Dictionary<string,T> map, T fallback, Func<JsonElement,T?> parse,
                bool preserveExplicit = false) where T : struct
            {
                if (!root.TryGetProperty(name, out var values)) return;
                if (values.ValueKind != JsonValueKind.Object) { warn("Invalid map " + name); return; }
                foreach (var entry in values.EnumerateObject())
                {
                    if (!string.IsNullOrWhiteSpace(entry.Name) && parse(entry.Value) is T value)
                    {
                        if (preserveExplicit) map[entry.Name] = value;
                        else Set(map, entry.Name, value, fallback);
                    }
                    else warn("Invalid entry in " + name);
                }
            }
        }
        catch (JsonException) { warn("Invalid preference JSON."); }
        return result;

        T ReadValue<T>(JsonElement root, string name, T fallback, Func<JsonElement,T?> parse) where T : struct
        {
            if (!root.TryGetProperty(name, out var field)) return fallback;
            if (parse(field) is T value) return value;
            warn("Invalid value for " + name);
            return fallback;
        }
    }

    private static bool? Boolean(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    private static int? Integer(JsonElement value, int max) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number >= 0 && number <= max
            ? number : null;
}
