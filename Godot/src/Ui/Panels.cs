using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.App;
using Nexoria.GodotApp.Game;

namespace Nexoria.GodotApp.Ui
{
    // ============================== PERSONAGEM (+ opções) ==============================
    public sealed class CharacterPanel : MenuPanel
    {
        RichTextLabel _race;
        Label _info, _stats, _desc, _points, _status;
        Label[] _values;
        Button[] _plus1, _plus5;
        ConfirmButton _reset, _change, _wipe;
        OptionButton _lang;
        Button _gfx, _aim, _body;

        protected override void Build()
        {
            HBoxContainer row = Ui.HBox(Root, UiTheme.Space3);

            ScrollContainer leftScroll = Ui.Scroll(row);
            leftScroll.CustomMinimumSize = new Vector2(500f, 0f);
            leftScroll.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            PanelContainer left = Ui.Card(leftScroll, UiTheme.SurfaceRaised);
            left.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            VBoxContainer lv = Ui.VBox(left, UiTheme.Space1);
            _race = Ui.Rich(lv, "", UiTheme.HeadingSize);
            _info = Ui.Label(lv, "", UiTheme.BodySize, UiTheme.TextSecondary);
            _stats = Ui.Label(lv, "", UiTheme.BodySize, UiTheme.TextPrimary);
            _desc = Ui.Label(lv, "", UiTheme.SmallSize, UiTheme.TextSecondary);
            _reset = new ConfirmButton(lv, Loc.F("char.reset", GameRules.AttributeResetCostRubies), ButtonKind.Danger, OnReset);
            _change = new ConfirmButton(lv, Loc.F("char.change_race", GameRules.FirstRaceChangeCostRubies, GameRules.RaceChangeUnlockLevel), ButtonKind.Secondary, OnChangeRace);
            _status = Ui.Label(lv, "", UiTheme.SmallSize, UiTheme.Accent);

            // Opções do aparelho
            Ui.Label(lv, Loc.T("lang.title"), UiTheme.BodySize, UiTheme.TextSecondary);
            _lang = Ui.Add(lv, new OptionButton());
            _lang.CustomMinimumSize = new Vector2(0f, UiTheme.ButtonHeight);
            for (int i = 0; i < Languages.All.Count; i++)
            {
                _lang.AddItem(Languages.All[i].NativeName, i);
                if (Languages.All[i].Code == GameText.Current) _lang.Selected = i;
            }
            _lang.ItemSelected += OnLanguage;
            Ui.Label(lv, Loc.T("lang.note"), UiTheme.SmallSize, UiTheme.TextSecondary);
            _gfx = Ui.Button(lv, "", ButtonKind.Secondary, () => { GraphicsQuality.Cycle(); Menu.Touch(); });
            _aim = Ui.Button(lv, "", ButtonKind.Secondary, () => { Player.AutoAim = !Player.AutoAim; Settings.SetString("aim", Player.AutoAim ? "auto" : "manual"); Menu.Touch(); });
            _body = Ui.Button(lv, "", ButtonKind.Secondary, () => { Settings.SetString("body", Settings.GetString("body", "m") == "f" ? "m" : "f"); Menu.Touch(); });
            _wipe = new ConfirmButton(lv, Loc.T("off.reset"), ButtonKind.Danger, OnWipe);

            ScrollContainer rightScroll = Ui.Scroll(row);
            VBoxContainer right = Ui.VBox(rightScroll, UiTheme.Space1);
            right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _points = Ui.Label(right, "", UiTheme.HeadingSize, UiTheme.Accent);

            int n = AttributeSet.Count;
            _values = new Label[n];
            _plus1 = new Button[n];
            _plus5 = new Button[n];
            for (int i = 0; i < n; i++)
            {
                AttributeType a = (AttributeType)i;
                PanelContainer line = Ui.Card(right, UiTheme.SurfaceRaised, UiTheme.Space2);
                HBoxContainer h = Ui.HBox(line, UiTheme.Space2);
                RichTextLabel label = Ui.Rich(h, Ui.Bold(Loc.AttributeName(a)) + "\n" + Ui.Colored(Loc.T("attr." + a + ".desc"), UiTheme.TextSecondary), UiTheme.SmallSize);
                label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                _values[i] = Ui.Label(h, "0", UiTheme.HeadingSize, UiTheme.TextPrimary, HorizontalAlignment.Center);
                _values[i].CustomMinimumSize = new Vector2(80f, 0f);
                _values[i].VerticalAlignment = VerticalAlignment.Center;
                _plus1[i] = Ui.Button(h, "+1", ButtonKind.Secondary, () => Allocate(a, 1));
                _plus1[i].CustomMinimumSize = new Vector2(84f, UiTheme.ButtonHeight);
                _plus5[i] = Ui.Button(h, "+5", ButtonKind.Secondary, () => Allocate(a, 5));
                _plus5[i].CustomMinimumSize = new Vector2(84f, UiTheme.ButtonHeight);
            }
        }

