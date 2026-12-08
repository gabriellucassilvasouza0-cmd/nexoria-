using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Game;

namespace Nexoria.GodotApp.Ui
{
    /// <summary>
    /// HUD de jogo: barras, identidade, poderes, região, avisos, faixa de região, Boss, ação de contexto e botões de toque.
    /// Hidden = true enquanto um menu está aberto, para o HUD não ficar por cima.
    /// </summary>
    public partial class Hud : CanvasLayer
    {
        public static Hud Instance;

        public PlayerBody Player;
        public BossBody FieldBoss;
        public InputState Reader;
        public bool Hidden { get { return !_root.Visible; } set { _root.Visible = !value; } }

        const int MaxToasts = 5;
        const float ToastSeconds = 3.5f;
        readonly List<string> _toasts = new List<string>();
        readonly List<float> _toastTimes = new List<float>();
        bool _toastsDirty;

        Control _root;
        ColorRect _hp, _st, _mp, _xp, _bossFill;
        Control _bossBox;
        Label _left, _region, _kicker, _bannerTitle, _bannerSub, _bossName, _prompt, _help, _dead;
        VBoxContainer _toastBox;
        TouchOverlay _touch;
        string _bk, _bt, _bs, _promptText;
        float _bannerTime;
        ulong _promptFrame;

        public override void _EnterTree() { Instance = this; Layer = 5; }

        public override void _Ready()
        {
            _root = new Control { Name = "HUD", MouseFilter = Control.MouseFilterEnum.Ignore };
            Ui.FullRect(_root);
            AddChild(_root);

            _hp = Bar(new Vector2(24f, 24f), new Vector2(360f, 22f), new Color(0.85f, 0.15f, 0.15f));
            _st = Bar(new Vector2(24f, 52f), new Vector2(360f, 14f), new Color(0.2f, 0.8f, 0.3f));
            _mp = Bar(new Vector2(24f, 72f), new Vector2(360f, 14f), new Color(0.2f, 0.4f, 0.95f));
            _xp = Bar(new Vector2(24f, 92f), new Vector2(360f, 8f), new Color(0.85f, 0.7f, 0.3f));

            _left = Text(new Vector2(24f, 108f), new Vector2(620f, 400f), UiTheme.BodySize, HorizontalAlignment.Left);
            _region = Text(Vector2.Zero, new Vector2(460f, 100f), UiTheme.SmallSize, HorizontalAlignment.Right);

            _kicker = Centered(0.16f, UiTheme.BodySize);
            _bannerTitle = Centered(0.16f, 44);
            _bannerSub = Centered(0.16f, UiTheme.BodySize);

            _bossBox = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _root.AddChild(_bossBox);
            _bossName = Text(Vector2.Zero, new Vector2(800f, 30f), UiTheme.BodySize, HorizontalAlignment.Center);
            _bossName.Reparent(_bossBox);
            _bossFill = new ColorRect();
            ColorRect bossBg = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Position = new Vector2(0f, 34f), Size = new Vector2(800f, 20f), MouseFilter = Control.MouseFilterEnum.Ignore };
            _bossBox.AddChild(bossBg);
            _bossFill.Position = new Vector2(0f, 34f);
            _bossFill.MouseFilter = Control.MouseFilterEnum.Ignore;
            _bossBox.AddChild(_bossFill);

            _toastBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _toastBox.AddThemeConstantOverride("separation", 4);
            _root.AddChild(_toastBox);

            _prompt = Centered(0.7f, UiTheme.HeadingSize);
            _help = Text(Vector2.Zero, new Vector2(1500f, 60f), UiTheme.SmallSize, HorizontalAlignment.Left);
            _dead = Centered(0.45f, 40);

            _touch = new TouchOverlay();
            Ui.FullRect(_touch);
            _root.AddChild(_touch);
        }

        ColorRect Bar(Vector2 pos, Vector2 size, Color color)
        {
            ColorRect bg = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Position = pos, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
            _root.AddChild(bg);
            ColorRect fill = new ColorRect { Color = color, Position = pos, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
            fill.SetMeta("w", size.X);
            _root.AddChild(fill);
            return fill;
        }

        static void SetBar(ColorRect fill, float fraction)
        {
            float w = (float)fill.GetMeta("w");
            fill.Size = new Vector2(w * Mathf.Clamp(fraction, 0f, 1f), fill.Size.Y);
        }

        Label Text(Vector2 pos, Vector2 size, int fontSize, HorizontalAlignment align)
        {
            Label l = new Label { Position = pos, Size = size, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.AddThemeFontSizeOverride("font_size", fontSize);
            l.AddThemeColorOverride("font_color", Colors.White);
            l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
            l.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.05f, 0.09f, 0.95f));
            l.AddThemeConstantOverride("outline_size", 4);
            l.AddThemeConstantOverride("shadow_offset_x", 1);
            l.AddThemeConstantOverride("shadow_offset_y", 2);
            _root.AddChild(l);
            return l;
        }

