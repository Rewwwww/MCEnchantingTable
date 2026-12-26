using Godot;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MCEnchantingTable.MCEnchantingTableCode.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using MCEnchantingTable.MCEnchantingTableCode.Ancient;

namespace MCEnchantingTable.MCEnchantingTableCode.Enchanting;

/// <summary>
/// Shared entry point for Ancient and Rest Site enchanting flows.
/// </summary>
internal static class EnchantController
{
    public static Task<bool> CommitAncientEnchant(AncientEventModel ancient) =>
        AncientEnchantController.CommitEnchant(ancient);

    public static async Task<bool> TryApplyCardEnchant(
        CardModel card,
        MCEnchantmentCandidate candidate,
        Func<bool>? validateOpportunity = null,
        Func<Task<bool>>? commitOpportunity = null,
        Func<Task>? afterEnchantApplied = null,
        bool playLocalFeedback = true,
        EnchantSession? developmentSession = null,
        RunEnchantmentRules? authorityRules = null,
        EnchantSession? transactionSession = null)
    {
        var session = transactionSession ?? developmentSession;
        bool reserved = false;
        bool mutating = false;
        try
        {
            if (candidate.ThirdParty is not null &&
                authorityRules is null && developmentSession?.CanApplyDevelopmentCandidate(card, candidate) != true)
                return false;
            if (candidate.ThirdParty is null && !MCEnchantmentConfig.ValidateCandidate(card, candidate, out string rejectionReason, authorityRules?.Vanilla ?? developmentSession?.VanillaRules))
            {
                MainFile.Logger.Warn(
                    $"Enchant confirmation rejected: card={card.Id}, " +
                    $"enchantment={candidate.EnchantmentModelId}, amount={candidate.Amount}. " +
                    rejectionReason);
                return false;
            }

            EnchantmentModel canonical =
                ModelDb.GetById<EnchantmentModel>(candidate.EnchantmentModelId);

            if (validateOpportunity is not null && !validateOpportunity())
            {
                MainFile.Logger.Warn(
                    $"Enchant confirmation rejected because the opportunity is no longer available: " +
                    $"card={card.Id}, enchantment={candidate.EnchantmentModelId}, amount={candidate.Amount}.");
                return false;
            }

            if (session is not null && !session.ReserveApplication()) return false;
            reserved = session is not null;
            if (reserved && transactionSession is null) await EnchantRunSave.Checkpoint();
            var before = candidate.ThirdParty is null ? new AttachedEnchantments(card) : null;
            mutating = true;
            if (candidate.ThirdParty is { } thirdParty)
            {
                var result = thirdParty.ApplyChecked(canonical, card, multiplayer: authorityRules is not null);
                if (result.Status != ThirdPartyApplyStatus.Applied)
                {
                    if (result.Status == ThirdPartyApplyStatus.Rejected) session?.CancelUnapplied();
                    else session?.StopAfterUncertainApplication();
                    MainFile.Logger.Warn($"Third-party enchantment {candidate.EnchantmentModelId}: {result.Reason}");
                    return false;
                }
            }
            else if (!before!.Matches(CardCmd.Enchant(canonical.ToMutable(), card, candidate.Amount),
                         canonical, candidate.Amount, candidate.Amount, authorityRules is not null))
            {
                session?.StopAfterUncertainApplication();
                MainFile.Logger.Error(
                    $"Unexpected CardCmd.Enchant result: card={card.Id}, " +
                    $"enchantment={candidate.EnchantmentModelId}, amount={candidate.Amount}.");
                return false;
            }

            if (commitOpportunity is not null && !await commitOpportunity())
            {
                session?.StopAfterUncertainApplication();
                MainFile.Logger.Error(
                    $"Enchant opportunity commit failed after CardCmd.Enchant: card={card.Id}, " +
                    $"enchantment={candidate.EnchantmentModelId}, amount={candidate.Amount}.");
                return false;
            }

            if (afterEnchantApplied is not null)
            {
                try
                {
                    await afterEnchantApplied();
                }
                catch (Exception exception)
                {
                    if (session is not null || authorityRules is not null) throw;
                    // An entry-specific secondary effect must not turn an
                    // already-applied enchantment into a gameplay failure.
                    MainFile.Logger.Warn(
                        "Post-enchant effect failed after CardCmd.Enchant succeeded: " + exception);
                }
            }
            if (transactionSession is null && session is not null)
            {
                session.CompleteApplication();
                await EnchantRunSave.Checkpoint();
            }

            if (playLocalFeedback)
            {
                PlayEnchantSuccessVfx(card);
                PlayEnchantSuccessSound();
            }
            return true;
        }
        catch (Exception exception)
        {
            if (reserved)
            {
                if (mutating) session?.StopAfterUncertainApplication();
                else session?.CancelUnapplied();
            }
            MainFile.Logger.Error(
                $"CardCmd.Enchant failed: card={card.Id}, " +
                $"enchantment={candidate.EnchantmentModelId}, amount={candidate.Amount}. " +
                exception);
            return false;
        }
    }

    private static void PlayEnchantSuccessVfx(CardModel card)
    {
        try
        {
            NCardEnchantVfx? vfx = NCardEnchantVfx.Create(card);
            if (vfx is not null)
            {
                NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
            }
        }
        catch (Exception exception)
        {
            // Visual feedback must not turn an already-applied enchantment into
            // an apparent gameplay failure.
            MainFile.Logger.Warn("Failed to play native enchant VFX: " + exception);
        }
    }

    private static void PlayEnchantSuccessSound()
    {
        try
        {
            NDebugAudioManager? audioManager = NDebugAudioManager.Instance;
            IReadOnlyList<string> soundPaths =
                MCEnchantingTableAssets.AudioAssets.EnchantConfirmSounds;
            if (audioManager is null || soundPaths.Count == 0)
            {
                return;
            }

            string path = soundPaths[Rng.Chaotic.NextInt(soundPaths.Count)];
            AudioStream? stream = ResourceLoader.Load<AudioStream>(path);
            if (stream is null)
            {
                MainFile.Logger.Warn($"Unable to load enchant success sound: {path}");
                return;
            }

            AudioStreamPlayer player = new()
            {
                Name = "MCEnchantingTable-EnchantSuccessSound",
                Stream = stream,
                Bus = new StringName("SFX"),
            };
            player.Finished += player.QueueFree;
            audioManager.AddChildSafely(player);
            player.Play();
        }
        catch (Exception exception)
        {
            // Audio feedback must never turn an already-applied enchantment into
            // an apparent gameplay failure.
            MainFile.Logger.Warn("Failed to play enchant success sound: " + exception);
        }
    }

}