        void Allocate(AttributeType a, int amount)
        {
            int n = Mathf.Min(amount, S.Profile.UnspentPoints);
            if (n > 0) S.TryAllocate(a, n);
        }

        void OnReset()
        {
            _status.Text = S.TryResetAttributes() ? Loc.T("char.reset_ok")
                : S.Profile.Attributes.Total == 0 ? Loc.T("char.reset_nothing") : Loc.T("msg.not_enough_rubies");
        }

        void OnChangeRace()
        {
            RaceId before = S.Profile.Race;
            RaceChangeResult r = S.TryChangeRace();
            if (r == RaceChangeResult.LevelTooLow) _status.Text = Loc.F("char.change_level", GameRules.RaceChangeUnlockLevel);
            else if (r == RaceChangeResult.NotEnoughRubies) _status.Text = Loc.T("msg.not_enough_rubies");
            else if (S.Profile.Race == before) _status.Text = Loc.F("char.change_same", Loc.RaceName(before));
            else _status.Text = Loc.F("char.change_ok", Loc.RaceName(S.Profile.Race), Loc.RaceRarityName(S.Race.Rarity));
        }

        void OnLanguage(long index)
        {
            string code = Languages.All[(int)index].Code;
            Settings.SetString("lang", code);
            GameText.Apply(code);   // o menu percebe a mudança e se remonta no próximo quadro
        }

        /// <summary>Apaga o save local e reinicia a cena: nasce um personagem novo (raça sorteada de novo).</summary>
        void OnWipe()
        {
            Main.Instance.WipeAndRestart();
        }

        public override void Refresh()
        {
            CharacterProfile p = S.Profile;
            RaceDefinition race = S.Race;
            _race.Text = Ui.Colored(Loc.RaceName(race.Id), UiTheme.RaceRarity(race.Rarity)) + "  " + Ui.Colored(Loc.RaceRarityName(race.Rarity), UiTheme.TextSecondary);
            string xp = p.XpLocked ? Loc.T("char.xp_locked") : Loc.F("char.xp", p.Xp, XpCurve.ToNext(p.Level));
            _info.Text = Loc.F("char.level", p.Level, GameRules.MaxLevel) + "   ·   " + xp + "\n" + Loc.F("char.evolution", p.Evolution.Stage, RacialEvolution.MaxStage);
            _stats.Text = Texts.Stats(Player.Stats);
            _desc.Text = Texts.Passives(race.Id, p.Evolution.Stage);
            _points.Text = Loc.F("char.points", p.UnspentPoints);

            bool hasPoints = p.UnspentPoints > 0;
            for (int i = 0; i < AttributeSet.Count; i++)
            {
                _values[i].Text = p.Attributes.Get((AttributeType)i).ToString();
                _plus1[i].Disabled = !hasPoints;
                _plus5[i].Disabled = !hasPoints;
            }
            _reset.Button.Disabled = p.Attributes.Total == 0 || p.Wallet.Rubies < GameRules.AttributeResetCostRubies;
            _change.Button.Disabled = p.Level < GameRules.RaceChangeUnlockLevel || p.Wallet.Rubies < GameRules.RaceChangeCost(p.RaceChangesDone);
            _gfx.Text = Loc.T(GraphicsPresets.LabelKey(GraphicsQuality.Current));
            _aim.Text = Loc.T(Player.AutoAim ? "pv.aim_auto" : "pv.aim_manual");
            _body.Text = Loc.T(Settings.GetString("body", "m") == "f" ? "pv.body_f" : "pv.body_m");
        }
    }