        Label Centered(float yFraction, int fontSize)
        {
            Label l = Text(Vector2.Zero, Vector2.Zero, fontSize, HorizontalAlignment.Center);
            l.SetMeta("y", yFraction);
            return l;
        }

        // ---------------- API usada pelo jogo ----------------
        /// <summary>Mensagem grande ao entrar numa região ou reino (seção 5).</summary>
        public static void Banner(string kicker, string title, string sub)
        {
            if (Instance == null) return;
            Instance._bk = kicker; Instance._bt = title; Instance._bs = sub;
            Instance._bannerTime = 3.2f;
        }

        /// <summary>Ação disponível agora (chame a cada quadro enquanto ela existir).</summary>
        public static void SetPrompt(string text)
        {
            if (Instance == null) return;
            Instance._promptText = text;
            Instance._promptFrame = Engine.GetProcessFrames();
        }

        bool PromptVisible { get { return _promptText != null && Engine.GetProcessFrames() - _promptFrame <= 1; } }

        public static void Toast(string message)
        {
            if (Instance == null || string.IsNullOrEmpty(message)) return;
            Instance._toasts.Add(message);
            Instance._toastTimes.Add(ToastSeconds);
            while (Instance._toasts.Count > MaxToasts) { Instance._toasts.RemoveAt(0); Instance._toastTimes.RemoveAt(0); }
            Instance._toastsDirty = true;
        }

