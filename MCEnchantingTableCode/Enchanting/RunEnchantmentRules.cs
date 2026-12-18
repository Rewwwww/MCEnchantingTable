using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Runs;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

internal sealed record RunEnchantmentRules(MCEnchantmentConfig.RuntimeConfig Vanilla, ThirdPartyPool ThirdParty,
    string GameplayJson, string Digest, bool CampfireEnabled, bool AncientEnabled,
    decimal CampfireHealPercent, decimal AncientHealPercent)
{
    private static readonly ConditionalWeakTable<RunState, RunEnchantmentRules> Active = new();
    internal static readonly AsyncLocal<RunEnchantmentRules?> ConfirmedLobbyRules = new();

#if ENCHANT_TESTS
    // Compatibility adapter for older drivers. New runs always use the normal rules.
    internal static Task<RunState> CreateIsolatedRun(Func<Task<RunState>> create) => create();
#endif

    internal static void OnNewRun(RunState run)
    {
        if (ConfirmedLobbyRules.Value is { } confirmed) Active.Add(run, confirmed);
        else Active.Add(run, CaptureAuthority());
    }

    // Used locally by the authority only. Clients must eventually receive authority data,
    // never call this factory to reconstruct an existing Host run.
    internal static RunEnchantmentRules CaptureAuthority()
    {
        var preferences = GameplaySettings.LocalThirdParty.Snapshot();
        if (preferences.Enabled) RegisteredEnchantmentCatalog.Refresh();
        return Build(GameplaySettings.SerializeGameplaySettings(), preferences);
    }

    internal static RunEnchantmentRules Build(string gameplay, ThirdPartySettings preferences)
        => Bind(gameplay, preferences, null, null, 0, preferences.ResolvedModelStates);

    internal static RunEnchantmentRules Bind(string gameplay, ThirdPartySettings preferences,
        string? savedDirectory, string? savedDigest, int savedVersion, bool multiplayer)
    {
        var config = GameplayConfigCodec.Load(gameplay, DefaultSettingsFactory.CreateDefaultConfig(),
            error => throw new InvalidDataException(error));
        if (GameplayConfigCodec.SerializeGameplaySettings(config) != gameplay)
            throw new InvalidDataException("Noncanonical gameplay configuration.");
        if (preferences.Enabled && savedDirectory is not null) RegisteredEnchantmentCatalog.Refresh();
        var pool = new ThirdPartyPool(preferences.Enabled ? RegisteredEnchantmentCatalog.Entries : [], preferences);
        if (multiplayer) pool = pool.ForNetwork();
        string Digest(string directory) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Gameplay = GameplayConfigCodec.GetGameplayConfigFingerprint(config),
            ThirdParty = ThirdPartyPool.HashDirectory(directory)
        })));
        if (savedDirectory is not null)
        {
            if (Digest(savedDirectory) != savedDigest) throw new InvalidDataException("Frozen rule integrity failure.");
            pool = pool.RestoreDirectory(savedDirectory, savedVersion, multiplayer);
        }
        return new(MCEnchantmentConfig.FromConfig(config), pool, gameplay, Digest(pool.EffectiveDirectory),
            config.Campfire.Enabled, config.Ancient.Enabled, config.Campfire.HealPercent, config.Ancient.HealPercent);
    }

    internal static RunEnchantmentRules? For(IRunState? run) =>
        run is RunState state && Active.TryGetValue(state, out var rules) ? rules : null;

    internal static void Restore(RunState run, RunEnchantmentRules rules) => Active.Add(run, rules);
}