    // ============================== INVENTÁRIO ==============================
    public sealed class InventoryPanel : MenuPanel
    {
        const int Columns = 8;
        const float Cell = 92f;

        Label _title, _meta, _status;
        RichTextLabel _name, _details;
        Button[] _cells, _equipRows;
        ColorRect[] _cellBar;
        Button _use, _upgrade, _discardOne;
        ConfirmButton _discardAll;
        int _selInv = -1, _selEquip = -1;

        protected override void Build()
        {
            HBoxContainer row = Ui.HBox(Root, UiTheme.Space3);

            VBoxContainer left = Ui.VBox(row, UiTheme.Space2);
            left.CustomMinimumSize = new Vector2(Columns * Cell + (Columns - 1) * UiTheme.Space1 + 24f, 0f);
            HBoxContainer top = Ui.HBox(left, UiTheme.Space2);
            _title = Ui.Label(top, "", UiTheme.HeadingSize, UiTheme.TextPrimary);
            _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Button sort = Ui.Button(top, Loc.T("inv.sort"), ButtonKind.Secondary, () => { S.Inventory.Sort(); ClearSelection(); });
            sort.CustomMinimumSize = new Vector2(180f, UiTheme.ButtonHeight);

            ScrollContainer scroll = Ui.Scroll(left);
            GridContainer grid = Ui.Add(scroll, new GridContainer { Columns = Columns });

            int cap = S.Inventory.Capacity;
            _cells = new Button[cap];
            _cellBar = new ColorRect[cap];
            for (int i = 0; i < cap; i++)
            {
                int index = i;
                Button b = Ui.Button(grid, "", ButtonKind.Secondary, () => SelectInventory(index));
                b.CustomMinimumSize = new Vector2(Cell, Cell);
                b.ClipText = true;
                b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                b.AddThemeFontSizeOverride("font_size", 14);
                ColorRect bar = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
                bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
                bar.OffsetBottom = 5f;
                b.AddChild(bar);
                _cells[i] = b;
                _cellBar[i] = bar;
            }

            ScrollContainer rightScroll = Ui.Scroll(row);
            PanelContainer right = Ui.Card(rightScroll, UiTheme.SurfaceRaised);
            right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            VBoxContainer rv = Ui.VBox(right, UiTheme.Space1);
            Ui.Label(rv, Loc.T("inv.equipped"), UiTheme.BodySize, UiTheme.TextSecondary);
            _equipRows = new Button[Equipment.SlotCount];
            for (int i = 0; i < Equipment.SlotCount; i++)
            {
                int slot = i;
                _equipRows[i] = Ui.Button(rv, "", ButtonKind.Secondary, () => SelectEquip(slot));
                _equipRows[i].Alignment = HorizontalAlignment.Left;
            }
            _name = Ui.Rich(rv, "", UiTheme.HeadingSize);
            _meta = Ui.Label(rv, "", UiTheme.SmallSize, UiTheme.TextSecondary);
            _details = Ui.Rich(rv, "", UiTheme.SmallSize);

            HBoxContainer actions = Ui.HBox(rv, UiTheme.Space1);
            _use = Ui.Button(actions, Loc.T("inv.use"), ButtonKind.Primary, OnUse);
            _upgrade = Ui.Button(actions, Loc.T("inv.upgrade"), ButtonKind.Secondary, OnUpgrade);
            _use.SizeFlagsHorizontal = _upgrade.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            HBoxContainer actions2 = Ui.HBox(rv, UiTheme.Space1);
            _discardOne = Ui.Button(actions2, Loc.T("inv.discard_one"), ButtonKind.Secondary, () => Discard(false));
            _discardAll = new ConfirmButton(actions2, Loc.T("inv.discard_all"), ButtonKind.Danger, () => Discard(true));
            _discardOne.SizeFlagsHorizontal = _discardAll.Button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _status = Ui.Label(rv, "", UiTheme.SmallSize, UiTheme.Accent);
        }

        void ClearSelection() { _selInv = -1; _selEquip = -1; _discardAll.Reset(); }
        void SelectInventory(int i) { _selInv = i; _selEquip = -1; _status.Text = ""; _discardAll.Reset(); Refresh(); }
        void SelectEquip(int i) { _selEquip = i; _selInv = -1; _status.Text = ""; _discardAll.Reset(); Refresh(); }

