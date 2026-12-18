using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MCEnchantingTable.MCEnchantingTableCode.Compatibility;
using MCEnchantingTable.MCEnchantingTableCode.Networking;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

/// <summary>
/// Candidate rolls owned by one Rest Site or Ancient enchanting opportunity.
/// The cache contains immutable candidate data only; it never owns UI or model instances.
/// </summary>
internal sealed class EnchantSession
{
    private sealed record CachedRoll(uint DeckIndex, IReadOnlyList<MCEnchantmentCandidate> Candidates);

    private readonly Dictionary<CardModel, CachedRoll> _candidateCache = new(ReferenceEqualityComparer.Instance);
    private readonly EnchantCandidateGenerator _candidateGenerator = new();
    private string? _encounterKey;
    private Player? _owner;
    private ulong _encounterSeed;
#if ENCHANT_TESTS
    private ThirdPartyPool? _developmentPool;
#endif
    private RunEnchantmentRules? _runRules;
    internal MCEnchantmentConfig.RuntimeConfig VanillaRules => _runRules?.Vanilla ?? MCEnchantmentConfig.Current;
    internal ThirdPartyPool? DevelopmentPool
    {
        get
        {
            var pool = _runRules?.ThirdParty;
#if ENCHANT_TESTS
            pool ??= _developmentPool;
#endif
            return pool is not null && RunManager.Instance.NetService.Type == NetGameType.Singleplayer ? pool : null;
        }
    }
    private EnchantCommitState _commit;
    internal bool Stopped => _commit is EnchantCommitState.Complete or EnchantCommitState.Quarantined;

    internal static int GetBookCount(Player player) =>
        player.Relics.OfType<Models.StrangeBook>().SingleOrDefault()?.BookCount ?? 0;

    internal bool HasCandidate(Player player, CardModel card) =>
        !Stopped && EnchantCandidateGenerator.HasCandidateWithRules(card, GetBookCount(player),
            RunEnchantmentRules.For(player.RunState) is { } rules &&
                RunManager.Instance.NetService.Type == NetGameType.Singleplayer ? rules.ThirdParty : DevelopmentPool,
            RunEnchantmentRules.For(player.RunState)?.Vanilla ?? VanillaRules);

#if ENCHANT_TESTS
    // Explicit test hook. Ordinary run setup and save restoration never invoke it.
    internal void EnableIsolatedThirdPartyFromLocal() =>
        EnableIsolatedThirdParty(Config.GameplaySettings.LocalThirdParty.Snapshot());

    internal void EnableIsolatedThirdParty(ThirdPartySettings settings)
    {
        if (_encounterKey is null || _candidateCache.Count != 0 || Stopped || _runRules is not null || _developmentPool is not null ||
            RunManager.Instance.NetService.Type != NetGameType.Singleplayer)
            throw new InvalidOperationException("Third-party test needs a fresh single-player encounter.");
        _developmentPool = new ThirdPartyPool(RegisteredEnchantmentCatalog.Entries, settings);
    }
#endif
    internal void StopAfterUncertainApplication() => _commit = EnchantCommitState.Quarantined;
    internal bool ReserveApplication()
    {
        if (_commit != EnchantCommitState.Open) return false;
        _commit = EnchantCommitState.Applying;
        return true;
    }
    internal void CancelUnapplied() => _commit = EnchantCommitState.Open;
    internal void CompleteApplication() => _commit = EnchantCommitState.Complete;

    internal bool CanApplyDevelopmentCandidate(CardModel card, MCEnchantmentCandidate candidate) =>
        !Stopped && DevelopmentPool is not null &&
        _candidateCache.TryGetValue(card, out var cached) &&
        cached.DeckIndex == NetDeckCard.FromModel(card).DeckIndex &&
        cached.Candidates.Any(item => ReferenceEquals(item, candidate));

    internal IReadOnlyList<MCEnchantmentCandidate> GetCandidates(Player player, CardModel card)
        => GetCandidates(player, card, DevelopmentPool);

    internal IReadOnlyList<MCEnchantmentCandidate> GetHostCandidates(Player player, CardModel card)
    {
        if (_runRules is not { } rules || !HasHostCandidate(player, card)) return [];
        return GetCandidates(player, card, rules.ThirdParty);
    }

    internal bool HasHostCandidate(Player player, CardModel card) =>
        !Stopped && ReferenceEquals(_owner, player) && ReferenceEquals(card.Owner, player) &&
        RunManager.Instance.NetService.Type == NetGameType.Host && _runRules is { } rules &&
        ReferenceEquals(rules, RunEnchantmentRules.For(player.RunState)) &&
        player.Deck.Cards.Any(item => ReferenceEquals(item, card)) &&
        EnchantCandidateGenerator.HasCandidateWithRules(card, GetBookCount(player), rules.ThirdParty, rules.Vanilla);

