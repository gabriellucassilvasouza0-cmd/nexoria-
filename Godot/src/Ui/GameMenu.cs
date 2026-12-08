using System;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.App;
using Nexoria.GodotApp.Game;

namespace Nexoria.GodotApp.Ui
{
    /// <summary>
    /// Menus do jogo: Personagem (com idioma, gráfico e mira), Inventário, Evolução, Missões, Estilos, Criar e Mapa,
    /// mais a apresentação da raça ao entrar. Mouse e toque. Troca de idioma remonta tudo na hora.
    /// </summary>
    public partial class GameMenu : CanvasLayer
    {
        public enum Tab { Character = 0, Inventory = 1, Evolution = 2, Missions = 3, Styles = 4, Craft = 5, Map = 6 }

        PlayerBody _player;
        InputState _reader;
        WorldMap _map;
        Control _ui, _menuRoot, _introRoot, _content;
        MenuPanel[] _panels;
        Button[] _tabButtons;
        Label _wallet;
        Tab _tab = Tab.Inventory;
        bool _open;
        long _lastHash = long.MinValue;
        int _langVersion;

        public bool IsOpen { get { return _open; } }

        public void Init(PlayerBody player, InputState reader, WorldMap map)
        {
            _player = player;
            _reader = reader;
            _map = map;
            Layer = 10;
            _ui = new Control { Name = "UI", Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Ignore };
            Ui.FullRect(_ui);
            AddChild(_ui);
            Rebuild(true);
        }

        /// <summary>Monta (ou remonta, após trocar o idioma) menu e apresentação.</summary>
        void Rebuild(bool withIntro)
        {
            bool wasOpen = _open;
            Ui.Clear(_ui);
            _ui.LayoutDirection = GameText.IsRtl ? Control.LayoutDirectionEnum.Rtl : Control.LayoutDirectionEnum.Ltr;
            _langVersion = GameText.Version;
            BuildMenu();
            _introRoot = null;
            if (withIntro) BuildIntro();
            _open = false;
            _menuRoot.Visible = false;
            if (wasOpen) Show(_tab);
            ApplyBlocking();
        }

        // ---------------- Montagem ----------------
        void BuildMenu()
        {
            ColorRect scrim = Ui.Add(_ui, new ColorRect { Color = UiTheme.Scrim, Name = "Menu" });
            Ui.FullRect(scrim);
            _menuRoot = scrim;

            PanelContainer window = Ui.Card(scrim, UiTheme.Surface, UiTheme.Space4);
            Ui.FullRect(window);
            window.OffsetLeft = 32; window.OffsetTop = 32; window.OffsetRight = -32; window.OffsetBottom = -32;

            VBoxContainer col = Ui.VBox(window, UiTheme.Space3);
            HBoxContainer header = Ui.HBox(col, UiTheme.Space1);

            string[] tabKeys = { "menu.tab.character", "menu.tab.inventory", "menu.tab.evolution", "menu.tab.missions", "tab.styles", "tab.craft", "menu.tab.map" };
            _tabButtons = new Button[tabKeys.Length];
            for (int i = 0; i < tabKeys.Length; i++)
            {
                Tab t = (Tab)i;
                _tabButtons[i] = Ui.Button(header, Loc.T(tabKeys[i]), ButtonKind.Secondary, () => Show(t));
                _tabButtons[i].CustomMinimumSize = new Vector2(150f, UiTheme.ButtonHeight);
            }
            _wallet = Ui.Label(header, "", UiTheme.BodySize, UiTheme.TextSecondary, HorizontalAlignment.Right);
            _wallet.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _wallet.VerticalAlignment = VerticalAlignment.Center;
            _wallet.AutowrapMode = TextServer.AutowrapMode.Off;
            Button close = Ui.Button(header, Loc.T("menu.close"), ButtonKind.Secondary, Close);
            close.CustomMinimumSize = new Vector2(150f, UiTheme.ButtonHeight);

            _content = Ui.Add(col, new Control { Name = "Content" });
            _content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;

            _panels = new MenuPanel[] { new CharacterPanel(), new InventoryPanel(), new EvolutionPanel(), new MissionsPanel(),
                new StylesPanel(), new CraftPanel(), new MapPanel() };
            foreach (MenuPanel p in _panels)
            {
                p.Setup(_player, _content, _map, this);
                p.Root.Visible = false;
            }
        }

        void BuildIntro()
        {
            PlayerState s = _player.State;
            RaceDefinition race = s.Race;

            ColorRect scrim = Ui.Add(_ui, new ColorRect { Color = UiTheme.Scrim, Name = "Apresentação" });
            Ui.FullRect(scrim);
            _introRoot = scrim;

            CenterContainer center = Ui.Add(scrim, new CenterContainer());
            Ui.FullRect(center);
            PanelContainer card = Ui.Card(center, UiTheme.Surface, 40);
            card.CustomMinimumSize = new Vector2(880f, 0f);
            VBoxContainer v = Ui.VBox(card, UiTheme.Space2);

            Ui.Label(v, Loc.T("intro.born_as"), UiTheme.BodySize, UiTheme.TextSecondary, HorizontalAlignment.Center);
            Ui.Label(v, Loc.RaceName(race.Id), 48, UiTheme.RaceRarity(race.Rarity), HorizontalAlignment.Center);
            Ui.Label(v, Loc.F("intro.rarity", Loc.RaceRarityName(race.Rarity), Ui.Percent((float)s.Races.EffectiveChance(race.Id))),
                UiTheme.BodySize, UiTheme.TextSecondary, HorizontalAlignment.Center);
            Ui.Label(v, Loc.T("race." + race.Id + ".desc"), UiTheme.BodySize, UiTheme.TextPrimary, HorizontalAlignment.Center);
            Ui.Label(v, Texts.Passives(race.Id, s.Profile.Evolution.Stage), UiTheme.BodySize, UiTheme.Accent, HorizontalAlignment.Center);
            Ui.Label(v, Loc.T("intro.skin_note"), UiTheme.SmallSize, UiTheme.TextSecondary, HorizontalAlignment.Center);
            Button start = Ui.Button(v, Loc.T("intro.start"), ButtonKind.Primary, CloseIntro);
            start.CustomMinimumSize = new Vector2(0f, 64f);
            start.CallDeferred(Control.MethodName.GrabFocus);
        }