        void OnUse()
        {
            if (_selEquip >= 0)
            {
                EquipResult r = S.Unequip((EquipSlot)_selEquip);
                _status.Text = r == EquipResult.InventoryFull ? Loc.T("msg.inventory_full") : Loc.T("msg.unequipped");
                if (r == EquipResult.Ok) ClearSelection();
                Refresh();
                return;
            }
            if (_selInv < 0) return;
            switch (S.UseItem(_selInv))
            {
                case UseItemResult.Equipped: _status.Text = Loc.T("msg.equipped"); break;
                case UseItemResult.PotionApplied: _status.Text = Loc.T("msg.potion_used"); break;
                case UseItemResult.PotionWeakerThanActive: _status.Text = Loc.T("msg.potion_weaker"); break;
                case UseItemResult.StyleLearned: _status.Text = Loc.T("style.scroll_ok"); break;
                case UseItemResult.StyleAlreadyKnown: _status.Text = Loc.T("style.AlreadyKnown"); break;
                case UseItemResult.NotUsable: _status.Text = Loc.T("msg.not_usable"); break;
            }
            if (S.Inventory.Get(_selInv) == null) _selInv = -1;
            Refresh();
        }

        void OnUpgrade()
        {
            UpgradeResult r = _selEquip >= 0 ? S.UpgradeEquipped((EquipSlot)_selEquip) : _selInv >= 0 ? S.UpgradeInInventory(_selInv) : UpgradeResult.NotEquipment;
            _status.Text = Texts.UpgradeMessage(r);
            Refresh();
        }

        void Discard(bool all)
        {
            if (_selInv < 0) return;
            ItemStack s = S.Inventory.Get(_selInv);
            if (s == null) return;
            S.Inventory.Discard(_selInv, all ? s.Quantity : 1);
            _status.Text = Loc.T("msg.discarded");
            if (S.Inventory.Get(_selInv) == null) _selInv = -1;
            Refresh();
        }

        public override void Refresh()
        {
            Inventory inv = S.Inventory;
            _title.Text = Loc.F("inv.title", inv.Capacity - inv.FreeSlots, inv.Capacity);
            for (int i = 0; i < inv.Capacity; i++)
            {
                ItemStack s = inv.Get(i);
                if (s == null) { _cells[i].Text = ""; _cellBar[i].Color = new Color(0, 0, 0, 0); }
                else
                {
                    ItemDefinition d = S.Items.Get(s.ItemId);
                    string text = Loc.ItemName(d.Id);
                    if (s.Upgrade > 0) text += " +" + s.Upgrade;
                    if (s.Quantity > 1) text += "\nx" + s.Quantity;
                    _cells[i].Text = text;
                    _cellBar[i].Color = UiTheme.Rarity(d.Rarity);
                }
                if (i == _selInv) _cells[i].AddThemeColorOverride("font_color", UiTheme.Accent);
                else _cells[i].RemoveThemeColorOverride("font_color");
            }

            for (int i = 0; i < Equipment.SlotCount; i++)
            {
                ItemStack s = S.Equipment.Get((EquipSlot)i);
                _equipRows[i].Text = Loc.T("slot." + (EquipSlot)i) + ":  " + (s == null ? Loc.T("inv.empty") : Texts.ItemTitle(S.Items.Get(s.ItemId), s));
                Color c = i == _selEquip ? UiTheme.Accent : s == null ? UiTheme.TextSecondary : UiTheme.Rarity(S.Items.Get(s.ItemId).Rarity);
                _equipRows[i].AddThemeColorOverride("font_color", c);
            }

            ItemStack sel = _selEquip >= 0 ? S.Equipment.Get((EquipSlot)_selEquip) : _selInv >= 0 ? inv.Get(_selInv) : null;
            if (sel == null)
            {
                _name.Text = Ui.Escape(Loc.T("inv.select_hint"));
                _meta.Text = "";
                _details.Text = "";
                _use.Disabled = _upgrade.Disabled = _discardOne.Disabled = _discardAll.Button.Disabled = true;
                return;
            }
            ItemDefinition def = S.Items.Get(sel.ItemId);
            _name.Text = Ui.Colored(Texts.ItemTitle(def, sel), UiTheme.Rarity(def.Rarity));
            _meta.Text = Texts.ItemType(def) + (sel.Quantity > 1 ? "  ·  x" + sel.Quantity : "");
            _details.Text = Texts.ItemDetails(def, sel, S);

            bool equipped = _selEquip >= 0;
            bool scroll = FightingStyles.ByScroll(def.Id) != null;
            _use.Text = equipped ? Loc.T("inv.unequip") : def.IsEquipment ? Loc.T("inv.equip") : Loc.T("inv.use");
            _use.Disabled = !(equipped || def.IsEquipment || def.Kind == ItemKind.Potion || scroll);
            _upgrade.Disabled = !(def.IsEquipment && sel.Upgrade < UpgradeRules.MaxLevel);
            _discardOne.Disabled = equipped;
            _discardAll.Button.Disabled = equipped;
        }
    }

