using Nexoria.Core;
using Nexoria.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Nexoria.UI
{
    /// <summary>
    /// Menus do jogo (uGUI criado por código): Personagem, Inventário, Evolução e Missões,
    /// mais a apresentação da raça ao entrar. Funciona com mouse e toque (InputSystemUIInputModule).
    /// </summary>
    public sealed class GameMenu : MonoBehaviour
    {
        public enum Tab { Character = 0, Inventory = 1, Evolution = 2, Missions = 3, Map = 4 }

        PlayerController _player;
        InputReader _reader;
        WorldMap _map;
        GameObject _menuRoot;
        GameObject _introRoot;
        MenuPanel[] _panels;
        Button[] _tabButtons;
        Text _wallet;
        Tab _tab = Tab.Inventory;
        bool _open;
        long _lastHash = long.MinValue;

        public bool IsOpen { get { return _open; } }

        public static GameMenu Create(PlayerController player, InputReader reader, WorldMap map)
        {
            EnsureEventSystem();
            GameObject go = new GameObject("NexoriaUI");
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            GameMenu menu = go.AddComponent<GameMenu>();
            menu.Init(player, reader, map);
            return menu;
        }

        static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();   // criado por código já recebe as ações padrão de UI
        }

        void Init(PlayerController player, InputReader reader, WorldMap map)
        {
            _player = player;
            _reader = reader;
            _map = map;
            BuildMenu();
            BuildIntro();
            _menuRoot.SetActive(false);
            ApplyBlocking();
        }

        // ---------------- Montagem ----------------
        void BuildMenu()
        {
            RectTransform canvasRt = (RectTransform)transform;
            Image scrim = Ui.Panel(canvasRt, "Menu", UiTheme.Scrim);
            Ui.Stretch(scrim.rectTransform, 0f, 0f, 0f, 0f);
            _menuRoot = scrim.gameObject;

            Image window = Ui.Panel(scrim.transform, "Window", UiTheme.Surface);
            Ui.Stretch(window.rectTransform, 40f, 40f, 40f, 40f);

            RectTransform header = Ui.Rect("Header", window.transform);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -UiTheme.Space3);
            header.sizeDelta = new Vector2(-UiTheme.Space4 * 2f, UiTheme.ButtonHeight);
            HorizontalLayoutGroup h = Ui.HStack(header, UiTheme.Space1, 0);
            h.childForceExpandHeight = true;

            string[] tabKeys = { "menu.tab.character", "menu.tab.inventory", "menu.tab.evolution", "menu.tab.missions", "menu.tab.map" };
            _tabButtons = new Button[tabKeys.Length];
            for (int i = 0; i < tabKeys.Length; i++)
            {
                Tab t = (Tab)i;
                _tabButtons[i] = Ui.Button(header, Loc.T(tabKeys[i]), ButtonKind.Secondary, delegate { Show(t); });
                Ui.Size(_tabButtons[i], 210f, UiTheme.ButtonHeight, 0f);
            }

            _wallet = Ui.Label(header, "", UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.MiddleRight);
            Ui.Size(_wallet, 200f, UiTheme.ButtonHeight, 1f);

            Button close = Ui.Button(header, Loc.T("menu.close"), ButtonKind.Secondary, Close);
            Ui.Size(close, 180f, UiTheme.ButtonHeight, 0f);

            RectTransform content = Ui.Stretch(Ui.Rect("Content", window.transform),
                UiTheme.Space4, UiTheme.Space3 * 2f + UiTheme.ButtonHeight, UiTheme.Space4, UiTheme.Space3);

            _panels = new MenuPanel[]
            {
                new CharacterPanel(), new InventoryPanel(), new EvolutionPanel(), new MissionsPanel(), new MapPanel()
            };
            for (int i = 0; i < _panels.Length; i++)
            {
                _panels[i].Setup(_player, content, _map);
                _panels[i].Root.gameObject.SetActive(false);
            }
        }

        void BuildIntro()
        {
            PlayerState s = _player.State;
            RaceDefinition race = s.Race;

            Image scrim = Ui.Panel(transform, "RaceIntro", UiTheme.Scrim);
            Ui.Stretch(scrim.rectTransform, 0f, 0f, 0f, 0f);
            _introRoot = scrim.gameObject;

            Image card = Ui.Panel(scrim.transform, "Card", UiTheme.Surface);
            Ui.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 760f));
            card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            VerticalLayoutGroup v = Ui.VStack(card.rectTransform, UiTheme.Space2, 48);
            v.childAlignment = TextAnchor.UpperCenter;

            Ui.Size(Ui.Label(card.transform, Loc.T("intro.born_as"), UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.MiddleCenter), -1f, 36f, -1f);
            Text name = Ui.Label(card.transform, Loc.RaceName(race.Id), 56, UiTheme.RaceRarity(race.Rarity), TextAnchor.MiddleCenter);
            name.fontStyle = FontStyle.Bold;
            Ui.Size(name, -1f, 72f, -1f);
            Ui.Size(Ui.Label(card.transform, Loc.F("intro.rarity", Loc.RaceRarityName(race.Rarity), Ui.Percent((float)s.Races.EffectiveChance(race.Id))),
                UiTheme.BodySize, UiTheme.TextSecondary, TextAnchor.MiddleCenter), -1f, 36f, -1f);
            Ui.Size(Ui.Label(card.transform, Loc.T("race." + race.Id + ".desc"), UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperCenter), -1f, 150f, -1f);
            Ui.Size(Ui.Label(card.transform, Texts.Passives(race.Id, 0), UiTheme.BodySize, UiTheme.Accent, TextAnchor.UpperCenter), -1f, 110f, -1f);
            Ui.Size(Ui.Label(card.transform, Loc.T("intro.skin_note"), UiTheme.SmallSize, UiTheme.TextSecondary, TextAnchor.MiddleCenter), -1f, 60f, -1f);

            Button start = Ui.Button(card.transform, Loc.T("intro.start"), ButtonKind.Primary, CloseIntro);
            Ui.Size(start, -1f, 72f, -1f);
        }

        // ---------------- Abrir / fechar ----------------
        void Update()
        {
            if (_reader == null) return;
            if (_introRoot.activeSelf) return;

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
                _wallet.text = Loc.F("menu.wallet", p.Wallet.Gold, p.Wallet.Rubies);
            }
        }

        void ToggleTab(Tab t)
        {
            if (_open && _tab == t) Close();
            else Show(t);
        }

        public void Show(Tab t)
        {
            _tab = t;
            for (int i = 0; i < _panels.Length; i++)
            {
                bool active = i == (int)t;
                _panels[i].Root.gameObject.SetActive(active);
                Ui.ButtonText(_tabButtons[i]).color = active ? UiTheme.Accent : UiTheme.TextPrimary;
            }
            _open = true;
            _menuRoot.SetActive(true);
            _lastHash = long.MinValue;   // força atualizar
            ApplyBlocking();
        }

        public void Close()
        {
            _open = false;
            _menuRoot.SetActive(false);
            ApplyBlocking();
        }

        void CloseIntro()
        {
            _introRoot.SetActive(false);
            ApplyBlocking();
        }

        void ApplyBlocking()
        {
            bool blocking = _open || (_introRoot != null && _introRoot.activeSelf);
            if (_reader != null) _reader.Blocked = blocking;
            if (HudController.Instance != null) HudController.Instance.Hidden = blocking;
            if (!Application.isMobilePlatform) InputReader.SetCursorLocked(!blocking);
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
        public RectTransform Root { get; private set; }
        protected PlayerController Player { get; private set; }
        protected WorldMap Map { get; private set; }
        protected PlayerState S { get { return Player.State; } }

        public void Setup(PlayerController player, RectTransform parent, WorldMap map)
        {
            Player = player;
            Map = map;
            Root = Ui.Stretch(Ui.Rect(GetType().Name, parent), 0f, 0f, 0f, 0f);
            Build();
        }

        protected abstract void Build();
        public abstract void Refresh();
        /// <summary>Chamado a cada quadro com o painel aberto (o mapa usa para mover o marcador do jogador).</summary>
        public virtual void Tick() { }
    }
}
