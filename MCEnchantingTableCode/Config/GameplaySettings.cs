using BaseLib.Config;
using Godot;

namespace MCEnchantingTable.MCEnchantingTableCode.Config;

/// <summary>One BaseLib registration and the original MCEnchantingTable.cfg file.</summary>
public sealed class GameplaySettings : SimpleModConfig
{
    private static GameplayConfig _local = DefaultSettingsFactory.CreateDefaultConfig();
    private static GameplayConfig? _activeSession;
    private static readonly Dictionary<string, int> LegacyValues = [];
    private static bool _loadedUnified;
    public static GameplayConfig Current => _activeSession ?? _local;
    internal static GameplayConfig LocalCurrent => _local;
    [ConfigIgnore] public static int Revision { get; private set; }

    // BaseLib 3.4.5 persists properties through TypeConverter strings, not nested JSON.
    // A single JSON string preserves its existing atomic .cfg writer and save lifecycle.
    [ConfigHideInUI]
    public static string GameplayJson
    {
        get => SerializeLocalGameplaySettings();
        set
        {
            _local = GameplayConfigCodec.Load(value, DefaultSettingsFactory.CreateDefaultConfig(),
                message => MainFile.Logger.Warn("Gameplay config: " + message));
            _loadedUnified = true;
            Revision++;
        }
    }

    internal static ThirdPartyPreferences LocalThirdParty { get; private set; } = new();

    [ConfigHideInUI]
    public static string ThirdPartyJson
    {
        get => LocalThirdParty.Serialize();
        set => LocalThirdParty = ThirdPartyPreferences.Read(value,
            message => MainFile.Logger.Warn("Third-party preferences: " + message));
    }

    internal void EditThirdParty(Action<ThirdPartyPreferences> edit)
    {
        edit(LocalThirdParty);
        Changed();
        Save();
    }

    public GameplaySettings()
    {
        // base.Init has already loaded old property names, if present.
        if (!_loadedUnified)
        {
            string path = Assets.MCEnchantingTableAssets.ConfigAssets.EnchantmentConfigPath;
            if (Godot.FileAccess.FileExists(path))
                _local = GameplayConfigCodec.Load(Godot.FileAccess.GetFileAsString(path),
                    DefaultSettingsFactory.CreateDefaultConfig(), message => MainFile.Logger.Warn("Gameplay migration: " + message));
            foreach ((string name, int value) in LegacyValues)
                typeof(BookGainSettings).GetProperty(name)!.SetValue(_local.BookGain, value);
            _local = GameplayConfigCodec.Load(SerializeLocalGameplaySettings(), DefaultSettingsFactory.CreateDefaultConfig());
            Revision++;
        }
        LegacyValues.Clear();
        // Legacy aliases are read once, never written back as a parallel configuration.
        ConfigProperties.RemoveAll(property => property.Name is not (nameof(GameplayJson) or nameof(ThirdPartyJson)));
        Save();
    }

    public override bool VisibleInModList() => true;

    public override void SetupConfigUI(Control optionContainer)
    {
        UnifiedSettingsUi.Build(this, optionContainer);
        SetupFocusNeighbors(optionContainer);
    }

    internal BaseLib.Config.UI.NConfigCollapsibleSection CreateSettingsSection(bool collapsed) =>
        CreateCollapsibleSection("ConfigTitle", collapsedByDefault: collapsed);

    internal Control CreateSettingsButton(string label, Action pressed) => CreateRawButtonControl(label, pressed);

    internal BaseLib.Config.UI.NConfigOptionRow CreateSettingsRow(string name, Control label, Control setting) =>
        new(ModPrefix, name, label, setting);

    internal Control CreateSettingsDivider() => CreateDividerControl();

    internal void Edit(Action<GameplayConfig> edit)
    {
        edit(_local);
        Revision++;
        Changed();
        Save();
    }

    internal void ResetAll()
    {
        LocalThirdParty = new();
        _local = DefaultSettingsFactory.CreateDefaultConfig();
        Revision++;
        Changed();
        Save();
        ConfigReloaded();
    }

    protected override void RestoreDefaultsNoConfirm() => ResetAll();

    public static string SerializeGameplaySettings() => GameplayConfigCodec.SerializeGameplaySettings(Current);
    public static string SerializeLocalGameplaySettings() => GameplayConfigCodec.SerializeGameplaySettings(_local);
    public static string GetGameplayConfigFingerprint() => GameplayConfigCodec.GetGameplayConfigFingerprint(Current);

    internal static void ActivateSession(string json, string source)
    {
        _activeSession = GameplayConfigCodec.Load(json, DefaultSettingsFactory.CreateDefaultConfig(),
            message => MainFile.Logger.Warn("Host gameplay config: " + message));
        Revision++;
        MainFile.Logger.Info($"[Config MP] ActiveSessionConfig source={source} fingerprint={GetGameplayConfigFingerprint()}.");
    }

    internal static void ActivateSessionFromLocal(string source) =>
        ActivateSession(SerializeLocalGameplaySettings(), source);

    internal static void ClearActiveSession()
    {
        if (_activeSession is null) return;
        _activeSession = null;
        Revision++;
        MainFile.Logger.Info($"[Config MP] ActiveSessionConfig source=Local fingerprint={GetGameplayConfigFingerprint()}.");
    }

    [ConfigHideInUI] public static int Act1NormalCombatsPerReward { get => _local.BookGain.Act1NormalCombatsPerReward; set => LegacyValues[nameof(Act1NormalCombatsPerReward)] = value; }
    [ConfigHideInUI] public static int Act2NormalCombatsPerReward { get => _local.BookGain.Act2NormalCombatsPerReward; set => LegacyValues[nameof(Act2NormalCombatsPerReward)] = value; }
    [ConfigHideInUI] public static int Act3NormalCombatsPerReward { get => _local.BookGain.Act3NormalCombatsPerReward; set => LegacyValues[nameof(Act3NormalCombatsPerReward)] = value; }
    [ConfigHideInUI] public static int NormalCombatBookRewardAmount { get => _local.BookGain.NormalCombatBookRewardAmount; set => LegacyValues[nameof(NormalCombatBookRewardAmount)] = value; }
    [ConfigHideInUI] public static int EliteBookRewardAmount { get => _local.BookGain.EliteBookRewardAmount; set => LegacyValues[nameof(EliteBookRewardAmount)] = value; }
    [ConfigHideInUI] public static int BossBookRewardAmount { get => _local.BookGain.BossBookRewardAmount; set => LegacyValues[nameof(BossBookRewardAmount)] = value; }
}
