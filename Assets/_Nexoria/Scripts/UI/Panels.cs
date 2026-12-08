using Nexoria.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Nexoria.UI
{
    /// <summary>Botão que pede um segundo toque para confirmar ações caras ou irreversíveis.</summary>
    public sealed class ConfirmButton
    {
        public readonly Button Button;
        readonly Text _text;
        readonly string _label;
        readonly System.Action _action;
        float _armedUntil = -1f;

        public ConfirmButton(Transform parent, string label, ButtonKind kind, System.Action action)
        {
            _label = label;
            _action = action;
            Button = Ui.Button(parent, label, kind, OnClick);
            _text = Ui.ButtonText(Button);
        }

        void OnClick()
        {
            if (Time.unscaledTime <= _armedUntil)
            {
                _armedUntil = -1f;
                _text.text = _label;
                _action();
                return;
            }
            _armedUntil = Time.unscaledTime + 3f;
            _text.text = Loc.T("ui.confirm");
        }

        public void Reset() { _armedUntil = -1f; _text.text = _label; }
    }

    // ============================== PERSONAGEM ==============================
    public sealed class CharacterPanel : MenuPanel
    {
        Text _race, _info, _stats, _desc, _points, _status;
        Text[] _values;
        Button[] _plus1, _plus5;
        ConfirmButton _reset, _change;

        protected override void Build()
        {
            HorizontalLayoutGroup row = Ui.HStack(Root, UiTheme.Space3, 0);
            row.childAlignment = TextAnchor.UpperLeft;
            row.childForceExpandHeight = true;

            Image left = Ui.Panel(Root, "Left", UiTheme.SurfaceRaised);
            Ui.Size(left, 560f, -1f, 0f);
            Ui.VStack(left.rectTransform, UiTheme.Space1, 24).childForceExpandHeight = false;

            _race = Ui.Label(left.transform, "", UiTheme.HeadingSize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            _race.fontStyle = FontStyle.Bold;
            Ui.Size(_race, -1f, 44f, -1f);
            _info = Ui.Label(left.transform, "", UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.UpperLeft);
            Ui.Size(_info, -1f, 64f, -1f);
            _stats = Ui.Label(left.transform, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_stats, -1f, 240f, -1f);
            _desc = Ui.Label(left.transform, "", UiTheme.SmallSize, UiTheme.TextSecondary, TextAnchor.UpperLeft);
            Ui.Size(_desc, -1f, 60f, -1f);

            _reset = new ConfirmButton(left.transform, Loc.F("char.reset", GameRules.AttributeResetCostRubies), ButtonKind.Danger, OnReset);
            Ui.Size(_reset.Button, -1f, UiTheme.ButtonHeight, -1f);
            _change = new ConfirmButton(left.transform, Loc.F("char.change_race", GameRules.FirstRaceChangeCostRubies, GameRules.RaceChangeUnlockLevel),
                ButtonKind.Secondary, OnChangeRace);
            Ui.Size(_change.Button, -1f, UiTheme.ButtonHeight, -1f);
            _status = Ui.Label(left.transform, "", UiTheme.SmallSize, UiTheme.Accent, TextAnchor.UpperLeft);
            Ui.Size(_status, -1f, 56f, -1f);

            RectTransform right = Ui.Rect("Attributes", Root);
            Ui.Size(right, -1f, -1f, 1f);
            Ui.VStack(right, UiTheme.Space1, 0).childForceExpandHeight = false;
            _points = Ui.Label(right, "", UiTheme.HeadingSize, UiTheme.Accent, TextAnchor.MiddleLeft);
            Ui.Size(_points, -1f, 52f, -1f);

            int n = AttributeSet.Count;
            _values = new Text[n];
            _plus1 = new Button[n];
            _plus5 = new Button[n];
            for (int i = 0; i < n; i++)
            {
                AttributeType a = (AttributeType)i;
                Image line = Ui.Panel(right, "Attr" + i, UiTheme.SurfaceRaised);
                Ui.Size(line, -1f, 80f, -1f);
                Ui.HStack(line.rectTransform, UiTheme.Space2, 12);

                Text label = Ui.Label(line.transform, "<b>" + Loc.AttributeName(a) + "</b>\n" + Ui.Colored(Loc.T("attr." + a + ".desc"), UiTheme.TextSecondary),
                    UiTheme.SmallSize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
                Ui.Size(label, -1f, -1f, 1f);
                _values[i] = Ui.Label(line.transform, "0", UiTheme.HeadingSize, UiTheme.TextPrimary, TextAnchor.MiddleCenter);
                Ui.Size(_values[i], 90f, -1f, 0f);
                _plus1[i] = Ui.Button(line.transform, "+1", ButtonKind.Secondary, delegate { Allocate(a, 1); });
                Ui.Size(_plus1[i], 100f, -1f, 0f);
                _plus5[i] = Ui.Button(line.transform, "+5", ButtonKind.Secondary, delegate { Allocate(a, 5); });
                Ui.Size(_plus5[i], 100f, -1f, 0f);
            }
        }

        void Allocate(AttributeType a, int amount)
        {
            int n = Mathf.Min(amount, S.Profile.UnspentPoints);
            if (n > 0) S.TryAllocate(a, n);
        }

        void OnReset()
        {
            _status.text = S.TryResetAttributes() ? Loc.T("char.reset_ok")
                : S.Profile.Attributes.Total == 0 ? Loc.T("char.reset_nothing") : Loc.T("msg.not_enough_rubies");
        }

        void OnChangeRace()
        {
            RaceId before = S.Profile.Race;
            RaceChangeResult r = S.TryChangeRace();
            if (r == RaceChangeResult.LevelTooLow) _status.text = Loc.F("char.change_level", GameRules.RaceChangeUnlockLevel);
            else if (r == RaceChangeResult.NotEnoughRubies) _status.text = Loc.T("msg.not_enough_rubies");
            else if (S.Profile.Race == before) _status.text = Loc.F("char.change_same", Loc.RaceName(before));
            else _status.text = Loc.F("char.change_ok", Loc.RaceName(S.Profile.Race), Loc.RaceRarityName(S.Race.Rarity));
        }

        public override void Refresh()
        {
            CharacterProfile p = S.Profile;
            RaceDefinition race = S.Race;
            _race.text = Ui.Colored(Loc.RaceName(race.Id), UiTheme.RaceRarity(race.Rarity)) + "  " +
                         Ui.Colored(Loc.RaceRarityName(race.Rarity), UiTheme.TextSecondary);
            string xp = p.XpLocked ? Loc.T("char.xp_locked") : Loc.F("char.xp", p.Xp, XpCurve.ToNext(p.Level));
            _info.text = Loc.F("char.level", p.Level, GameRules.MaxLevel) + "   ·   " + xp + "\n" +
                         Loc.F("char.evolution", p.Evolution.Stage, RacialEvolution.MaxStage);
            _stats.text = Texts.Stats(S.ComputeStats());
            _desc.text = Texts.Passives(race.Id, p.Evolution.Stage);
            _points.text = Loc.F("char.points", p.UnspentPoints);

            bool hasPoints = p.UnspentPoints > 0;
            for (int i = 0; i < AttributeSet.Count; i++)
            {
                _values[i].text = p.Attributes.Get((AttributeType)i).ToString();
                _plus1[i].interactable = hasPoints;
                _plus5[i].interactable = hasPoints;
            }
            _reset.Button.interactable = p.Attributes.Total > 0 && p.Wallet.Rubies >= GameRules.AttributeResetCostRubies;
            _change.Button.interactable = p.Level >= GameRules.RaceChangeUnlockLevel && p.Wallet.Rubies >= GameRules.RaceChangeCost(p.RaceChangesDone);
        }
    }

    // ============================== INVENTÁRIO ==============================
    public sealed class InventoryPanel : MenuPanel
    {
        const int Columns = 8;
        const float Cell = 104f;

        Text _title, _status, _name, _meta, _details;
        Button[] _cells;
        Image[] _cellBg, _cellBar;
        Text[] _cellText;
        Button[] _equipRows;
        Button _use, _upgrade;
        ConfirmButton _discardAll;
        Button _discardOne;
        int _selInv = -1;
        int _selEquip = -1;

        protected override void Build()
        {
            HorizontalLayoutGroup row = Ui.HStack(Root, UiTheme.Space3, 0);
            row.childAlignment = TextAnchor.UpperLeft;
            row.childForceExpandHeight = true;

            // Grade de 100 slots
            RectTransform left = Ui.Rect("Grid", Root);
            Ui.Size(left, Columns * Cell + (Columns - 1) * UiTheme.Space1 + 32f, -1f, 0f);
            VerticalLayoutGroup lv = Ui.VStack(left, UiTheme.Space2, 0);
            lv.childForceExpandHeight = false;

            RectTransform top = Ui.Rect("Top", left);
            Ui.Size(top, -1f, UiTheme.ButtonHeight, -1f);
            Ui.HStack(top, UiTheme.Space2, 0);
            _title = Ui.Label(top, "", UiTheme.HeadingSize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            Ui.Size(_title, -1f, -1f, 1f);
            Button sort = Ui.Button(top, Loc.T("inv.sort"), ButtonKind.Secondary, delegate { S.Inventory.Sort(); ClearSelection(); });
            Ui.Size(sort, 220f, -1f, 0f);

            RectTransform content;
            ScrollRect scroll = Ui.Scroll(left, out content);
            Ui.Size(scroll, -1f, 600f, -1f).flexibleHeight = 1f;
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(Cell, Cell);
            grid.spacing = new Vector2(UiTheme.Space1, UiTheme.Space1);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            int cap = S.Inventory.Capacity;
            _cells = new Button[cap];
            _cellBg = new Image[cap];
            _cellBar = new Image[cap];
            _cellText = new Text[cap];
            for (int i = 0; i < cap; i++)
            {
                int index = i;
                Button b = Ui.Button(content, "", ButtonKind.Secondary, delegate { SelectInventory(index); });
                _cells[i] = b;
                _cellBg[i] = (Image)b.targetGraphic;
                Text t = Ui.ButtonText(b);
                t.fontSize = 17;
                t.fontStyle = FontStyle.Normal;
                t.alignment = TextAnchor.UpperLeft;
                Ui.Stretch(t.rectTransform, 8f, 10f, 6f, 4f);
                _cellText[i] = t;
                Image bar = Ui.Panel(b.transform, "Rarity", Color.clear);
                bar.raycastTarget = false;
                RectTransform br = bar.rectTransform;
                br.anchorMin = new Vector2(0f, 1f);
                br.anchorMax = new Vector2(1f, 1f);
                br.pivot = new Vector2(0.5f, 1f);
                br.anchoredPosition = Vector2.zero;
                br.sizeDelta = new Vector2(0f, 5f);
                _cellBar[i] = bar;
            }

            // Equipados + detalhes
            Image right = Ui.Panel(Root, "Details", UiTheme.SurfaceRaised);
            Ui.Size(right, -1f, -1f, 1f);
            VerticalLayoutGroup rv = Ui.VStack(right.rectTransform, UiTheme.Space1, 24);
            rv.childForceExpandHeight = false;

            Ui.Size(Ui.Label(right.transform, Loc.T("inv.equipped"), UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.MiddleLeft), -1f, 34f, -1f);
            _equipRows = new Button[Equipment.SlotCount];
            for (int i = 0; i < Equipment.SlotCount; i++)
            {
                int slot = i;
                _equipRows[i] = Ui.Button(right.transform, "", ButtonKind.Secondary, delegate { SelectEquip(slot); });
                Ui.ButtonText(_equipRows[i]).alignment = TextAnchor.MiddleLeft;
                Ui.ButtonText(_equipRows[i]).fontStyle = FontStyle.Normal;
                Ui.Size(_equipRows[i], -1f, 54f, -1f);
            }

            _name = Ui.Label(right.transform, "", UiTheme.HeadingSize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            _name.fontStyle = FontStyle.Bold;
            Ui.Size(_name, -1f, 52f, -1f);
            _meta = Ui.Label(right.transform, "", UiTheme.SmallSize, UiTheme.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_meta, -1f, 30f, -1f);
            _details = Ui.Label(right.transform, "", UiTheme.SmallSize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_details, -1f, 160f, -1f);

            RectTransform actions = Ui.Rect("Actions", right.transform);
            Ui.Size(actions, -1f, UiTheme.ButtonHeight, -1f);
            HorizontalLayoutGroup ah = Ui.HStack(actions, UiTheme.Space1, 0);
            ah.childForceExpandWidth = true;
            _use = Ui.Button(actions, Loc.T("inv.use"), ButtonKind.Primary, OnUse);
            _upgrade = Ui.Button(actions, Loc.T("inv.upgrade"), ButtonKind.Secondary, OnUpgrade);

            RectTransform actions2 = Ui.Rect("Actions2", right.transform);
            Ui.Size(actions2, -1f, UiTheme.ButtonHeight, -1f);
            HorizontalLayoutGroup ah2 = Ui.HStack(actions2, UiTheme.Space1, 0);
            ah2.childForceExpandWidth = true;
            _discardOne = Ui.Button(actions2, Loc.T("inv.discard_one"), ButtonKind.Secondary, delegate { Discard(false); });
            _discardAll = new ConfirmButton(actions2, Loc.T("inv.discard_all"), ButtonKind.Danger, delegate { Discard(true); });

            _status = Ui.Label(right.transform, "", UiTheme.SmallSize, UiTheme.Accent, TextAnchor.UpperLeft);
            Ui.Size(_status, -1f, 44f, -1f);
        }

        void ClearSelection() { _selInv = -1; _selEquip = -1; _discardAll.Reset(); }
        void SelectInventory(int i) { _selInv = i; _selEquip = -1; _status.text = ""; _discardAll.Reset(); Refresh(); }
        void SelectEquip(int i) { _selEquip = i; _selInv = -1; _status.text = ""; _discardAll.Reset(); Refresh(); }

        void OnUse()
        {
            if (_selEquip >= 0)
            {
                EquipResult r = S.Unequip((EquipSlot)_selEquip);
                _status.text = r == EquipResult.InventoryFull ? Loc.T("msg.inventory_full") : Loc.T("msg.unequipped");
                if (r == EquipResult.Ok) ClearSelection();
                Refresh();
                return;
            }
            if (_selInv < 0) return;
            UseItemResult u = S.UseItem(_selInv);
            switch (u)
            {
                case UseItemResult.Equipped: _status.text = Loc.T("msg.equipped"); break;
                case UseItemResult.PotionApplied: _status.text = Loc.T("msg.potion_used"); break;
                case UseItemResult.PotionWeakerThanActive: _status.text = Loc.T("msg.potion_weaker"); break;
                case UseItemResult.NotUsable: _status.text = Loc.T("msg.not_usable"); break;
            }
            if (S.Inventory.Get(_selInv) == null) _selInv = -1;
            Refresh();
        }

        void OnUpgrade()
        {
            UpgradeResult r = _selEquip >= 0 ? S.UpgradeEquipped((EquipSlot)_selEquip)
                : _selInv >= 0 ? S.UpgradeInInventory(_selInv) : UpgradeResult.NotEquipment;
            _status.text = Texts.UpgradeMessage(r);
            Refresh();
        }

        void Discard(bool all)
        {
            if (_selInv < 0) return;
            ItemStack s = S.Inventory.Get(_selInv);
            if (s == null) return;
            S.Inventory.Discard(_selInv, all ? s.Quantity : 1);
            _status.text = Loc.T("msg.discarded");
            if (S.Inventory.Get(_selInv) == null) _selInv = -1;
            Refresh();
        }

        public override void Refresh()
        {
            Inventory inv = S.Inventory;
            _title.text = Loc.F("inv.title", inv.Capacity - inv.FreeSlots, inv.Capacity);

            for (int i = 0; i < inv.Capacity; i++)
            {
                ItemStack s = inv.Get(i);
                if (s == null)
                {
                    _cellText[i].text = "";
                    _cellBar[i].color = Color.clear;
                }
                else
                {
                    ItemDefinition d = S.Items.Get(s.ItemId);
                    string text = Loc.ItemName(d.Id);
                    if (s.Upgrade > 0) text += " " + Ui.Colored("+" + s.Upgrade, UiTheme.Accent);
                    if (s.Quantity > 1) text += "\n" + Ui.Colored("x" + s.Quantity, UiTheme.TextSecondary);
                    _cellText[i].text = text;
                    _cellBar[i].color = UiTheme.Rarity(d.Rarity);
                }
                _cellText[i].color = i == _selInv ? UiTheme.Accent : UiTheme.TextPrimary;
            }

            for (int i = 0; i < Equipment.SlotCount; i++)
            {
                ItemStack s = S.Equipment.Get((EquipSlot)i);
                string item = s == null ? Ui.Colored(Loc.T("inv.empty"), UiTheme.TextSecondary)
                    : Ui.Colored(Texts.ItemTitle(S.Items.Get(s.ItemId), s), UiTheme.Rarity(S.Items.Get(s.ItemId).Rarity));
                Text t = Ui.ButtonText(_equipRows[i]);
                t.text = Loc.T("slot." + (EquipSlot)i) + ":  " + item;
                t.color = i == _selEquip ? UiTheme.Accent : UiTheme.TextPrimary;
            }

            ItemStack sel = _selEquip >= 0 ? S.Equipment.Get((EquipSlot)_selEquip) : _selInv >= 0 ? inv.Get(_selInv) : null;
            if (sel == null)
            {
                _name.text = Loc.T("inv.select_hint");
                _meta.text = "";
                _details.text = "";
                _use.interactable = _upgrade.interactable = _discardOne.interactable = _discardAll.Button.interactable = false;
                return;
            }

            ItemDefinition def = S.Items.Get(sel.ItemId);
            _name.text = Ui.Colored(Texts.ItemTitle(def, sel), UiTheme.Rarity(def.Rarity));
            _meta.text = Texts.ItemType(def) + (sel.Quantity > 1 ? "  ·  x" + sel.Quantity : "");
            _details.text = Texts.ItemDetails(def, sel, S);

            bool equipped = _selEquip >= 0;
            Ui.ButtonText(_use).text = equipped ? Loc.T("inv.unequip") : def.IsEquipment ? Loc.T("inv.equip") : Loc.T("inv.use");
            _use.interactable = equipped || def.IsEquipment || def.Kind == ItemKind.Potion;
            _upgrade.interactable = def.IsEquipment && sel.Upgrade < UpgradeRules.MaxLevel;
            _discardOne.interactable = !equipped;
            _discardAll.Button.interactable = !equipped;
        }
    }

    // ============================== EVOLUÇÃO ==============================
    public sealed class EvolutionPanel : MenuPanel
    {
        Text _title, _stage, _gems, _now, _next, _unlocks, _status;
        Image[] _segments;
        Button _evolve;

        protected override void Build()
        {
            VerticalLayoutGroup v = Ui.VStack(Root, UiTheme.Space2, 8);
            v.childForceExpandHeight = false;

            _title = Ui.Label(Root, "", UiTheme.TitleSize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            _title.fontStyle = FontStyle.Bold;
            Ui.Size(_title, -1f, 56f, -1f);
            _stage = Ui.Label(Root, "", UiTheme.HeadingSize, UiTheme.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_stage, -1f, 44f, -1f);

            RectTransform bar = Ui.Rect("Stages", Root);
            Ui.Size(bar, -1f, 28f, -1f);
            HorizontalLayoutGroup h = Ui.HStack(bar, UiTheme.Space1, 0);
            h.childForceExpandWidth = true;
            _segments = new Image[RacialEvolution.MaxStage];
            for (int i = 0; i < _segments.Length; i++) _segments[i] = Ui.Panel(bar, "Stage" + (i + 1), UiTheme.Border);

            _gems = Ui.Label(Root, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            Ui.Size(_gems, -1f, 40f, -1f);

            _evolve = Ui.Button(Root, Loc.T("evo.evolve"), ButtonKind.Primary, OnEvolve);
            Ui.Size(_evolve, 420f, 72f, -1f);

            _now = Ui.Label(Root, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_now, -1f, 70f, -1f);
            _next = Ui.Label(Root, "", UiTheme.BodySize, UiTheme.Success, TextAnchor.UpperLeft);
            Ui.Size(_next, -1f, 70f, -1f);
            _unlocks = Ui.Label(Root, "", UiTheme.SmallSize, UiTheme.TextSecondary, TextAnchor.UpperLeft);
            Ui.Size(_unlocks, -1f, 100f, -1f);
            _status = Ui.Label(Root, "", UiTheme.BodySize, UiTheme.Accent, TextAnchor.UpperLeft);
            Ui.Size(_status, -1f, 40f, -1f);
        }

        void OnEvolve()
        {
            EvolveResult r = S.TryEvolve();
            _status.text = r == EvolveResult.Ok ? Loc.F("evo.ok", S.Profile.Evolution.Stage)
                : r == EvolveResult.MaxStage ? Loc.T("evo.max") : Loc.T("evo.not_enough");
            Refresh();
        }

        public override void Refresh()
        {
            RacialEvolution e = S.Profile.Evolution;
            RaceDefinition race = S.Race;
            _title.text = Loc.F("evo.title", Ui.Colored(Loc.RaceName(race.Id), UiTheme.RaceRarity(race.Rarity)));
            _stage.text = Loc.F("evo.stage", e.Stage, RacialEvolution.MaxStage);
            for (int i = 0; i < _segments.Length; i++) _segments[i].color = i < e.Stage ? UiTheme.Accent : UiTheme.Border;

            int cost = e.NextStageCost;
            _gems.text = cost < 0 ? Loc.F("evo.gems_max", Loc.ItemName(race.GemItemId), S.OwnGemCount)
                : Loc.F("evo.gems", Loc.ItemName(race.GemItemId), S.OwnGemCount, cost);
            _evolve.interactable = cost >= 0 && S.OwnGemCount >= cost;

            _now.text = Loc.T("evo.now") + "\n" + Texts.Passives(race.Id, e.Stage);
            _next.text = cost < 0 ? "" : Loc.T("evo.next") + "\n" + Texts.Passives(race.Id, e.Stage + 1);
            _unlocks.text = Loc.F("evo.unlock_supreme", RacialEvolution.SupremeUnlockStage, e.SupremeUnlocked ? Loc.T("evo.unlocked") : Loc.T("evo.locked"))
                + "\n" + Loc.F("evo.unlock_super", RacialEvolution.MaxStage, e.SuperEvolutionUnlocked ? Loc.T("evo.unlocked") : Loc.T("evo.locked"));
        }
    }

    // ============================== MISSÕES ==============================
    public sealed class MissionsPanel : MenuPanel
    {
        MissionDefinition[] _missions;
        Text[] _info;
        Button[] _actions;
        Text _quests;

        protected override void Build()
        {
            VerticalLayoutGroup v = Ui.VStack(Root, UiTheme.Space2, 0);
            v.childForceExpandHeight = false;
            Ui.Size(Ui.Label(Root, Loc.T("missions.hint"), UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.MiddleLeft), -1f, 40f, -1f);

            _missions = MissionCatalog.CreatePrototype().ToArray();
            _info = new Text[_missions.Length];
            _actions = new Button[_missions.Length];
            for (int i = 0; i < _missions.Length; i++)
            {
                MissionDefinition m = _missions[i];
                Image card = Ui.Panel(Root, "Mission" + i, UiTheme.SurfaceRaised);
                Ui.Size(card, -1f, 190f, -1f);
                HorizontalLayoutGroup h = Ui.HStack(card.rectTransform, UiTheme.Space3, 24);
                h.childAlignment = TextAnchor.MiddleLeft;

                _info[i] = Ui.Label(card.transform, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
                Ui.Size(_info[i], -1f, -1f, 1f);
                _actions[i] = Ui.Button(card.transform, "", ButtonKind.Primary, delegate { Toggle(m); });
                Ui.Size(_actions[i], 280f, UiTheme.ButtonHeight, 0f);
            }

            // Missões principais de Elficardia: entrada livre no reino, missões com nível mínimo (seção 7).
            Image q = Ui.Panel(Root, "Elficardia", UiTheme.SurfaceRaised);
            Ui.Size(q, -1f, 230f, -1f);
            Ui.VStack(q.rectTransform, UiTheme.Space1, 24).childForceExpandHeight = false;
            _quests = Ui.Label(q.transform, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_quests, -1f, 190f, -1f);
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
                string title = "<b>" + Loc.T("mission." + m.Id + ".title") + "</b>";
                if (active) title += "   " + Ui.Colored(Loc.F("missions.progress", t.Kills, m.KillsRequired), UiTheme.Accent);
                _info[i].text = title + "\n"
                    + Ui.Colored(Loc.T("mission." + m.Id + ".desc"), UiTheme.TextSecondary) + "\n"
                    + Loc.F("missions.goal", m.KillsRequired, Loc.T("enemy." + m.EnemyKind + ".plural"), m.ActiveAtOnce, m.EnemyLevel) + "\n"
                    + Loc.F("missions.reward", m.RewardGold, m.RewardXp) + "   ·   " + Loc.F("missions.completed", t.TimesCompleted(m.Id));
                Ui.ButtonText(_actions[i]).text = active ? Loc.T("missions.abandon") : Loc.T("missions.accept");
                _actions[i].interactable = active || t.Active == null;
            }

            string qs = "<b>" + Loc.T("missions.elf_title") + "</b>\n" + Ui.Colored(Loc.T("missions.elf_note"), UiTheme.TextSecondary);
            foreach (ProgressionQuestDefinition pq in Map.ProgressionQuests)
            {
                bool ok = pq.CanStart(S.Profile.Level);
                qs += "\n" + Loc.T(pq.Id + ".name") + "  ·  " + Ui.Colored(Loc.F(ok ? "missions.quest_ready" : "missions.quest_locked", pq.RequiredLevel), ok ? UiTheme.Success : UiTheme.TextSecondary);
            }
            _quests.text = qs;
        }
    }
}
