using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MCEnchantingTable.MCEnchantingTableCode.Config;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Enchantments.Mocks;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal static class RegisteredEnchantmentCatalog
{
    private static readonly Lazy<ReviewedBehavior[]> Reviews = new(ReadReviews);
    private static readonly AnalysisBudget Budget = new();
    private const long MaximumFingerprintBytes = 64L * 1024 * 1024;
    private static IReadOnlyList<CatalogEntry>? _entries;
    internal static IReadOnlyList<CatalogEntry> Entries
    {
        get
        {
            // Settings can request the directory before the first enabled run.
            if (Volatile.Read(ref _entries) is null) Refresh();
            var entries = Volatile.Read(ref _entries) ?? Array.Empty<CatalogEntry>();
            if (!entries.Any(entry => entry.Reviewed is not null)) return entries;
            var loaded = AppDomain.CurrentDomain.GetAssemblies();
            var fingerprints = new Dictionary<Assembly, string?>();
            var environments = new Dictionary<Assembly, string?>();
            var host = typeof(EnchantmentModel).Assembly;
            string? Hash(Assembly assembly)
            {
                if (!fingerprints.TryGetValue(assembly, out var hash))
                    fingerprints[assembly] = hash = Fingerprint(assembly);
                return hash;
            }
            return entries.Select(entry =>
            {
                if (entry.Reviewed is null) return entry;
                var assembly = loaded.FirstOrDefault(candidate => !candidate.IsDynamic &&
                    candidate.FullName == entry.Identity.AssemblyIdentity &&
                    candidate.ManifestModule.ModuleVersionId == entry.Identity.ModuleVersionId);
                if (assembly is null) return entry with { LoadedEnvironment = null };
                if (!environments.TryGetValue(assembly, out var environment))
                {
                    try { environment = ReviewEnvironment(assembly, host, loaded, Hash); }
                    catch (Exception e) { MainFile.Logger.Warn($"Review environment unavailable: {e.Message}"); environment = null; }
                    environments[assembly] = environment;
                }
                return entry with { LoadedEnvironment = environment };
            }).ToArray();
        }
    }

    // Run boundaries explicitly refresh for late registrations. Never scan on game startup.
    internal static void Refresh()
    {
        try
        {
            if (MegaCrit.Sts2.Core.Modding.AssemblyInfo.BaseGame is null) return;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var cache = new EvidenceCache(ProjectSettings.GlobalizePath("user://MCEnchantingTable/analysis-cache"));
            var snapshot = BuildWithCache(cache, reuseUnchanged: true);
            Volatile.Write(ref _entries, Array.AsReadOnly(snapshot));
            MainFile.Logger.Info($"Third-party enchantment catalog recorded {snapshot.Count(e => e.Identity.Origin == ModelOrigin.ThirdParty)} registered models in {timer.Elapsed.TotalMilliseconds:F1} ms; cache hits={cache.Hits}, misses={cache.Misses}.");
        }
        catch (Exception e)
        {
            Volatile.Write(ref _entries, Array.Empty<CatalogEntry>());
            MainFile.Logger.Warn($"Third-party enchantment catalog unavailable: {e.Message}");
        }
    }

    internal static CatalogEntry[] Build(string? cacheDirectory) => BuildWithCache(new EvidenceCache(cacheDirectory));

    internal static IGrouping<TKey, T>[] GroupSources<T, TKey>(IEnumerable<T> rows, Func<T, TKey> source,
        Func<T, string> id) => rows.GroupBy(source)
        .OrderBy(group => group.Select(id).Order(StringComparer.Ordinal).First(), StringComparer.Ordinal).ToArray();

    private static CatalogEntry[] BuildWithCache(EvidenceCache cache, bool reuseUnchanged = false)
    {
        var vanilla = DefaultSettingsFactory.CreateDefaultConfig().Enchantments
            .Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        var registered = new List<(ModelIdentity Identity, Type Type)>();
        foreach (var model in ModelDb.All.OfType<EnchantmentModel>())
        {
            Type type = model.GetType();
            try
            {
                var mod = MegaCrit.Sts2.Core.Modding.AssemblyInfo.ModForType(type, out bool baseGame);
                string? modId = mod?.manifest?.id;
                registered.Add((new ModelIdentity(model.Id.ToString(), type.FullName ?? type.Name,
                    ModelOrigins.Classify(baseGame, vanilla.Contains(model.Id.Entry), modId),
                    modId, mod?.manifest?.version, type.Assembly.FullName ?? type.Assembly.GetName().Name!, mod?.workshopId,
                    mod is { state: ModLoadState.Loaded, errors: null or { Count: 0 } }, type.Module.ModuleVersionId), type));
            }
            catch (Exception ex) { MainFile.Logger.Warn($"Unresolved enchantment source {type}: {ex.Message}"); }
        }
        var previous = Volatile.Read(ref _entries);
        if (reuseUnchanged && previous is not null && registered.Count == previous.Count &&
            registered.Select(r => r.Identity).ToHashSet().SetEquals(previous.Select(e => e.Identity)))
            return previous.ToArray();

        var result = new List<CatalogEntry>();
        var thirdParty = GroupSources(registered.Where(row => row.Identity.Origin == ModelOrigin.ThirdParty),
            row => row.Type.Assembly, row => row.Identity.Id);
        foreach (var row in registered.Where(row => row.Identity.Origin != ModelOrigin.ThirdParty))
        {
            var evidence = row.Type == typeof(DeprecatedEnchantment) || row.Type == typeof(MockFreeEnchantment)
                ? new ModelEvidence([ParameterRule.Unknown], ModelBehavior.None, ModelAdmission.Unsupported, [row.Type == typeof(DeprecatedEnchantment) ? "VanillaMigrationModel" : "VanillaMockModel"])
                : ModelAnalyzer.Unknown(row.Identity.Origin == ModelOrigin.Unknown ? "UnassociatedModelAssembly" : "VanillaModel");
            result.Add(new(row.Identity, evidence));
        }

        if (thirdParty.Length == 0) return ModelOrigins.Order(result);
        var loaded = AppDomain.CurrentDomain.GetAssemblies();
        var fingerprints = new Dictionary<Assembly, string?>();
        string? GetFingerprint(Assembly candidate)
        {
            if (!fingerprints.TryGetValue(candidate, out string? value))
                fingerprints[candidate] = value = Fingerprint(candidate);
            return value;
        }
        var host = typeof(EnchantmentModel).Assembly;
        string? hostHash = GetFingerprint(host);
        var analyzer = new ModelAnalyzer(Budget);
        foreach (var group in thirdParty)
        {
            var assembly = group.Key;
            var identities = group.Select(row => row.Identity).ToArray();
            var types = identities.Select(id => id.TypeName).Distinct(StringComparer.Ordinal).ToArray();
            var evidence = AnalyzeSource(assembly.FullName, () =>
                Analyze(assembly, identities, types, hostHash, loaded, GetFingerprint, analyzer, cache));
            foreach (var identity in identities)
            {
                var entry = new CatalogEntry(identity, evidence?.Models.GetValueOrDefault(identity.TypeName) ??
                    ModelAnalyzer.Unknown("AssemblyEvidenceUnavailable"));
                var matching = Reviews.Value.Where(review => review.Identity == identity).Take(2).ToArray();
                if (matching is [var review])
                    entry = entry with { Reviewed = review };
                result.Add(entry);
            }
        }
        return ModelOrigins.Order(result);
    }

    internal static AssemblyEvidence? AnalyzeSource(string? source, Func<AssemblyEvidence?> scan)
    {
        try { return scan(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            MainFile.Logger.Warn($"Enchantment evidence unavailable for {source}: {error.Message}");
            return null;
        }
    }

    private static ReviewedBehavior[] ReadReviews()
    {
        using var stream = typeof(RegisteredEnchantmentCatalog).Assembly
            .GetManifestResourceStream("MCEnchantingTable.ReviewedEnchantContracts.json");
        if (stream is null) return [];
        try { return JsonSerializer.Deserialize<ReviewedBehavior[]>(stream) ?? []; }
        catch (JsonException e)
        {
            MainFile.Logger.Warn($"Bundled enchantment contract evidence unavailable: {e.Message}");
            return [];
        }
    }

    private static string? ReviewEnvironment(Assembly content, Assembly host, Assembly[] loaded, Func<Assembly, string?> fingerprint)
    {
        if (fingerprint(content) is not string contentHash || fingerprint(host) is not string hostHash) return null;
        var dependencies = new List<string>();
        foreach (var reference in content.GetReferencedAssemblies())
        {
            var matches = loaded.Where(assembly => assembly.FullName == reference.FullName).ToArray();
            if (matches.Length == 0)
                matches = loaded.Where(assembly => assembly.GetName().Name == reference.Name).ToArray();
            var verified = matches.Select(assembly => fingerprint(assembly) is string hash
                ? assembly.FullName + ":" + hash : null).Distinct(StringComparer.Ordinal).ToArray();
            // Separate load contexts can contain identical copies of the same dependency.
            if (verified is not [string dependency]) return null;
            dependencies.Add(dependency);
        }
        var patches = new List<string>();
        foreach (var original in Harmony.GetAllPatchedMethods())
        {
            var info = Harmony.GetPatchInfo(original);
            if (info is null) continue;
            var groups = new[] { info.Prefixes, info.Postfixes, info.Transpilers, info.Finalizers };
            for (int kind = 0; kind < groups.Length; kind++)
                foreach (var patch in groups[kind])
                {
                    var method = patch.PatchMethod;
                    // The reviewed records are embedded in MC Content. Including its own file hash
                    // would make the evidence fingerprint change when that evidence is embedded.
                    bool sameContent = method.Module.Assembly == typeof(RegisteredEnchantmentCatalog).Assembly;
                    if (original.Module.Assembly.IsDynamic || method.Module.Assembly.IsDynamic ||
                        (!sameContent && fingerprint(method.Module.Assembly) is null)) return null;
                    patches.Add(JsonSerializer.Serialize(new
                    {
                        TargetModule = original.Module.Assembly == typeof(RegisteredEnchantmentCatalog).Assembly
                            ? null : (Guid?)original.Module.ModuleVersionId, Target = original.MetadataToken,
                        Kind = kind, patch.index, patch.owner, patch.priority, patch.before, patch.after,
                        PatchModule = sameContent ? null : (Guid?)method.Module.ModuleVersionId,
                        Patch = method.MetadataToken,
                        PatchHash = sameContent ? $"MC-rules-{EvidenceCache.RuleVersion}" : fingerprint(method.Module.Assembly)
                    }));
                }
        }
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Host = host.FullName, hostHash, Content = content.FullName, contentHash,
            Dependencies = dependencies.Order(StringComparer.Ordinal), Patches = patches.Order(StringComparer.Ordinal)
        })));
    }

    private static AssemblyEvidence? Analyze(Assembly assembly, ModelIdentity[] identities, string[] types, string? hostHash,
        Assembly[] loaded, Func<Assembly, string?> fingerprintAssembly, ModelAnalyzer analyzer, EvidenceCache cache)
    {
        try
        {
            if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location)) return null;
            using var stream = File.OpenRead(assembly.Location);
            if (stream.Length > MaximumFingerprintBytes)
            {
                MainFile.Logger.Warn($"Fingerprint budget exceeded for {assembly.FullName}. Using bounded model scan.");
                return analyzer.Analyze(stream, types, assembly.ManifestModule.ModuleVersionId, true);
            }
            if (!MatchesLoadedModule(stream, assembly)) return null;
            stream.Position = 0;
            string hash = Convert.ToHexString(SHA256.HashData(stream));
            AssemblyEvidence Scan()
            {
                stream.Position = 0;
                return analyzer.Analyze(stream, types, assembly.ManifestModule.ModuleVersionId);
            }

            var dependencies = new List<string>();
            if (hostHash is null) { MainFile.Logger.Info("Catalog cache bypassed: host fingerprint unavailable."); return Scan(); }
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var matches = loaded.Where(candidate => candidate.FullName == reference.FullName).ToArray();
                if (matches.Length == 0)
                    matches = loaded.Where(candidate => candidate.GetName().Name == reference.Name).ToArray();
                if (matches.Length == 0)
                {
                    // This scanner does not read unloaded dependencies. Their presence in a later
                    // startup changes the key and invalidates this evidence.
                    dependencies.Add(reference.FullName + ":unloaded");
                    continue;
                }
                foreach (var match in matches)
                {
                    if (fingerprintAssembly(match) is not string fingerprint)
                    {
                        MainFile.Logger.Info($"Catalog cache bypassed: dependency {reference.Name} fingerprint unavailable.");
                        return Scan();
                    }
                    dependencies.Add(reference.FullName + ":" + fingerprint);
                }
            }
            return cache.Get(EvidenceCache.Key(hostHash, hash, dependencies.ToArray(), identities, Budget), types, Scan);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or BadImageFormatException)
        {
            return null;
        }
    }

    private static string? Fingerprint(Assembly assembly)
    {
        try
        {
            if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location)) return null;
            using var stream = File.OpenRead(assembly.Location);
            if (stream.Length > MaximumFingerprintBytes || !MatchesLoadedModule(stream, assembly)) return null;
            stream.Position = 0;
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException or NotSupportedException)
        {
            return null;
        }
    }

    private static bool MatchesLoadedModule(Stream stream, Assembly assembly)
    {
        using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
        var md = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
        return md.GetGuid(md.GetModuleDefinition().Mvid) == assembly.ManifestModule.ModuleVersionId;
    }
}




