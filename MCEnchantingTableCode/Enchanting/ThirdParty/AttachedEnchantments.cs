using System.Reflection;
using MegaCrit.Sts2.Core.Models;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;

// Capture amounts by value: a native merge mutates an existing instance.
internal sealed class AttachedEnchantments
{
    private static readonly Lazy<Func<CardModel, IEnumerable<EnchantmentModel>>?> ReadExtra = new(() =>
    {
        var library = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "EnchantLib");
        if (library is null) return null;
        var engine = library.GetType("EnchantLib.Engine.EnchantmentEngine");
        var method = engine?.GetMethod("GetEnchantments", BindingFlags.Static | BindingFlags.Public,
            null, [typeof(CardModel)], null);
        if (method is null || !typeof(IEnumerable<EnchantmentModel>).IsAssignableFrom(method.ReturnType))
            return null;
        return method.CreateDelegate<Func<CardModel, IEnumerable<EnchantmentModel>>>();
    });

    internal static EnchantmentModel[] All(CardModel card)
    {
        if (ReadExtra.Value is { } read) return read(card).ToArray();
        return card.Enchantment is { } primary ? [primary] : [];
    }

    internal static bool CanInspect(CardModel card, EnchantmentModel model) =>
        card.Enchantment is not { } primary || ReadExtra.Value is not null ||
        (primary.GetType() == model.GetType() && model.IsStackable);

    // EnchantLib converts non-positive stack inputs to 1 on an additional slot.
    // Zero can mean "let OnEnchant initialize the amount"; never substitute a guessed value.
    internal static bool RequiresPositiveInput(CardModel card) =>
        card.Enchantment is not null && ReadExtra.Value is not null;

    private readonly Dictionary<EnchantmentModel, int> _before = new(ReferenceEqualityComparer.Instance);
    private readonly CardModel _card;

    internal AttachedEnchantments(CardModel card)
    {
        _card = card;
        foreach (var e in All(card))
        {
            if (!ReferenceEquals(e.Card, card)) throw new InvalidOperationException("Invalid enchantment owner.");
            _before.Add(e, e.Amount);
        }
        if (card.Enchantment is { } primary && !_before.ContainsKey(primary))
            throw new InvalidOperationException("Missing primary enchantment.");
    }

    internal EnchantmentModel? Change(string id, int input, int? expected, bool network) =>
        ChangeWithAmount(id, input, expected, network, out _);

    internal EnchantmentModel? ChangeWithAmount(string id, int input, int? expected, bool network, out int effective)
    {
        effective = 0;
        var after = All(_card);
        var seen = new HashSet<EnchantmentModel>(ReferenceEqualityComparer.Instance);
        EnchantmentModel? changed = null;
        bool merged = false;
        int count = 0;
        foreach (var e in after)
        {
            if (!seen.Add(e) || !ReferenceEquals(e.Card, _card) ||
                network && !ParameterRule.FitsPacket(e.Amount)) return null;
            bool merge = _before.TryGetValue(e, out int prior);
            if (merge && e.Amount == prior) continue;
            if (e.Id.ToString() != id || e.Amount < 0) return null;
            if (merge)
            {
                long delta = (long)e.Amount - prior;
                if (changed is not null || delta <= 0 || (delta != input && delta != expected)) return null;
                merged = true;
            }
            else if (changed is not null && (merged || changed.GetType() != e.GetType() ||
                changed.Amount != 1 || e.Amount != 1)) return null;
            changed ??= e;
            count++;
        }
        if (changed is null || !_before.Keys.All(seen.Contains)) return null;
        // Native stack expansion creates one distinct instance per unit.
        if (count > 1)
        {
            if (ReadExtra.Value is null || count != input || expected.HasValue && count != expected.Value) return null;
            effective = count;
        }
        else
        {
            if (!merged && expected.HasValue && changed.Amount != expected) return null;
            effective = changed.Amount;
        }
        return changed;
    }

    internal bool WasChanged(EnchantmentModel model) =>
        !_before.TryGetValue(model, out int prior) || model.Amount != prior;

    internal bool Matches(EnchantmentModel? returned, EnchantmentModel canonical, int input, int? expected, bool network)
    {
        if (returned is null) return false;
        var actual = Change(canonical.Id.ToString(), input, expected, network);
        return actual?.GetType() == canonical.GetType() &&
            (ReferenceEquals(returned, _card.Enchantment) ||
             returned.GetType() == canonical.GetType() && WasChanged(returned) && All(_card).Any(e => ReferenceEquals(e, returned)));
    }
}