    // ============================== EVOLUÇÃO ==============================
    public sealed class EvolutionPanel : MenuPanel
    {
        RichTextLabel _title;
        Label _stage, _gems, _now, _next, _unlocks, _powers, _status;
        ColorRect[] _segments;
        Button _evolve;

        protected override void Build()
        {
            ScrollContainer scroll = Ui.Scroll(Root);
            VBoxContainer v = Ui.VBox(scroll, UiTheme.Space2);
            v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _title = Ui.Rich(v, "", UiTheme.TitleSize);
            _stage = Ui.Label(v, "", UiTheme.HeadingSize, UiTheme.TextSecondary);
            HBoxContainer bar = Ui.HBox(v, UiTheme.Space1);
            _segments = new ColorRect[RacialEvolution.MaxStage];
            for (int i = 0; i < _segments.Length; i++)
            {
                _segments[i] = Ui.Add(bar, new ColorRect { Color = UiTheme.Border, CustomMinimumSize = new Vector2(0f, 22f) });
                _segments[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            }
            _gems = Ui.Label(v, "", UiTheme.BodySize, UiTheme.TextPrimary);
            _evolve = Ui.Button(v, Loc.T("evo.evolve"), ButtonKind.Primary, OnEvolve);
            _evolve.CustomMinimumSize = new Vector2(360f, 64f);
            _evolve.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            _now = Ui.Label(v, "", UiTheme.BodySize, UiTheme.TextPrimary);
            _next = Ui.Label(v, "", UiTheme.BodySize, UiTheme.Success);
            _unlocks = Ui.Label(v, "", UiTheme.SmallSize, UiTheme.TextSecondary);
            _powers = Ui.Label(v, "", UiTheme.SmallSize, UiTheme.TextPrimary);
            _status = Ui.Label(v, "", UiTheme.BodySize, UiTheme.Accent);
        }

        void OnEvolve()
        {
            EvolveResult r = S.TryEvolve();
            _status.Text = r == EvolveResult.Ok ? Loc.F("evo.ok", S.Profile.Evolution.Stage) : r == EvolveResult.MaxStage ? Loc.T("evo.max") : Loc.T("evo.not_enough");
            Refresh();
        }

        public override void Refresh()
        {
            RacialEvolution e = S.Profile.Evolution;
            RaceDefinition race = S.Race;
            _title.Text = Ui.Escape(Loc.F("evo.title", "\u0001")).Replace("\u0001", Ui.Colored(Loc.RaceName(race.Id), UiTheme.RaceRarity(race.Rarity)));   // nome no lugar do {0} (ordem muda por idioma)
            _stage.Text = Loc.F("evo.stage", e.Stage, RacialEvolution.MaxStage);
            for (int i = 0; i < _segments.Length; i++) _segments[i].Color = i < e.Stage ? UiTheme.Accent : UiTheme.Border;
            int cost = e.NextStageCost;
            _gems.Text = cost < 0 ? Loc.F("evo.gems_max", Loc.ItemName(race.GemItemId), S.OwnGemCount) : Loc.F("evo.gems", Loc.ItemName(race.GemItemId), S.OwnGemCount, cost);
            _evolve.Disabled = cost < 0 || S.OwnGemCount < cost;
            _now.Text = Loc.T("evo.now") + "\n" + Texts.Passives(race.Id, e.Stage);
            _next.Text = cost < 0 ? "" : Loc.T("evo.next") + "\n" + Texts.Passives(race.Id, e.Stage + 1);
            _unlocks.Text = Loc.F("evo.unlock_supreme", RacialEvolution.SupremeUnlockStage, e.SupremeUnlocked ? Loc.T("evo.unlocked") : Loc.T("evo.locked"))
                + "\n" + Loc.F("evo.unlock_super", RacialEvolution.MaxStage, e.SuperEvolutionUnlocked ? Loc.T("evo.unlocked") : Loc.T("evo.locked"));
            RacePower pw = RacePowers.For(race.Id);
            _powers.Text = Loc.F("pow.sup_info", Loc.T("pow." + pw.SupremeId), e.SupremeUnlocked ? Loc.T("pow.ready") : Loc.F("pow.at", RacialEvolution.SupremeUnlockStage))
                + "\n" + Loc.F("pow.form_info", e.SuperEvolutionUnlocked ? Loc.T("pow.ready") : Loc.F("pow.at", RacialEvolution.MaxStage));
        }
    }

