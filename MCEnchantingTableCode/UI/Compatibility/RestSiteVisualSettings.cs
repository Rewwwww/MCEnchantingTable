using Godot;

namespace MCEnchantingTable.MCEnchantingTableCode.UI.Compatibility;

internal static class RestSiteVisualSettings
{
    private const string Path = "user://mod_configs/MCEnchantingTable.Visual.cfg";
    private const string Section = "rest_site";
    private const string Key = "adaptive_layout";

    internal static bool Enabled { get; private set; } = Load();

    private static bool Load()
    {
        var config = new ConfigFile();
        Error error = config.Load(Path);
        if (error == Error.FileNotFound) return true;
        if (error != Error.Ok)
        {
            MainFile.Logger.Warn($"[Rest layout] Could not read visual settings: {error}.");
            return true;
        }

        Variant value = config.GetValue(Section, Key, true);
        if (value.VariantType == Variant.Type.Bool) return value.AsBool();
        MainFile.Logger.Warn("[Rest layout] Invalid visual setting; using default.");
        return true;
    }

    internal static void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        var config = new ConfigFile();
        config.SetValue(Section, Key, enabled);
        Error error = config.Save(Path);
        if (error != Error.Ok)
            MainFile.Logger.Warn($"[Rest layout] Could not save visual settings: {error}.");
    }
}