        // ---------------- Atualização ----------------
        public override void _Process(double delta)
        {
            float dt = (float)delta;
            Vector2 screen = GetViewport().GetVisibleRect().Size;
            TouchLayout.Screen = screen;
            if (_bannerTime > 0f) _bannerTime -= dt;
            if (Reader != null) Reader.InteractAvailable = PromptVisible;
            for (int i = _toastTimes.Count - 1; i >= 0; i--)
            {
                _toastTimes[i] -= dt;
                if (_toastTimes[i] <= 0f) { _toastTimes.RemoveAt(i); _toasts.RemoveAt(i); _toastsDirty = true; }
            }
            if (Hidden || Player == null || Player.Combat == null || Player.State == null) return;

            bool touch = Reader != null && Reader.TouchUiActive;
            Combatant c = Player.Combat;
            PlayerState s = Player.State;
            CharacterProfile p = s.Profile;

            SetBar(_hp, c.Health / c.MaxHealth);
            SetBar(_st, c.Stamina / c.MaxStamina);
            SetBar(_mp, c.Mana / Mathf.Max(1f, c.MaxMana));
            SetBar(_xp, p.XpLocked ? 1f : (float)((double)p.Xp / XpCurve.ToNext(p.Level)));

            List<string> lines = new List<string>();
            lines.Add(Loc.F("hud.identity", Loc.RaceName(p.Race), Loc.RaceRarityName(s.Race.Rarity), p.Level, p.Evolution.Stage));
            lines.Add(Loc.F("hud.wallet", p.Wallet.Gold, p.Wallet.Rubies));
            if (p.UnspentPoints > 0) lines.Add(Loc.F("hud.points", p.UnspentPoints));
            foreach (PotionEffect e in new[] { PotionEffect.Strength, PotionEffect.Speed, PotionEffect.Resistance })
            {
                float left = s.Buffs.Remaining(e);
                if (left > 0f) lines.Add(Loc.F("hud.buff", Loc.T("effect." + e), Mathf.RoundToInt(s.Buffs.Magnitude(e) * 100f), Mathf.CeilToInt(left)));
            }
            lines.Add(PowersLine(Player.Powers, p));
            MissionTracker mt = s.Missions;
            if (mt.Active != null) lines.Add(Loc.F("hud.mission", Loc.T("mission." + mt.Active.Id + ".title"), mt.Kills, mt.Active.KillsRequired));
            Dungeon dg = Dungeon.Current;
            if (dg != null)
            {
                DungeonRun run = dg.Run;
                lines.Add(!run.BossAlive
                    ? Loc.F("dungeon.boss_timer", Mathf.FloorToInt(run.BossRespawnIn / 60f) + ":" + Mathf.CeilToInt(run.BossRespawnIn % 60f).ToString("00"))
                    : run.AllAreasCleared ? Loc.T("dungeon.boss_progress")
                    : Loc.F("dungeon.progress", run.AreaIndex + 1, run.Def.EnemiesPerArea.Length, run.RemainingInArea));
            }
            _left.Text = string.Join("\n", lines);

            // canto superior direito: região, reino, nível recomendado e PvP (no celular, abaixo de MENU/MAPA)
            _region.Position = new Vector2(screen.X - 484f, touch ? Mathf.Min(screen.X, screen.Y) * 0.13f : 18f);
            _region.Text = RegionText(s);

            // faixa de região/reino
            bool banner = _bannerTime > 0f && _bt != null;
            float alpha = Mathf.Clamp(_bannerTime, 0f, 1f);
            Place(_kicker, screen, 0f, banner ? _bk : "", alpha);
            Place(_bannerTitle, screen, 32f, banner ? _bt : "", alpha);
            Place(_bannerSub, screen, 92f, banner ? _bs : "", alpha);

            // Boss perto
            BossBody boss = dg != null ? dg.Boss : FieldBoss;
            bool showBoss = boss != null && boss.IsAlive && Player.IsAlive && Targets.FlatDistance(boss.GlobalPosition, Player.GlobalPosition) < 45f;
            _bossBox.Visible = showBoss;
            if (showBoss)
            {
                Combatant b = boss.Encounter.Body;
                _bossBox.Position = new Vector2((screen.X - 800f) / 2f, 10f);
                _bossName.Text = boss.BossName + (boss.InFury ? "  " + Loc.T("hud.fury") : "");
                _bossFill.Color = boss.InFury ? new Color(0.6f, 0.1f, 0.8f) : new Color(0.9f, 0.5f, 0.1f);
                _bossFill.Size = new Vector2(800f * Mathf.Clamp(b.Health / b.MaxHealth, 0f, 1f), 20f);
            }

            if (_toastsDirty)
            {
                _toastsDirty = false;
                Ui.Clear(_toastBox);
                foreach (string t in _toasts)
                {
                    Label l = Ui.Label(_toastBox, t, UiTheme.BodySize, Colors.White, HorizontalAlignment.Center);
                    l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
                    l.AddThemeConstantOverride("shadow_offset_y", 2);
                    l.MouseFilter = Control.MouseFilterEnum.Ignore;
                }
            }
            _toastBox.Position = new Vector2(screen.X * 0.2f, screen.Y * 0.34f);
            _toastBox.Size = new Vector2(screen.X * 0.6f, 0f);

            bool prompt = PromptVisible && !c.IsDead;
            Place(_prompt, screen, 0f, prompt && !touch ? "[F] " + _promptText : "", 1f);
            _help.Position = new Vector2(24f, screen.Y - 64f);
            _help.Text = !c.IsDead && !touch ? Loc.T("hud.help_pc") : "";
            Place(_dead, screen, 0f, c.IsDead ? Loc.T("hud.dead") : "", 1f);

            _touch.Reader = Reader;
            _touch.Player = Player;
            _touch.Prompt = prompt && touch ? _promptText : null;
            _touch.Visible = touch;
            if (touch) _touch.QueueRedraw();
        }

        static string PowersLine(PowerState pw, CharacterProfile p)
        {
            string g = p.Evolution.SupremeUnlocked ? (pw.SupremeCooldown > 0f ? Mathf.CeilToInt(pw.SupremeCooldown) + "s" : "✓") : "—";
            string t = p.Evolution.SupremeUnlocked ? (pw.ArmCooldown > 0f ? Mathf.CeilToInt(pw.ArmCooldown) + "s" : "✓") : "—";
            string h = p.Evolution.SuperEvolutionUnlocked ? (pw.FormActive ? Mathf.CeilToInt(pw.FormLeft) + "s ★" : pw.FormCooldown > 0f ? Mathf.CeilToInt(pw.FormCooldown) + "s" : "✓") : "—";
            return "G " + g + "   T " + t + "   H " + h + (pw.Flying ? "   Y ▲" : "");
        }