    // ============================== MISSÕES ==============================
    public sealed class MissionsPanel : MenuPanel
    {
        MissionDefinition[] _missions;
        RichTextLabel[] _info;
        Button[] _actions;
        RichTextLabel _quests;

        protected override void Build()
        {
            ScrollContainer scroll = Ui.Scroll(Root);
            VBoxContainer v = Ui.VBox(scroll, UiTheme.Space2);
            v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Ui.Label(v, Loc.T("missions.hint"), UiTheme.BodySize, UiTheme.TextSecondary);
            _missions = MissionCatalog.CreatePrototype().ToArray();
            _info = new RichTextLabel[_missions.Length];
            _actions = new Button[_missions.Length];
            for (int i = 0; i < _missions.Length; i++)
            {
                MissionDefinition m = _missions[i];
                PanelContainer card = Ui.Card(v, UiTheme.SurfaceRaised);
                HBoxContainer h = Ui.HBox(card, UiTheme.Space3);
                _info[i] = Ui.Rich(h, "", UiTheme.BodySize);
                _actions[i] = Ui.Button(h, "", ButtonKind.Primary, () => Toggle(m));
                _actions[i].CustomMinimumSize = new Vector2(240f, UiTheme.ButtonHeight);
                _actions[i].SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            }
            PanelContainer q = Ui.Card(v, UiTheme.SurfaceRaised);
            _quests = Ui.Rich(q, "", UiTheme.BodySize);
        }

        void Toggle(MissionDefinition m)
        {
            MissionTracker t = S.Missions;
            if (t.Active == m) t.Abandon();
            else if (t.Active == null) t.Accept(m);
            Refresh();
        }

        public override void Refresh()
        {
            MissionTracker t = S.Missions;
            for (int i = 0; i < _missions.Length; i++)
            {
                MissionDefinition m = _missions[i];
                bool active = t.Active == m;
                string title = Ui.Bold(Loc.T("mission." + m.Id + ".title"));
                if (active) title += "   " + Ui.Colored(Loc.F("missions.progress", t.Kills, m.KillsRequired), UiTheme.Accent);
                _info[i].Text = title + "\n" + Ui.Colored(Loc.T("mission." + m.Id + ".desc"), UiTheme.TextSecondary) + "\n"
                    + Ui.Escape(Loc.F("missions.goal", m.KillsRequired, Loc.T("enemy." + m.EnemyKind + ".plural"), m.ActiveAtOnce, m.EnemyLevel)) + "\n"
                    + Ui.Escape(Loc.F("missions.reward", m.RewardGold, m.RewardXp) + "   ·   " + Loc.F("missions.completed", t.TimesCompleted(m.Id)));
                _actions[i].Text = active ? Loc.T("missions.abandon") : Loc.T("missions.accept");
                _actions[i].Disabled = !(active || t.Active == null);
            }
            string qs = Ui.Bold(Loc.T("missions.elf_title")) + "\n" + Ui.Colored(Loc.T("missions.elf_note"), UiTheme.TextSecondary);
            foreach (ProgressionQuestDefinition pq in Map.ProgressionQuests)
            {
                bool ok = pq.CanStart(S.Profile.Level);
                qs += "\n" + Ui.Escape(Loc.T(pq.Id + ".name")) + "  ·  " + Ui.Colored(Loc.F(ok ? "missions.quest_ready" : "missions.quest_locked", pq.RequiredLevel), ok ? UiTheme.Success : UiTheme.TextSecondary);
            }
            _quests.Text = qs;
        }
    }

