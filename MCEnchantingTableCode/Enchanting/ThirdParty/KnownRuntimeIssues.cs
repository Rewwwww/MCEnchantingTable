using System.Text.Json;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

// Known upstream failures affect defaults and scoped restore safety, never technical admission.
// Exact module identity prevents an old issue from disabling a future fixed build.
internal static class KnownRuntimeIssues
{
    private sealed record Issue(string? ModelId, Guid ModuleVersionId, string Evidence,
        bool DefaultOff = true, bool RestoreCondition = false, bool BlockMultiplayerRestore = false,
        bool BlockSingleplayerRestore = false, int? MaximumActIndex = null);
    private static readonly Issue[] Issues = Load();
    internal static bool RequiresOptIn(ModelIdentity identity) => Issues.Any(issue =>
        issue.DefaultOff && Matches(issue, identity));
    internal static bool HasRestoreCondition(ModelIdentity identity) => Issues.Any(issue =>
        issue.RestoreCondition && Matches(issue, identity));
    internal static bool BlocksMultiplayerRestore(ModelIdentity identity) => Issues.Any(issue =>
        issue.BlockMultiplayerRestore && Matches(issue, identity));
    internal static bool HasRestoreBlockers(bool multiplayer, int actIndex) => Issues.Any(issue =>
        (multiplayer ? issue.BlockMultiplayerRestore : issue.BlockSingleplayerRestore) &&
        (issue.MaximumActIndex is null || actIndex <= issue.MaximumActIndex));
    internal static bool BlocksRestore(ModelIdentity identity, bool multiplayer, int actIndex) => Issues.Any(issue =>
        (multiplayer ? issue.BlockMultiplayerRestore : issue.BlockSingleplayerRestore) &&
        (issue.MaximumActIndex is null || actIndex <= issue.MaximumActIndex) && Matches(issue, identity));
    private static bool Matches(Issue issue, ModelIdentity identity) =>
        (issue.ModelId is null || issue.ModelId == identity.Id) && issue.ModuleVersionId == identity.ModuleVersionId;
    private static Issue[] Load()
    {
        using var stream = typeof(KnownRuntimeIssues).Assembly.GetManifestResourceStream("MCEnchantingTable.KnownRuntimeIssues.json");
        return stream is null ? [] : JsonSerializer.Deserialize<Issue[]>(stream) ?? [];
    }
}