        static string RegionText(PlayerState s)
        {
            Dungeon dg = Dungeon.Current;
            if (dg != null)
                return Loc.T("dungeon." + dg.Def.Id + ".name") + "\n" + Loc.T("rank." + dg.Def.Rank) + "\n"
                    + Loc.T(PvpRules.Allowed(null, true, dg.Run.PvpEnabled) ? "world.pvp_zone" : "world.safe_zone");
            RegionDefinition r = s.Exploration.CurrentRegion;
            if (r == null) return "";
            return Loc.T("region." + r.Id + ".name") + "\n" + Loc.T("kingdom." + r.Kingdom + ".name") + " · "
                + Loc.F("world.recommended", r.MinLevel, r.MaxLevel) + "\n" + Loc.T(PvpRules.Allowed(r, false, false) ? "world.pvp_zone" : "world.safe_zone");
        }

        static void Place(Label l, Vector2 screen, float yOffset, string text, float alpha)
        {
            l.Text = text;
            l.Visible = text.Length > 0;
            l.Modulate = new Color(1f, 1f, 1f, alpha);
            l.Position = new Vector2(0f, screen.Y * (float)l.GetMeta("y") + yOffset);
            l.Size = new Vector2(screen.X, 0f);
        }
    }

    /// <summary>Botões de toque e joystick, desenhados (a entrada lê os mesmos retângulos de TouchLayout).</summary>
    public partial class TouchOverlay : Control
    {
        public InputState Reader;
        public PlayerBody Player;
        public string Prompt;

        public TouchOverlay() { MouseFilter = MouseFilterEnum.Ignore; }

        public override void _Draw()
        {
            if (Reader == null) return;
            Font f = GetThemeDefaultFont();
            Btn(f, TouchLayout.Attack, Loc.T("touch.attack"), new Color(0.9f, 0.3f, 0.2f, 0.55f), true);
            Btn(f, TouchLayout.Dodge, Loc.T("touch.dodge"), new Color(0.3f, 0.7f, 0.9f, 0.55f), true);
            Btn(f, TouchLayout.Block, Loc.T("touch.block"), new Color(0.8f, 0.8f, 0.3f, 0.55f), true);
            Btn(f, TouchLayout.Run, Loc.T("touch.run"), Reader.RunToggled ? new Color(0.56f, 0.84f, 0.72f, 0.85f) : new Color(0.3f, 0.5f, 0.45f, 0.55f), true);
            if (Player != null && Player.State != null && Player.State.Profile.Evolution.SupremeUnlocked)
            {
                Btn(f, TouchLayout.Supreme, "G", new Color(0.95f, 0.75f, 0.35f, Player.Powers.SupremeCooldown > 0f ? 0.3f : 0.7f), true);
                Btn(f, TouchLayout.Arm, "T", new Color(0.95f, 0.55f, 0.35f, Player.Powers.ArmCooldown > 0f ? 0.3f : 0.7f), true);
            }
            if (Player != null && Player.State != null && Player.State.Profile.Evolution.SuperEvolutionUnlocked)
            {
                Btn(f, TouchLayout.Form, "H", new Color(0.85f, 0.5f, 0.95f, 0.6f), true);
                if (RacePowers.For(Player.State.Profile.Race).FormFlight) Btn(f, TouchLayout.Fly, "Y", new Color(0.5f, 0.75f, 0.95f, 0.6f), true);
            }
            Btn(f, TouchLayout.Menu, Loc.T("touch.menu"), new Color(0.15f, 0.18f, 0.24f, 0.8f), false);
            Btn(f, TouchLayout.Map, Loc.T("touch.map"), new Color(0.15f, 0.18f, 0.24f, 0.8f), false);
            if (Prompt != null) Btn(f, TouchLayout.Interact, Prompt, new Color(0.9f, 0.55f, 0.3f, 0.85f), false);

            if (Reader.JoystickActive)
            {
                float r = Reader.JoystickRadiusPixels;
                Vector2 o = Reader.JoystickOrigin;
                Vector2 k = o + (Reader.JoystickCurrent - o).LimitLength(r);
                DrawCircle(o, r, new Color(1f, 1f, 1f, 0.18f));
                DrawCircle(k, r * 0.32f, new Color(1f, 1f, 1f, 0.6f));
            }
        }

        void Btn(Font f, Rect2 r, string text, Color color, bool round)
        {
            if (round) DrawCircle(r.GetCenter(), r.Size.X * 0.5f, color);
            else DrawRect(r, color);
            int size = Mathf.Max(12, (int)(r.Size.Y * 0.3f));
            DrawString(f, new Vector2(r.Position.X, r.GetCenter().Y + size * 0.35f), text, HorizontalAlignment.Center, r.Size.X, size, Colors.White);
        }
    }
}