        // ---------------- Abrir / fechar ----------------
        public override void _Process(double delta)
        {
            if (_reader == null) return;
            if (GameText.Version != _langVersion) { Rebuild(false); return; }
            if (_introRoot != null && _introRoot.Visible) return;

            if (_open && _reader.CloseMenuPressed) Close();
            else if (_reader.MenuTogglePressed) { if (_open) Close(); else Show(_tab); }
            else if (_reader.CharacterPressed) ToggleTab(Tab.Character);
            else if (_reader.InventoryPressed) ToggleTab(Tab.Inventory);
            else if (_reader.EvolutionPressed) ToggleTab(Tab.Evolution);
            else if (_reader.MissionsPressed) ToggleTab(Tab.Missions);
            else if (_reader.MapPressed) ToggleTab(Tab.Map);

            if (!_open) return;
            _panels[(int)_tab].Tick();
            long hash = StateHash(_player.State);
            if (hash != _lastHash)
            {
                _lastHash = hash;
                _panels[(int)_tab].Refresh();
                CharacterProfile p = _player.State.Profile;
                _wallet.Text = Loc.F("menu.wallet", p.Wallet.Gold, p.Wallet.Rubies);
            }
        }

        /// <summary>Gancho de teste (variável NX_MENU=0..6): pula a apresentação e abre a aba.</summary>
        public void DebugOpen(int tab) { if (_introRoot != null) CloseIntro(); if (tab >= 0) Show((Tab)tab); CallDeferred(nameof(DebugSizes)); }
        void DebugSizes() { GD.Print("DBG ui=" + _ui.Size + " anchors=" + _ui.AnchorRight + "," + _ui.AnchorBottom + " menu=" + _menuRoot.Size + " vp=" + GetViewport().GetVisibleRect().Size); }

        void ToggleTab(Tab t) { if (_open && _tab == t) Close(); else Show(t); }

        public void Show(Tab t)
        {
            _tab = t;
            for (int i = 0; i < _panels.Length; i++)
            {
                bool active = i == (int)t;
                _panels[i].Root.Visible = active;
                if (active) _tabButtons[i].AddThemeColorOverride("font_color", UiTheme.Accent);
                else _tabButtons[i].RemoveThemeColorOverride("font_color");
            }
            _open = true;
            _menuRoot.Visible = true;
            _lastHash = long.MinValue;   // força atualizar
            ApplyBlocking();
        }

        public void Close()
        {
            _open = false;
            _menuRoot.Visible = false;
            ApplyBlocking();
        }

        /// <summary>Só desenvolvimento: fecha a apresentação e abre uma aba (ou deixa tudo fechado se t for nulo).</summary>
        public void DebugOpen(Tab? t)
        {
            CloseIntro();
            if (t.HasValue) Show(t.Value);
        }

        void CloseIntro()
        {
            _introRoot.Visible = false;
            ApplyBlocking();
        }

        /// <summary>Força o painel aberto a se atualizar (ações que não mudam o estado do jogador, ex.: trocar opção).</summary>
        public void Touch() { _lastHash = long.MinValue; }

        void ApplyBlocking()
        {
            bool blocking = _open || (_introRoot != null && _introRoot.Visible);
            if (_reader != null) _reader.Blocked = blocking;
            if (Hud.Instance != null) Hud.Instance.Hidden = blocking;
            InputState.SetCursorLocked(!blocking);
        }

        static long StateHash(PlayerState s)
        {
            CharacterProfile p = s.Profile;
            long h = 17;
            unchecked
            {
                h = h * 31 + s.StatsVersion;
                h = h * 31 + s.Inventory.Version;
                h = h * 31 + s.Equipment.Version;
                h = h * 31 + s.Missions.Version;
                h = h * 31 + s.Buffs.Version;
                h = h * 31 + s.StyleVersion;
                h = h * 31 + p.Level;
                h = h * 31 + p.Xp;
                h = h * 31 + p.Wallet.Gold;
                h = h * 31 + p.Wallet.Rubies;
                h = h * 31 + p.Evolution.Stage;
                h = h * 31 + p.UnspentPoints;
                h = h * 31 + (int)p.Race;
                h = h * 31 + s.Exploration.Version;
            }
            return h;
        }
    }

    /// <summary>Base dos painéis: montados uma vez, atualizados quando o estado muda.</summary>
    public abstract class MenuPanel
    {
        public Control Root { get; private set; }
        protected PlayerBody Player { get; private set; }
        protected WorldMap Map { get; private set; }
        protected GameMenu Menu { get; private set; }
        protected PlayerState S { get { return Player.State; } }

        public void Setup(PlayerBody player, Control parent, WorldMap map, GameMenu menu)
        {
            Player = player;
            Map = map;
            Menu = menu;
            Root = Ui.Add(parent, new MarginContainer { Name = GetType().Name });
            Ui.FullRect(Root);
            Build();
        }

        protected abstract void Build();
        public abstract void Refresh();
        /// <summary>Chamado a cada quadro com o painel aberto (o mapa move o marcador do jogador).</summary>
        public virtual void Tick() { }
    }
}
