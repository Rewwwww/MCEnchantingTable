using System.Globalization;
using System.Text.RegularExpressions;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

internal static class SettingsPresentation
{
    // Only flat variable references and the game's numeric diff format are safe to
    // project without a card. Never choose a branch or guess a plural form.
    private static readonly Regex Variable = new(@"\{(?<name>[A-Za-z_][A-Za-z_0-9]*)(?::diff\(\))?\}",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static string? Description(string raw, ParameterRule? rule)
    {
        if (raw.Contains("{{") || raw.Contains("}}")) return null;
        foreach (Match match in Variable.Matches(raw))
            if (raw.LastIndexOf('[', match.Index) > raw.LastIndexOf(']', match.Index)) return null;
        var amount = rule is { RequiresExactResult: true, Choices: [{ ExpectedEffective: int value }] }
            ? value.ToString(CultureInfo.CurrentCulture) : null;
        string result = Variable.Replace(raw, match =>
            match.Groups["name"].Value == "Amount" && amount is not null ? amount : "？？？");
        // Nested expressions, escapes, malformed variables or dynamic markup.
        if (result.Contains('{') || result.Contains('}'))
            return null;
        return result;
    }

    internal static string Reason(CatalogEntry entry, string? rejection)
    {
        if (!entry.Identity.SourceReady) return "thirdReasonSource";
        if (rejection == "MockModel") return "thirdConflict";
        if (rejection == "EligibilityWritesState") return "thirdReasonEligibility";
        if (rejection == "ParameterEvidenceInsufficient" &&
            entry.Evidence.Diagnostics.Contains("SavedInitializationInputRequired")) return "thirdReasonState";
        return rejection switch
        {
            "SourceInitializationUnverified" => "thirdReasonSource",
            "AmbiguousParameters" or "UnresolvedParameterCondition" or "PartialNativeEvidence" or
            "NativeInputRequiresEffectiveAmountMapping" or "EffectiveAmountUnresolved" or
            "InvalidRange" or "InvalidChoices" or "ParameterEvidenceInsufficient" => "thirdReasonParameter",
            _ => "thirdReasonLifecycle"
        };
    }
}
