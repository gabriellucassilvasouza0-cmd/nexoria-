using System.Collections.Generic;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// HUD de jogo desenhado por IMGUI (barras, avisos, botões de toque). Os menus ficam em Nexoria.UI (uGUI).
    /// Hidden = true enquanto um menu está aberto, para o HUD não ficar por cima.
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        public static HudController Instance;

        public PlayerController Player;
        public BossController Boss;
        public InputReader Reader;
        public bool Hidden;

        const int MaxToasts = 5;
        const float ToastSeconds = 3.5f;
        readonly List<string> _toasts = new List<string>();
        readonly List<float> _toastTimes = new List<float>();
        GUIStyle _label;
        GUIStyle _center;
        GUIStyle _small;
        GUIStyle _right;
        GUIStyle _title;

        string _bannerKicker, _bannerTitle, _bannerSub;
        float _bannerTime;
        string _prompt;
        int _promptFrame = -10;

        void Awake() { Instance = this; }

        /// <summary>Mensagem grande ao entrar numa região ou reino (seção 5).</summary>
        public static void Banner(string kicker, string title, string sub)
        {
            if (Instance == null) return;
            Instance._bannerKicker = kicker; Instance._bannerTitle = title; Instance._bannerSub = sub;
            Instance._bannerTime = 3.2f;
        }

        /// <summary>Texto da ação disponível agora (chame a cada quadro enquanto ela existir).</summary>
        public static void SetPrompt(string text)
        {
            if (Instance == null) return;
            Instance._prompt = text;
            Instance._promptFrame = Time.frameCount;
        }

        bool PromptVisible { get { return _prompt != null && Time.frameCount - _promptFrame <= 1; } }

        public static void Toast(string message)
        {
            if (Instance == null || string.IsNullOrEmpty(message)) return;
            Instance._toasts.Add(message);
            Instance._toastTimes.Add(ToastSeconds);
            while (Instance._toasts.Count > MaxToasts)
            {
                Instance._toasts.RemoveAt(0);
                Instance._toastTimes.RemoveAt(0);
            }
        }

        void Update()
        {
            if (_bannerTime > 0f) _bannerTime -= Time.deltaTime;
            if (Reader != null) Reader.InteractAvailable = PromptVisible;
            for (int i = _toastTimes.Count - 1; i >= 0; i--)
            {
                _toastTimes[i] -= Time.deltaTime;
                if (_toastTimes[i] <= 0f)
                {
                    _toastTimes.RemoveAt(i);
                    _toasts.RemoveAt(i);
                }
            }
        }

        static void Bar(Rect r, float fraction, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void EnsureStyles()
        {
            int size = Mathf.RoundToInt(Screen.height * 0.026f);
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label);
                _label.normal.textColor = Color.white;
                _center = new GUIStyle(_label);
                _center.alignment = TextAnchor.MiddleCenter;
                _small = new GUIStyle(_label);
                _right = new GUIStyle(_label);
                _right.alignment = TextAnchor.UpperRight;
                _title = new GUIStyle(_center);
                _title.fontStyle = FontStyle.Bold;
            }
            _right.fontSize = Mathf.RoundToInt(size * 0.85f);
            _title.fontSize = Mathf.RoundToInt(size * 2.0f);
            _label.fontSize = size;
            _center.fontSize = Mathf.RoundToInt(size * 1.15f);
            _small.fontSize = Mathf.RoundToInt(size * 0.8f);
        }

        void OnGUI()
        {
            if (Hidden || Player == null || Player.Combat == null || Player.State == null) return;
            EnsureStyles();

            float u = Screen.height * 0.03f;
            Combatant c = Player.Combat;
            PlayerState s = Player.State;
            CharacterProfile p = s.Profile;

            Bar(new Rect(u, u, u * 12f, u * 0.9f), c.Health / c.MaxHealth, new Color(0.85f, 0.15f, 0.15f));
            Bar(new Rect(u, u * 2.1f, u * 12f, u * 0.6f), c.Stamina / c.MaxStamina, new Color(0.2f, 0.8f, 0.3f));
            Bar(new Rect(u, u * 3.0f, u * 12f, u * 0.6f), c.Mana / Mathf.Max(1f, c.MaxMana), new Color(0.2f, 0.4f, 0.95f));
            float xpFrac = p.XpLocked ? 1f : (float)((double)p.Xp / XpCurve.ToNext(p.Level));
            Bar(new Rect(u, u * 3.9f, u * 12f, u * 0.35f), xpFrac, new Color(0.85f, 0.7f, 0.3f));

            string line1 = Loc.F("hud.identity", Loc.RaceName(p.Race), Loc.RaceRarityName(s.Race.Rarity), p.Level, p.Evolution.Stage);
            string line2 = Loc.F("hud.wallet", p.Wallet.Gold, p.Wallet.Rubies);
            GUI.Label(new Rect(u, u * 4.4f, u * 24f, u * 2.4f), line1 + "\n" + line2, _label);

            float y = u * 6.9f;
            if (p.UnspentPoints > 0)
            {
                GUI.Label(new Rect(u, y, u * 24f, u * 1.2f), Loc.F("hud.points", p.UnspentPoints), _label);
                y += u * 1.2f;
            }
            foreach (PotionEffect e in new[] { PotionEffect.Strength, PotionEffect.Speed, PotionEffect.Resistance })
            {
                float left = s.Buffs.Remaining(e);
                if (left <= 0f) continue;
                GUI.Label(new Rect(u, y, u * 24f, u * 1.1f),
                    Loc.F("hud.buff", Loc.T("effect." + e), Mathf.RoundToInt(s.Buffs.Magnitude(e) * 100f), Mathf.CeilToInt(left)), _small);
                y += u * 1.0f;
            }
            MissionTracker mt = s.Missions;
            if (mt.Active != null)
            {
                GUI.Label(new Rect(u, y, u * 28f, u * 1.2f),
                    Loc.F("hud.mission", Loc.T("mission." + mt.Active.Id + ".title"), mt.Kills, mt.Active.KillsRequired), _label);
                y += u * 1.2f;
            }
            DungeonController dg = DungeonController.Current;
            if (dg != null)
            {
                DungeonRun run = dg.Run;
                string line = !run.BossAlive
                    ? Loc.F("dungeon.boss_timer", Mathf.FloorToInt(run.BossRespawnIn / 60f) + ":" + Mathf.CeilToInt(run.BossRespawnIn % 60f).ToString("00"))
                    : run.AllAreasCleared ? Loc.T("dungeon.boss_progress")
                    : Loc.F("dungeon.progress", run.AreaIndex + 1, run.Def.EnemiesPerArea.Length, run.RemainingInArea);
                GUI.Label(new Rect(u, y, u * 28f, u * 1.2f), line, _label);
            }

            DrawRegion(u, s);
            if (_bannerTime > 0f && _bannerTitle != null)
            {
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_bannerTime));
                float by = Screen.height * 0.16f;
                if (!string.IsNullOrEmpty(_bannerKicker)) GUI.Label(new Rect(0f, by, Screen.width, u * 1.2f), _bannerKicker, _center);
                GUI.Label(new Rect(0f, by + u * 1.1f, Screen.width, u * 2.4f), _bannerTitle, _title);
                GUI.Label(new Rect(0f, by + u * 3.4f, Screen.width, u * 1.2f), _bannerSub, _center);
                GUI.color = Color.white;
            }

            BossController boss = DungeonController.Current != null ? DungeonController.Current.Boss : Boss;
            if (boss != null && boss.IsAlive && Player.IsAlive
                && (boss.transform.position - Player.transform.position).sqrMagnitude < 45f * 45f)
            {
                Combatant b = boss.Encounter.Body;
                float w = Screen.width * 0.5f;
                float x = (Screen.width - w) * 0.5f;
                GUI.Label(new Rect(x, u * 0.2f, w, u * 1.2f), boss.BossName + (boss.InFury ? "  " + Loc.T("hud.fury") : ""), _center);
                Bar(new Rect(x, u * 1.5f, w, u * 0.9f), b.Health / b.MaxHealth, boss.InFury ? new Color(0.6f, 0.1f, 0.8f) : new Color(0.9f, 0.5f, 0.1f));
            }

            for (int i = 0; i < _toasts.Count; i++)
                GUI.Label(new Rect(0f, Screen.height * 0.34f + i * u * 1.3f, Screen.width, u * 1.3f), _toasts[i], _center);

            bool touch = Reader != null && Reader.TouchUiActive;
            if (PromptVisible && !c.IsDead)
            {
                if (touch) DrawButton(TouchLayout.Interact, _prompt, new Color(0.9f, 0.55f, 0.3f, 0.85f));
                else GUI.Label(new Rect(0f, Screen.height * 0.7f, Screen.width, u * 1.4f), "[F] " + _prompt, _center);
            }
            if (!c.IsDead && !touch)
                GUI.Label(new Rect(u, Screen.height - u * 2.2f, Screen.width, u * 2f), Loc.T("hud.help_pc"), _small);

            if (c.IsDead)
                GUI.Label(new Rect(0f, Screen.height * 0.45f, Screen.width, u * 2f), Loc.T("hud.dead"), _center);

            if (touch) DrawTouchUi();
        }

        void DrawTouchUi()
        {
            DrawButton(TouchLayout.Attack, Loc.T("touch.attack"), new Color(0.9f, 0.3f, 0.2f, 0.55f));
            DrawButton(TouchLayout.Dodge, Loc.T("touch.dodge"), new Color(0.3f, 0.7f, 0.9f, 0.55f));
            DrawButton(TouchLayout.Block, Loc.T("touch.block"), new Color(0.8f, 0.8f, 0.3f, 0.55f));
            DrawButton(TouchLayout.Run, Loc.T("touch.run"), Reader.RunToggled ? new Color(0.56f, 0.84f, 0.72f, 0.85f) : new Color(0.3f, 0.5f, 0.45f, 0.55f));
            DrawButton(TouchLayout.Menu, Loc.T("touch.menu"), new Color(0.15f, 0.18f, 0.24f, 0.8f));
            DrawButton(TouchLayout.Map, Loc.T("touch.map"), new Color(0.15f, 0.18f, 0.24f, 0.8f));

            if (Reader.JoystickActive)
            {
                float r = Reader.JoystickRadiusPixels;
                Vector2 o = Reader.JoystickOrigin;
                Vector2 k = Reader.JoystickCurrent;
                Vector2 kc = o + Vector2.ClampMagnitude(k - o, r);
                GUI.color = new Color(1f, 1f, 1f, 0.25f);
                GUI.DrawTexture(new Rect(o.x - r, Screen.height - o.y - r, r * 2f, r * 2f), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, 0.6f);
                GUI.DrawTexture(new Rect(kc.x - r * 0.3f, Screen.height - kc.y - r * 0.3f, r * 0.6f, r * 0.6f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        /// <summary>Canto superior direito: região, reino, nível recomendado e se o PvP está ligado.</summary>
        void DrawRegion(float u, PlayerState s)
        {
            bool touch = Reader != null && Reader.TouchUiActive;
            float w = u * 16f, x = Screen.width - w - u, y = touch ? u * 4.4f : u * 0.6f;   // no celular, abaixo de MENU/MAPA
            DungeonController dg = DungeonController.Current;
            if (dg != null)
            {
                GUI.Label(new Rect(x, y, w, u * 3f), Loc.T("dungeon." + dg.Def.Id + ".name") + "\n" + Loc.T("rank." + dg.Def.Rank)
                    + "\n" + Loc.T(PvpRules.Allowed(null, true, dg.Run.PvpEnabled) ? "world.pvp_zone" : "world.safe_zone"), _right);
                return;
            }
            RegionDefinition r = s.Exploration.CurrentRegion;
            if (r == null) return;
            bool pvp = PvpRules.Allowed(r, false, false);
            GUI.Label(new Rect(x, y, w, u * 3f), Loc.T("region." + r.Id + ".name") + "\n"
                + Loc.T("kingdom." + r.Kingdom + ".name") + " · " + Loc.F("world.recommended", r.MinLevel, r.MaxLevel) + "\n"
                + Loc.T(pvp ? "world.pvp_zone" : "world.safe_zone"), _right);
        }

        void DrawButton(Rect screenRect, string text, Color color)
        {
            Rect g = TouchLayout.ToGui(screenRect);
            GUI.color = color;
            GUI.DrawTexture(g, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(g, text, _center);
        }
    }
}
