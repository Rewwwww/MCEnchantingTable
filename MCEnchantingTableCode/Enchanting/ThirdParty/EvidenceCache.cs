using System.Security.Cryptography;
using System.Text.Json;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal sealed class EvidenceCache(string? directory)
{
    internal const int RuleVersion = 18;
    private const long MaxCacheBytes = 4 * 1024 * 1024;
    private const int MaxEntries = 32;
    internal int Hits { get; private set; }
    internal int Misses { get; private set; }
    private sealed record Envelope(string Key, string Checksum, byte[] Payload);

    internal static string Key(string host, string assembly, string[] dependencies, ModelIdentity[] models, AnalysisBudget budget)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            RuleVersion, ScannerRevision = 24, host, assembly, dependencies = dependencies.Order(StringComparer.Ordinal),
            models = models.OrderBy(m => m.Id, StringComparer.Ordinal).ThenBy(m => m.TypeName, StringComparer.Ordinal), budget
        });
        return Hash(bytes);
    }

    internal AssemblyEvidence Get(string key, string[] expectedTypes, Func<AssemblyEvidence> analyze)
    {
        if (directory is null) return analyze();
        var path = Path.Combine(directory, key + ".json");
        var cached = Read(path, key, expectedTypes);
        if (cached is not null)
        {
            Hits++;
            return cached;
        }
        Misses++;
        var evidence = analyze();
        if (evidence.Complete) Write(path, key, evidence);
        return evidence;
    }

    private static AssemblyEvidence? Read(string path, string key, string[] expectedTypes)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > MaxCacheBytes) return null;
            var envelope = JsonSerializer.Deserialize<Envelope>(file);
            if (envelope is null || envelope.Key != key || envelope.Payload is null ||
                envelope.Checksum != Hash(envelope.Payload)) return null;
            var evidence = JsonSerializer.Deserialize<AssemblyEvidence>(envelope.Payload);
            if (evidence is not { Complete: true, Models: not null } ||
                !expectedTypes.ToHashSet(StringComparer.Ordinal).SetEquals(evidence.Models.Keys) ||
                evidence.Models.Values.Any(value => value is null || value.Rules is null ||
                    value.Diagnostics is null || value.Admission is not (ModelAdmission.Unsupported or ModelAdmission.AwaitingValidation)))
                return null;
            return evidence;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private void Write(string path, string key, AssemblyEvidence evidence)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(evidence);
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new Envelope(key, Hash(payload), payload));
            if (bytes.Length > MaxCacheBytes) return;
            Directory.CreateDirectory(directory!);
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
            foreach (var old in new DirectoryInfo(directory!).EnumerateFiles("*.json")
                .Where(file => Path.GetFileNameWithoutExtension(file.Name) is { Length: 64 } stem && stem.All(Uri.IsHexDigit))
                .OrderByDescending(file => file.LastWriteTimeUtc).ThenBy(file => file.Name, StringComparer.Ordinal)
                .Skip(MaxEntries))
                old.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}



