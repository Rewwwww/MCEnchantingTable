using BaseLib.Config;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.ThirdParty;
using MCEnchantingTable.MCEnchantingTableCode.UI.Compatibility;
using MCEnchantingTable.MCEnchantingTableCode.Enchanting.Compatibility;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace MCEnchantingTable.MCEnchantingTableCode.Config;

/// <summary>Content of the existing BaseLib settings page; no second menu or persistence.</summary>
internal static class UnifiedSettingsUi
{
    private const int SectionIndent = 20;

    private static LocString Loc(string key) => new("settings_ui", "MCENCHANTINGTABLE-V2." + key);
    private static string Text(string key) => Loc(key).GetFormattedText();
    private static string FormatText(string key, params (string Name, string Value)[] values)
    {
        LocString text = Loc(key);
        foreach ((string name, string value) in values) text.Add(name, value);
        return text.GetFormattedText();
    }

    internal static void Build(GameplaySettings settings, Control parent) => Build(settings, parent, []);

    private static void Build(GameplaySettings settings, Control parent, Dictionary<string, bool> expanded)
    {
        VBoxContainer body = new() { Name = "UnifiedGameplaySettings", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        parent.AddChild(body); // BaseLib supplies the scrolling viewport.
        bool rebuildQueued = false;
        void QueueRebuild()
        {
            if (rebuildQueued) return;
            rebuildQueued = true;
            Callable.From(Rebuild).CallDeferred();
        }
        void Rebuild()
        {
            if (!GodotObject.IsInstanceValid(parent) || !GodotObject.IsInstanceValid(body)) return;
            parent.RemoveChild(body);
            body.QueueFree();
            Build(settings, parent, expanded);
            GameplaySettings.SetupFocusNeighbors(parent);
        }

        VBoxContainer Section(Control owner, string key, string title, bool collapsed = false, Action<VBoxContainer>? populate = null)
        {
            var section = settings.CreateSettingsSection(!expanded.GetValueOrDefault(key, !collapsed));
            // Keep BaseLib's arrow, focus, sounds and expansion lifecycle. Only the dynamic title differs.
            var label = section.FindChildren("*", "", true, false).OfType<RichTextLabel>().Single();
            ConfigureText(label);
            label.Text = "[b]" + title + "[/b]";
            int titleSize = owner == body ? 28 : 24;
            label.AddThemeFontSizeOverride("normal_font_size", titleSize);
            label.AddThemeFontSizeOverride("bold_font_size", titleSize);
            for (Node? node = label.GetParent(); node is Control control && node != section; node = node.GetParent())
                control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            bool populated = false;
            void Populate()
            {
                if (populated || populate is null) return;
                populated = true;
                populate(section.ContentContainer);
                Callable.From(() => { if (GodotObject.IsInstanceValid(parent)) GameplaySettings.SetupFocusNeighbors(parent); }).CallDeferred();
            }
            section.OnToggled += value =>
            {
                expanded[key] = value;
                if (value) Populate();
            };
            if (owner == body)
                owner.AddChild(section);
            else
            {
                var indent = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                indent.AddThemeConstantOverride("margin_left", SectionIndent);
                owner.AddChild(indent);
                indent.AddChild(section);
            }
            if (expanded.GetValueOrDefault(key, !collapsed)) Populate();
            return section.ContentContainer;
        }

        var modes = Section(body, "modes", Text("modes"));
        foreach (var property in typeof(ModeSettings).GetProperties())
        {
            Toggle(settings, modes, Text("mode" + property.Name),
                (bool)property.GetValue(GameplaySettings.LocalCurrent.Modes)!,
                value => settings.Edit(config => property.SetValue(config.Modes, value)));
        }
        var customHint = new Label
        {
            Text = Text("customModeHint"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(1, 1, 1, 0.7f)
        };
        customHint.AddThemeFontSizeOverride("font_size", 18);
        modes.AddChild(customHint);
        var dropRules = Section(body, "bookDropRules", Text("bookDropRules"));
        var standard = Section(dropRules, "standardDropRules", Text("standardDropRules"));
        foreach (string name in new[] { nameof(BookGainSettings.Act1NormalCombatsPerReward), nameof(BookGainSettings.Act2NormalCombatsPerReward), nameof(BookGainSettings.Act3NormalCombatsPerReward), nameof(BookGainSettings.NormalCombatBookRewardAmount), nameof(BookGainSettings.EliteBookRewardAmount), nameof(BookGainSettings.BossBookRewardAmount) })
        {
            var property = typeof(BookGainSettings).GetProperty(name)!;
            Number(settings, standard, Text(name), (int)property.GetValue(GameplaySettings.LocalCurrent.BookGain)!,
                name.Contains("PerReward", StringComparison.Ordinal) ? 1 : 0, 20, 1,
                n => settings.Edit(c => property.SetValue(c.BookGain, (int)n)));
        }
        Toggle(settings, standard, Text("remainder"), GameplaySettings.LocalCurrent.BookGain.RemainderCompensation,
            b => settings.Edit(c => c.BookGain.RemainderCompensation = b));
        Hint(standard, Text("remainderHint"));

        var blitz = Section(dropRules, "blitzDropRules", Text("modeBlitz"));
        foreach (var property in typeof(BlitzDropSettings).GetProperties())
        {
            string labelKey = property.Name switch
            {
                nameof(BlitzDropSettings.Monster) => nameof(BookGainSettings.NormalCombatBookRewardAmount),
                nameof(BlitzDropSettings.Elite) => nameof(BookGainSettings.EliteBookRewardAmount),
                nameof(BlitzDropSettings.Boss) => nameof(BookGainSettings.BossBookRewardAmount),
                _ => throw new InvalidOperationException($"No book drop label for {property.Name}.")
            };
            Number(settings, blitz, Text(labelKey),
                (int)property.GetValue(GameplaySettings.LocalCurrent.BlitzDrops)!, 0, 20, 1,
                value => settings.Edit(config => property.SetValue(config.BlitzDrops, (int)value)));
        }
        var candidates = Section(body, "candidates", Text("candidates"));
        for (int bandIndex = 0; bandIndex < GameplaySettings.LocalCurrent.CandidateGeneration.BookCountBands.Count; bandIndex++)
        {
            int b = bandIndex;
            var band = GameplaySettings.LocalCurrent.CandidateGeneration.BookCountBands[b];
            string minBooks = band.MinBookCount.ToString(System.Globalization.CultureInfo.CurrentCulture);
            string bandTitle = band.MaxBookCount.HasValue
                ? FormatText("band", ("Min", minBooks), ("Max", band.MaxBookCount.Value.ToString(System.Globalization.CultureInfo.CurrentCulture)))
                : FormatText("bandOpen", ("Min", minBooks));
            var bandBody = Section(candidates, "band:" + b, bandTitle, collapsed: true);
            if (band.MaxBookCount.HasValue)
                Number(settings, bandBody, Text("upperBound"), band.MaxBookCount.Value, band.MinBookCount,
                    GameplaySettings.LocalCurrent.CandidateGeneration.BookCountBands[b + 1].MaxBookCount - 1 ?? 9999, 1,
                    n =>
                    {
                        settings.Edit(c =>
                        {
                            c.CandidateGeneration.BookCountBands[b].MaxBookCount = (int)n;
                            c.CandidateGeneration.BookCountBands[b + 1].MinBookCount = (int)n + 1;
                        });
                        QueueRebuild();
                    });
            Number(settings, bandBody, Text("slots"), band.Slots.Count, 1, 3, 1, n =>
            {
                settings.Edit(c =>
                {
                    var slots = c.CandidateGeneration.BookCountBands[b].Slots;
                    var defaults = DefaultSettingsFactory.CreateDefaultConfig().CandidateGeneration.BookCountBands;
                    var template = defaults[Math.Min(b, defaults.Count - 1)].Slots;
                    while (slots.Count < (int)n) slots.Add(new SlotSettings { LevelWeights = new(template[Math.Min(slots.Count, template.Count - 1)].LevelWeights) });
                    while (slots.Count > (int)n) slots.RemoveAt(slots.Count - 1);
                });
                QueueRebuild();
            });
            for (int slotIndex = 0; slotIndex < band.Slots.Count; slotIndex++)
            {
                int s = slotIndex;
                Header(bandBody, FormatText("slotProbability", ("Slot", (s + 1).ToString(System.Globalization.CultureInfo.CurrentCulture))), 26);
                Dictionary<string, NativeSettingsSlider> controls = [];
                foreach (string level in GameplayConfigCodec.Levels)
                {
                    NativeSettingsSlider slider = new(band.Slots[s].LevelWeights.GetValueOrDefault(level) * 100, 0, 100, 1, percent: true);
                    controls[level] = slider;
                    AddSetting(settings, bandBody, FormatText("levelProbability", ("Level", level)), slider);
                    slider.ValueChanged += n =>
                    {
                        settings.Edit(c =>
                        {
                            var weights = c.CandidateGeneration.BookCountBands[b].Slots[s].LevelWeights;
                            string[] other = GameplayConfigCodec.Levels.Where(l => l != level).ToArray();
                            float rest = other.Sum(l => weights.GetValueOrDefault(l));
                            weights[level] = (float)n / 100;
                            foreach (string l in other)
                                weights[l] = (1 - weights[level]) * (rest > 0 ? weights.GetValueOrDefault(l) / rest : 1f / other.Length);
                            foreach ((string l, NativeSettingsSlider control) in controls) control.SetValueWithoutSignal(weights.GetValueOrDefault(l) * 100);
                        });
                    };
                }
            }
        }
        var repeatWeights = Section(candidates, "repeatWeights", Text("repeatWeights"), collapsed: true);
        var repeatHint = ModConfig.CreateRawLabelControl(Text("repeatWeightDescription"), 22);
        ConfigureText(repeatHint);
        repeatHint.Modulate = new Color(1, 1, 1, 0.7f);
        repeatWeights.AddChild(repeatHint);
        foreach (string name in new[] { nameof(RepeatWeightSettings.SecondOccurrence), nameof(RepeatWeightSettings.ThirdAndLaterOccurrence) })
        {
            var property = typeof(RepeatWeightSettings).GetProperty(name)!;
            Number(settings, repeatWeights, Text(name), (float)property.GetValue(GameplaySettings.LocalCurrent.CandidateGeneration.RepeatWeights)!, 0, 1, 0.05,
                n => settings.Edit(c => property.SetValue(c.CandidateGeneration.RepeatWeights, (float)n)));
        }

        var enchantments = Section(body, "enchantments", Text("enchantments"));
        for (int index = 0; index < GameplaySettings.LocalCurrent.Enchantments.Count; index++)
        {
            int i = index;
            var enchantment = GameplaySettings.LocalCurrent.Enchantments[i];
            string title = new LocString("enchantments", enchantment.Id + ".title").GetFormattedText();
            var enchantBody = Section(enchantments, "enchant:" + enchantment.Id, title, collapsed: true);
            foreach (string level in GameplayConfigCodec.Levels)
            {
                NativeSettingsTickbox enabled = new(() => GameplaySettings.LocalCurrent.Enchantments[i].Levels[level].Enabled,
                    value => settings.Edit(c => c.Enchantments[i].Levels[level].Enabled = value));
                AddSetting(settings, enchantBody, FormatText("levelEnabled", ("Level", level)), enabled);
                if (EnchantmentMetadata.UsesAmount(enchantment.Id))
                {
                    Number(settings, enchantBody, FormatText("levelAmount", ("Level", level)), enchantment.Levels[level].Amount, 1, 999, 1,
                        n => settings.Edit(c => c.Enchantments[i].Levels[level].Amount = (int)n));
                }
            }
        }
        var entrances = Section(body, "entrances", Text("entrances"));
        Entrance("campfire", c => c.Campfire);
        Toggle(settings, entrances, Text("adaptiveRestLayout"), RestSiteVisualSettings.Enabled,
            RestSiteVisualSettings.SetEnabled);
        var layoutHint = ModConfig.CreateRawLabelControl(Text("adaptiveRestLayoutHint"), 18);
        ConfigureText(layoutHint);
        layoutHint.Modulate = new Color(1, 1, 1, 0.7f);
        entrances.AddChild(layoutHint);
        Entrance("ancient", c => c.Ancient);
        void Entrance(string key, Func<GameplayConfig, EntranceSettings> section)
        {
            Header(entrances, Text(key), 26);
            Toggle(settings, entrances, Text(key + "Enabled"), section(GameplaySettings.LocalCurrent).Enabled,
                value => settings.Edit(c => section(c).Enabled = value));
            Number(settings, entrances, Text("healPercent"), (double)section(GameplaySettings.LocalCurrent).HealPercent, 0, 100, 1,
                value => settings.Edit(c => section(c).HealPercent = (decimal)value));
        }

        var third = Section(body, "third-party", Text("thirdTitle"));
        var preferences = GameplaySettings.LocalThirdParty;
        var refresh = new List<Action>();
        void ChangeThird(Action<ThirdPartyPreferences> edit)
        {
            settings.EditThirdParty(edit);
            foreach (var update in refresh) update();
        }
        Hint(third, Text("thirdLocalHint"));
        Toggle(settings, third, Text("thirdEnabled"), preferences.Enabled, value => ChangeThird(p => p.Enabled = value));
        Number(settings, third, Text("thirdPerBook"), preferences.PerBookPercent, 0, 100, 1,
            value => ChangeThird(p => p.PerBookPercent = (int)value), true);
        Number(settings, third, Text("thirdCap"), preferences.Cap, 0, 999, 1,
            value => ChangeThird(p => p.Cap = (int)value));
        Number(settings, third, Text("thirdDecay"), preferences.DecayPercent, 0, 100, 1,
            value => ChangeThird(p => p.DecayPercent = (int)value), true);
        Hint(third, Text("thirdDecayHint"));
        // Only the management counters need live metadata here. A broken directory
        // must not prevent changing the global switch or restoring defaults.
        try { BuildManagement(); }
        catch (Exception e) { MainFile.Logger.Warn($"Third-party settings directory unavailable: {e.Message}"); }

        void BuildManagement()
        {
            var entries = RegisteredEnchantmentCatalog.Entries.Where(e => e.Identity.Origin == ModelOrigin.ThirdParty).ToArray();
            var sources = entries.GroupBy(e => e.Identity.ModId!, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
            var rejected = new Dictionary<ModelIdentity, string>();
            var pool = new ThirdPartyPool(entries, new(), rejected);
            Section(third, "third-party/manage", FormatText("thirdManage",
                ("Mods", sources.Length.ToString())), true, management =>
            {
                if (sources.Length == 0) { Hint(management, Text("thirdEmpty")); return; }
                Dictionary<string, EnchantmentModel> models;
                try
                {
                    models = ThirdPartyPool.Unique(ModelDb.All.OfType<EnchantmentModel>(), model => model.Id.ToString())
                        .ToDictionary(model => model.Id.ToString(), StringComparer.Ordinal);
                }
                catch (Exception e)
                {
                    MainFile.Logger.Warn($"Third-party settings model lookup unavailable: {e.Message}");
                    return;
                }
                foreach (var source in sources)
                {
                    var first = source.First().Identity;
                    string sourceName = source.Key;
                    if (models.TryGetValue(first.Id, out var model))
                        sourceName = MegaCrit.Sts2.Core.Modding.AssemblyInfo.ModForType(model.GetType(), out _)?.manifest?.name ?? source.Key;
                    var sourceBody = Section(management, "third-party/mod/" + source.Key, SafeTitle(sourceName));
                    Hint(sourceBody, FormatText("thirdCounts", ("Found", source.Count().ToString())));
                    Toggle(settings, sourceBody, Text("thirdSourceEnabled"), preferences.Sources.GetValueOrDefault(source.Key, true),
                        value => ChangeThird(p => ThirdPartyPreferences.Set(p.Sources, source.Key, value, true)));
                    Section(sourceBody, "third-party/list/" + source.Key, Text("thirdModels"), true, list =>
                    {
                        foreach (var entry in source)
                        {
                            string key = ThirdPartySettings.Key(entry.Identity);
                            bool ready = pool.Contains(entry.Identity);
                            models.TryGetValue(entry.Identity.Id, out var canonical);
                            string title = SafeLoc(canonical, ".title") ?? entry.Identity.Id;
                            Section(list, "third-party/model/" + key, SafeTitle(title), true, detail =>
                            {
                                var description = SafeLoc(canonical, ".description", pool.RuleForDisplay(entry.Identity));
                                if (description is not null)
                                {
                                    var label = ModConfig.CreateRawLabelControl(description, 18);
                                    ConfigureText(label);
                                    detail.AddChild(label);
                                }
                                if (KnownRuntimeIssues.HasRestoreCondition(entry.Identity)) Hint(detail, Text("thirdRestoreConditionHint"));
                                if (ready && !entry.DefaultEnabled) Hint(detail, Text(KnownRuntimeIssues.RequiresOptIn(entry.Identity)
                                    ? "thirdRuntimeIssueHint" : "thirdSupplementHint"));
                                var status = Hint(detail, "");
                                void RefreshStatus()
                                {
                                    string state = !ready ? "thirdPaused"
                                        : !preferences.Enabled ? "thirdGlobalOff" : !preferences.Sources.GetValueOrDefault(source.Key, true) ? "thirdSourceOff"
                                        : !preferences.EnabledModels.GetValueOrDefault(key, entry.DefaultEnabled) ? "thirdModelOff"
                                        : preferences.Positions.GetValueOrDefault(key, 7) == 0 ? "thirdNoSlots" : "thirdReady";
                                    status.Text = Text(state);
                                }
                                refresh.Add(RefreshStatus);
                                RefreshStatus();
                                if (!ready)
                                {
                                    rejected.TryGetValue(entry.Identity, out var reason);
                                    MainFile.Logger.Warn($"Unavailable enchantment {entry.Identity.Id}: {reason ?? "UnavailableIdentity"}; {string.Join(", ", entry.Evidence.Diagnostics)}");
                                    Hint(detail, Text(SettingsPresentation.Reason(entry, reason)));
                                    return;
                                }
                                Toggle(settings, detail, Text("thirdModelEnabled"),
                                    preferences.EnabledModels.GetValueOrDefault(key, entry.DefaultEnabled),
                                    value => ChangeThird(p => p.EnabledModels[key] = value));
                                for (int position = 0; position < 3; position++)
                                {
                                    int bit = 1 << position;
                                    Toggle(settings, detail, Text("thirdSlot" + (position + 1)),
                                        (preferences.Positions.GetValueOrDefault(key, 7) & bit) != 0, value => ChangeThird(p =>
                                        {
                                            int mask = p.Positions.GetValueOrDefault(key, 7);
                                            ThirdPartyPreferences.Set(p.Positions, key, value ? mask | bit : mask & ~bit, 7);
                                        }));
                                }
                            });
                        }
                    });
                }
            });
        }

        // One centered native BaseLib button; confirmation and reset behavior remain unchanged.
        var reset = settings.CreateSettingsButton(Text("reset"), async () =>
        {
            NGenericPopup? popup = NGenericPopup.Create();
            if (popup is null || NModalContainer.Instance is null) return;
            NModalContainer.Instance.Add(popup);
            if (await popup.WaitForConfirmation(Loc("resetBody"), Loc("resetTitle"), Loc("cancel"), Loc("restore")))
            {
                settings.ResetAll();
                RestSiteVisualSettings.SetEnabled(true);
                QueueRebuild();
            }
        });
        reset.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        MarginContainer resetMargin = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        resetMargin.AddThemeConstantOverride("margin_top", 32);
        resetMargin.AddThemeConstantOverride("margin_bottom", 32);
        resetMargin.AddChild(reset);
        body.AddChild(resetMargin);
    }

    private static Label Hint(Control parent, string text)
    {
        Label label = new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.75f) };
        label.AddThemeFontSizeOverride("font_size", 18);
        parent.AddChild(label);
        return label;
    }

    private static string SafeTitle(string text) => text.Replace("[", "［").Replace("]", "］");

    private static string? SafeLoc(EnchantmentModel? model, string suffix, ParameterRule? rule = null)
    {
        if (model is null) return null;
        try
        {
            var loc = LocString.GetIfExists("enchantments", model.Id.Entry + suffix);
            // Formatting a static string does not instantiate dynamic variables or run model hooks.
            if (loc is null) return null;
            string raw = loc.GetRawText();
            if (!raw.Contains('{') && !raw.Contains('}')) return loc.GetFormattedText();
            return suffix == ".description" ? SettingsPresentation.Description(raw, rule) : null;
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Third-party settings text unavailable for {model.Id}: {exception.Message}");
            return null;
        }
    }

    private static void ConfigureText(RichTextLabel text)
    {
        text.FitContent = true;
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        text.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static void Header(Control parent, string text, int size = 32)
    {
        var label = ModConfig.CreateRawLabelControl(text, size);
        ConfigureText(label);
        parent.AddChild(label);
    }
    private static void AddSetting(GameplaySettings settings, Control parent, string label, Control setting)
    {
        var text = ModConfig.CreateRawLabelControl(label, 28);
        ConfigureText(text);
        text.CustomMinimumSize = new Vector2(0, 64);
        MarginContainer labelArea = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        labelArea.AddThemeConstantOverride("margin_right", 416);
        labelArea.AddChild(text);
        var row = settings.CreateSettingsRow("SettingRow", labelArea, setting);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddThemeConstantOverride("margin_left", 16);
        row.AddThemeConstantOverride("margin_right", 32);
        parent.AddChild(row);
        parent.AddChild(settings.CreateSettingsDivider());
    }
    private static void Number(GameplaySettings settings, Control parent, string label, double value, double min, double max, double step, Action<double> changed, bool percent = false)
    {
        NativeSettingsSlider slider = new(value, min, max, step, percent);
        AddSetting(settings, parent, label, slider);
        slider.ValueChanged += changed;
    }
    private static void Toggle(GameplaySettings settings, Control parent, string label, bool value, Action<bool> changed)
    {
        NativeSettingsTickbox button = new(() => value, changed);
        AddSetting(settings, parent, label, button);
    }
}
