using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace MCEnchantingTable.MCEnchantingTableCode.UI.Compatibility;

internal static class AdaptiveRestSiteLayout
{
    private const string HarmonyId = MainFile.ModId + ".AdaptiveRestSiteLayout";
    // Initial playtest values in logical viewport units. Reserve space for the native 1.1x hover.
    private const int MinimumGap = 26;
    private const float MinimumScale = 0.75f;
    private const float SafetyMargin = 24f;
    private const float HoverAllowance = 0.05f;

    private static readonly ConditionalWeakTable<NRestSiteRoom, RoomLayout> Rooms = new();
    private static bool _unsupportedScene;

    internal static void Install()
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(NRestSiteRoom), "UpdateRestSiteOptions", Type.EmptyTypes);
            if (target is null || target.ReturnType != typeof(void))
                throw new MissingMethodException(typeof(NRestSiteRoom).FullName, "UpdateRestSiteOptions()");
            new Harmony(HarmonyId).Patch(target, postfix: new HarmonyMethod(
                AccessTools.DeclaredMethod(typeof(AdaptiveRestSiteLayout), nameof(AfterUpdate))));
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"[Rest layout] Optional patch unavailable: {exception.Message}");
        }
    }

    private static void AfterUpdate(NRestSiteRoom __instance)
    {
        if (_unsupportedScene || !__instance.IsInsideTree() || Rooms.TryGetValue(__instance, out _)) return;
        try
        {
            // Cache the per-visit choice, including disabled visits across native option rebuilds.
            if (!RestSiteVisualSettings.Enabled)
            {
                Rooms.Add(__instance, new RoomLayout());
                return;
            }

            var container = __instance.GetNodeOrNull<HBoxContainer>("%ChoicesContainer");
            if (container is null || container.GetParent() is not Control parent || parent is Container)
            {
                _unsupportedScene = true;
                MainFile.Logger.Warn("[Rest layout] Unsupported ChoicesContainer structure; layout disabled.");
                return;
            }

            Rooms.Add(__instance, new RoomLayout(__instance, container, parent));
        }
        catch (Exception exception)
        {
            _unsupportedScene = true;
            MainFile.Logger.Warn($"[Rest layout] Could not attach layout: {exception.Message}");
        }
    }

    internal static (int Gap, float Scale, float Remaining) FitRow(
        float buttonWidth, int gaps, int nativeGap, float available)
    {
        if (!float.IsFinite(buttonWidth) || !float.IsFinite(available) ||
            buttonWidth <= 0 || available <= 0 || gaps < 0 || nativeGap < 0)
            return (nativeGap, 1f, 0f);

        int gap = gaps == 0 ? nativeGap : (int)Math.Clamp(
            MathF.Floor((available - buttonWidth) / gaps), Math.Min(MinimumGap, nativeGap), nativeGap);
        float needed = buttonWidth + gaps * gap;
        float scale = Math.Clamp(available / needed, MinimumScale, 1f);
        return (gap, scale, Math.Max(0f, needed * scale - available));
    }

    private sealed class RoomLayout
    {
        private readonly NRestSiteRoom _room = null!;
        private readonly HBoxContainer _box = null!;
        private readonly Control _parent = null!;
        private readonly Viewport _viewport = null!;
        private readonly int _gap;
        private readonly bool _hadGapOverride;
        private readonly Vector2 _scale;
        private readonly Vector2 _pivot;
        private int? _appliedGap;
        private Vector2? _appliedScale;
        private Vector2? _appliedPivot;
        private bool _queued;
        private bool _stopped;
        private bool _reportedOverflow;

        internal RoomLayout() { }

        internal RoomLayout(NRestSiteRoom room, HBoxContainer box, Control parent)
        {
            _room = room;
            _box = box;
            _parent = parent;
            _viewport = room.GetViewport();
            _gap = box.GetThemeConstant("separation");
            _hadGapOverride = box.HasThemeConstantOverride("separation");
            _scale = box.Scale;
            _pivot = box.PivotOffset;
            box.SortChildren += QueueRefresh;
            _viewport.SizeChanged += QueueRefresh;
            room.TreeExiting += Stop;
            QueueRefresh();
        }

        private void QueueRefresh()
        {
            if (_stopped || _queued) return;
            _queued = true;
            Callable.From(Refresh).CallDeferred();
        }

        private void Refresh()
        {
            _queued = false;
            if (_stopped) return;
            try
            {
                ApplyLayout();
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"[Rest layout] Layout disabled for this visit: {exception.Message}");
                Stop();
            }
        }

        private void ApplyLayout()
        {
            if (_box.GetThemeConstant("separation") != (_appliedGap ?? _gap) ||
                !_box.Scale.IsEqualApprox(_appliedScale ?? _scale) ||
                !_box.PivotOffset.IsEqualApprox(_appliedPivot ?? _pivot))
                throw new InvalidOperationException("ChoicesContainer layout changed externally.");

            var buttons = _box.GetChildren().OfType<NRestSiteButton>()
                .Where(button => !button.IsQueuedForDeletion() && button.Visible).ToArray();
            if (buttons.Length == 0)
            {
                Restore();
                return;
            }

            // Mixed/custom layouts are left to their owner.
            if (_box.Alignment != BoxContainer.AlignmentMode.Center ||
                _box.GetChildren().OfType<Control>().Any(node =>
                    node.Visible && !node.IsQueuedForDeletion() && node is not NRestSiteButton) ||
                buttons.Any(button => button.Size.X <= 0 || button.Size.Y <= 0))
            {
                Restore();
                return;
            }

            var canvas = _parent.GetGlobalTransformWithCanvas();
            var parentBounds = _viewport.GetVisibleRect().Grow(-SafetyMargin);
            if (!Mathf.IsZeroApprox(canvas.X.Y) || !Mathf.IsZeroApprox(canvas.Y.X) ||
                canvas.X.X <= 0 || canvas.Y.Y <= 0 || _scale.X <= 0 || _scale.Y <= 0)
                return;

            float buttonWidth = buttons.Sum(button => button.Size.X);
            int gaps = buttons.Length - 1;
            float hover = buttons.Max(button => button.Size.X) * HoverAllowance;
            // The HBox is center-anchored and centered internally. Its minimum width may
            // change on the next sort, but this center remains fixed with symmetric growth.
            var center = _box.Size / 2;
            var originalCenter = canvas * (_box.Position + _pivot + (center - _pivot) * _scale);
            float unit = _scale.X * canvas.X.X;
            float originalHalfWidth = (buttonWidth + gaps * _gap + 2 * hover) * unit / 2;
            float left = originalCenter.X - originalHalfWidth;
            float right = originalCenter.X + originalHalfWidth;
            if (_appliedGap is null)
            {
                left = originalCenter.X + (buttons.Min(button => button.Position.X) - center.X - hover) * unit;
                right = originalCenter.X + (buttons.Max(button => button.Position.X + button.Size.X) - center.X + hover) * unit;
            }

            if (left >= parentBounds.Position.X && right <= parentBounds.End.X)
            {
                Restore();
                return;
            }

            var layoutCenter = canvas * (_box.Position + center);
            float available = 2 * Mathf.Min(layoutCenter.X - parentBounds.Position.X,
                parentBounds.End.X - layoutCenter.X) / (canvas.X.X * _scale.X);
            if (available <= 0) return;
            var (gap, factor, remaining) = FitRow(buttonWidth + 2 * hover, gaps, _gap, available);

            // The parent is a plain Control and does not reset this HBox transform.
            // All native buttons remain direct children, with their own tweens intact.
            SetGap(gap);
            if (factor < 1f)
            {
                _box.PivotOffset = center;
                _appliedPivot = center;
                _box.Scale = _scale * factor;
                _appliedScale = _box.Scale;
            }
            else
            {
                RestoreTransform();
            }

            float overflow = remaining * unit;
            if (overflow > 0.5f && !_reportedOverflow)
            {
                _reportedOverflow = true;
                MainFile.Logger.Warn($"[Rest layout] Single row still overflows: {buttons.Length} options, " +
                    $"available={available * _scale.X * canvas.X.X:F1}, gap={gap}, scale={factor:F2}, remaining={overflow:F1}.");
            }
        }

        private void SetGap(int gap)
        {
            if (gap == _gap)
            {
                if (_appliedGap is int owned && _box.GetThemeConstant("separation") == owned)
                {
                    if (_hadGapOverride) _box.AddThemeConstantOverride("separation", _gap);
                    else _box.RemoveThemeConstantOverride("separation");
                }
                _appliedGap = null;
            }
            else if (gap != _appliedGap)
            {
                _box.AddThemeConstantOverride("separation", gap);
                _appliedGap = gap;
            }
        }

        private void RestoreTransform()
        {
            if (_appliedScale is Vector2 scale && _box.Scale.IsEqualApprox(scale)) _box.Scale = _scale;
            if (_appliedPivot is Vector2 pivot && _box.PivotOffset.IsEqualApprox(pivot)) _box.PivotOffset = _pivot;
            _appliedScale = null;
            _appliedPivot = null;
        }

        private void Restore()
        {
            SetGap(_gap);
            RestoreTransform();
        }

        private void Stop()
        {
            if (_stopped) return;
            _stopped = true;
            if (GodotObject.IsInstanceValid(_viewport)) _viewport.SizeChanged -= QueueRefresh;
            if (GodotObject.IsInstanceValid(_room)) _room.TreeExiting -= Stop;
            if (!GodotObject.IsInstanceValid(_box)) return;
            _box.SortChildren -= QueueRefresh;
            Restore();
        }
    }
}