    // ============================== ESTILOS DE LUTA ==============================
    public sealed class StylesPanel : MenuPanel
    {
        RichTextLabel _head;
        Label _status;
        readonly List<RichTextLabel> _info = new List<RichTextLabel>();
        readonly List<Button> _learn = new List<Button>(), _use = new List<Button>();

        protected override void Build()
        {
            ScrollContainer scroll = Ui.Scroll(Root);
            VBoxContainer v = Ui.VBox(scroll, UiTheme.Space2);
            v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            PanelContainer head = Ui.Card(v, UiTheme.SurfaceRaised);
            _head = Ui.Rich(head, "", UiTheme.BodySize);
            _status = Ui.Label(v, "", UiTheme.BodySize, UiTheme.Accent);
            foreach (FightingStyle st in FightingStyles.All)
            {
                string id = st.Id;
                PanelContainer card = Ui.Card(v, UiTheme.SurfaceRaised);
                HBoxContainer h = Ui.HBox(card, UiTheme.Space3);
                _info.Add(Ui.Rich(h, "", UiTheme.SmallSize));
                VBoxContainer b = Ui.VBox(h, UiTheme.Space1);
                b.CustomMinimumSize = new Vector2(220f, 0f);
                _use.Add(Ui.Button(b, Loc.T("style.use"), ButtonKind.Primary, () => Use(id)));
                _learn.Add(Ui.Button(b, "", ButtonKind.Secondary, () => Learn(id)));
            }
        }

        static string Name(string id) { return Loc.T("style." + id + ".name"); }

        /// <summary>Aprender com mestre: só dentro de uma vila do reino do mestre (mesma regra do servidor).</summary>
        void Learn(string id)
        {
            FightingStyle st = FightingStyles.Get(id);
            RegionDefinition here = S.Exploration.CurrentRegion;
            bool inPlace = Dungeon.Current == null && here != null && here.Kind == RegionKind.Village && here.Kingdom == st.MasterKingdom;
            StyleResult r = st.Learn == LearnMethod.Master && !inPlace ? StyleResult.WrongPlace : S.LearnFromMaster(id);
            _status.Text = Loc.F("style." + r, Name(id));
            Refresh();
        }

        void Use(string id)
        {
            StyleResult r = S.SetStyle(id);
            _status.Text = r == StyleResult.Ok ? Loc.F("style.Set", Name(id)) : Loc.F("style." + r, Name(id));
            Refresh();
        }

        public override void Refresh()
        {
            ItemDefinition w = S.EquippedWeapon;
            SupremeDef wsup = w != null ? WeaponSupremes.For(w.Weapon) : FightingStyles.Get(S.Style).Supreme;
            bool unlocked = S.Profile.Evolution.SupremeUnlocked;
            _head.Text = Ui.Escape(Loc.F(w != null ? "style.with_weapon" : "style.unarmed", Name(S.Style))) + "\n"
                + Ui.Escape(Loc.F("style.arm_key", Loc.T("sup." + wsup.Id + ".name"), unlocked ? Loc.T("pow.ready") : Loc.F("pow.at", RacialEvolution.SupremeUnlockStage)))
                + "\n" + Ui.Colored(Loc.T("style.go_master"), UiTheme.TextSecondary);
            for (int i = 0; i < FightingStyles.All.Count; i++)
            {
                FightingStyle st = FightingStyles.All[i];
                bool known = S.KnowsStyle(st.Id), active = S.Style == st.Id;
                string how = st.Learn == LearnMethod.Start ? Loc.T("style.how_start")
                    : st.Learn == LearnMethod.Scroll ? Loc.F("style.how_scroll", Loc.ItemName(st.ScrollId))
                    : Loc.F("style.how_master", Loc.T("kingdom." + st.MasterKingdom + ".name"), st.MinLevel, st.Gold);
                WeaponProfile pr = st.Profile;
                SupremeDef sd = st.Supreme;
                _info[i].Text = Ui.Bold(Name(st.Id)) + (active ? "  " + Ui.Colored(Loc.T("style.active"), UiTheme.Success) : known ? "  " + Ui.Colored(Loc.T("style.known"), UiTheme.TextSecondary) : "")
                    + "\n" + Ui.Colored(Loc.T("style." + st.Id + ".desc"), UiTheme.TextSecondary)
                    + "\n" + Ui.Escape(Loc.F("style.stats", pr.DamageScale.ToString("0.##"), (1f / pr.CooldownScale).ToString("0.##"), pr.Range, pr.StaminaCost, pr.ManaCost))
                    + "\n" + Ui.Bold(Loc.T("sup." + sd.Id + ".name")) + " — " + Ui.Escape(Loc.T("sup." + sd.Id + ".desc")) + " " + Ui.Colored(Loc.F("style.sup_cost", sd.Mana, sd.Cooldown), UiTheme.TextSecondary)
                    + "\n" + Ui.Colored(how, UiTheme.TextSecondary);
                _use[i].Visible = known;
                _use[i].Disabled = active;
                _learn[i].Visible = !known && st.Learn == LearnMethod.Master;
                _learn[i].Text = Loc.F("style.learn", st.Gold);
                _learn[i].Disabled = S.Profile.Level < st.MinLevel || S.Profile.Wallet.Gold < st.Gold;
            }
        }
    }