    private IReadOnlyList<MCEnchantmentCandidate> GetCandidates(Player player, CardModel card, ThirdPartyPool? pool)
    {
        if (!ReferenceEquals(card.Owner, player) ||
            !player.Deck.Cards.Any(item => ReferenceEquals(item, card))) return [];
        return GetOrCreateCandidates(card, rng => _candidateGenerator.GenerateWithRules(
            card, GetBookCount(player), rng, pool, VanillaRules));
    }

    public void Configure(Player player, string encounterKey)
    {
        if (ReferenceEquals(_owner, player) && string.Equals(_encounterKey, encounterKey, StringComparison.Ordinal))
        {
            return;
        }

        _candidateCache.Clear();
#if ENCHANT_TESTS
        _developmentPool = null;
#endif
        _runRules = RunEnchantmentRules.For(player.RunState);
        _owner = player;
        _commit = EnchantCommitState.Open;
        _encounterKey = encounterKey;
        _encounterSeed = unchecked((ulong)(
            (long)RngCompat.ReadRunSeed(player) +
            player.RunState.GetPlayerSlotIndex(player) +
            (long)StringHelper.GetDeterministicHashCode(
                $"MCEnchantingTable:EnchantSession:{encounterKey}")));
        if (!RunManager.Instance.NetService.Type.IsMultiplayer())
            EnchantRunSave.Attach(player, encounterKey, this);
    }

    internal SavedEnchantOpportunity Snapshot()
    {
        var owner = _owner ?? throw new InvalidOperationException("Unconfigured enchant session.");
        var cards = owner.Deck.Cards;
        var rolls = new List<SavedEnchantRoll>();
        if (_commit == EnchantCommitState.Open)
            for (int i = 0; i < cards.Count; i++)
                if (_candidateCache.TryGetValue(cards[i], out var cached))
                    rolls.Add(new(i, cached.Candidates.Select(EnchantOfferItem.From).ToArray()));
        return new(owner.NetId, _encounterKey!, HostEnchantOffer.DigestDeck(owner), _commit, rolls.ToArray());
    }

    internal void Restore(SavedEnchantOpportunity saved, Player owner)
    {
        _commit = saved.Commit == EnchantCommitState.Applying ? EnchantCommitState.Quarantined : saved.Commit;
        if (Stopped || saved.Rolls.Length == 0) return;
        if (HostEnchantOffer.DigestDeck(owner) == saved.DeckDigest)
        {
            bool invalid = false;
            foreach (var roll in saved.Rolls)
            {
                if (roll is null || roll.Index < 0 || roll.Index >= owner.Deck.Cards.Count ||
                    roll.Items is null || roll.Items.Length > 3)
                {
                    invalid = true;
                    break;
                }
                var card = owner.Deck.Cards[roll.Index];
                var candidates = roll.Items.Select(item => item?.Resolve(owner, card)).ToArray();
                // Never refill holes. Without peer agreement a partial multiplayer offer is unsafe.
                var retained = candidates.OfType<MCEnchantmentCandidate>().ToArray();
                if (retained.DistinctBy(item => item.Slot).Count() != retained.Length ||
                    (retained.Length != candidates.Length && RunManager.Instance.NetService.Type.IsMultiplayer()) ||
                    (candidates.Length > 0 && retained.Length == 0) ||
                    !_candidateCache.TryAdd(card, new((uint)roll.Index, retained)))
                {
                    invalid = true;
                    break;
                }
            }
            if (!invalid) return;
        }
        _candidateCache.Clear();
        StopAfterUncertainApplication();
        MainFile.Logger.Warn($"[7C] Saved candidates could not be bound safely for encounter {_encounterKey}; refusing to reroll.");
    }

    public IReadOnlyList<MCEnchantmentCandidate> GetOrCreateCandidates(
        CardModel card,
        Func<Rng, IReadOnlyList<MCEnchantmentCandidate>> generate)
    {
        if (Stopped) return [];
        uint deckIndex = NetDeckCard.FromModel(card).DeckIndex;
        if (_candidateCache.TryGetValue(card, out var cached))
        {
            if (cached.DeckIndex != deckIndex)
                _candidateCache[card] = cached with { DeckIndex = deckIndex };
            return cached.Candidates;
        }

        if (_encounterKey is null)
        {
            throw new InvalidOperationException("EnchantSession must be configured before generating candidates.");
        }

        Rng cardRng = RngCompat.CreateDeterministic(unchecked(_encounterSeed + deckIndex));
        IReadOnlyList<MCEnchantmentCandidate> candidates = generate(cardRng).ToArray();
        _candidateCache.Add(card, new(deckIndex, candidates));
        return candidates;
    }

    public void Clear()
    {
        _candidateCache.Clear();
    }
}