    // ============================== CRIAR (receitas) ==============================
    public sealed class CraftPanel : MenuPanel
    {
        List<Recipe> _recipes;
        readonly List<RichTextLabel> _info = new List<RichTextLabel>();
        readonly List<Button> _make = new List<Button>();
        Label _status;

        protected override void Build()
        {
            ScrollContainer scroll = Ui.Scroll(Root);
            VBoxContainer v = Ui.VBox(scroll, UiTheme.Space2);
            v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Ui.Label(v, Loc.T("craft.note"), UiTheme.BodySize, UiTheme.TextSecondary);
            _status = Ui.Label(v, "", UiTheme.BodySize, UiTheme.Accent);
            _recipes = Crafting.CreateDefault();
            foreach (Recipe r in _recipes)
            {
                Recipe rec = r;
                PanelContainer card = Ui.Card(v, UiTheme.SurfaceRaised, UiTheme.Space2);
                HBoxContainer h = Ui.HBox(card, UiTheme.Space3);
                _info.Add(Ui.Rich(h, "", UiTheme.SmallSize));
                Button b = Ui.Button(h, Loc.T("craft.make"), ButtonKind.Primary, () => Make(rec));
                b.CustomMinimumSize = new Vector2(180f, UiTheme.ButtonHeight);
                b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                _make.Add(b);
            }
        }

        void Make(Recipe r)
        {
            CraftResult res = Crafting.TryCraft(S, r, S.Items);
            _status.Text = Loc.T("craft." + res);
            Refresh();
        }

        public override void Refresh()
        {
            for (int i = 0; i < _recipes.Count; i++)
            {
                Recipe r = _recipes[i];
                ItemDefinition d = S.Items.Get(r.OutputId);
                List<string> parts = new List<string>();
                bool enough = S.Profile.Wallet.Gold >= r.Gold && S.Profile.Level >= r.MinLevel;
                foreach (ItemDrop inp in r.Inputs)
                {
                    int have = S.Inventory.CountOf(inp.ItemId);
                    if (have < inp.Quantity) enough = false;
                    parts.Add(Ui.Colored(Loc.ItemName(inp.ItemId) + " " + have + "/" + inp.Quantity, have >= inp.Quantity ? UiTheme.TextPrimary : UiTheme.Danger));
                }
                _info[i].Text = Ui.Colored(Loc.ItemName(r.OutputId) + (r.OutputQty > 1 ? " x" + r.OutputQty : ""), d != null ? UiTheme.Rarity(d.Rarity) : UiTheme.TextPrimary)
                    + "   " + Ui.Colored(Loc.F("ui.level_short", r.MinLevel), S.Profile.Level >= r.MinLevel ? UiTheme.TextSecondary : UiTheme.Danger)
                    + "\n" + string.Join("  ·  ", parts) + "  ·  " + Ui.Colored(r.Gold + " " + Loc.T("craft.gold"), S.Profile.Wallet.Gold >= r.Gold ? UiTheme.TextPrimary : UiTheme.Danger);
                _make[i].Disabled = !enough;
            }
        }
    }
}
