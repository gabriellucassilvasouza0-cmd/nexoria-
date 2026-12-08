using System.Collections.Generic;
using System.Text;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Game;
using Nexoria.GodotApp.World;

namespace Nexoria.GodotApp.Ui
{
    /// <summary>
    /// Mapa (seção 5): regiões e vilas com nível recomendado, masmorras descobertas, área secreta descoberta,
    /// Boss de campo vivo, área de missões e a posição do jogador. Desenhado à mão, mantém a proporção em qualquer tela.
    /// </summary>
    public sealed class MapPanel : MenuPanel
    {
        MapView _view;
        RichTextLabel _info;

        protected override void Build()
        {
            HBoxContainer row = Ui.HBox(Root, UiTheme.Space3);
            _view = Ui.Add(row, new MapView());
            _view.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _view.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            _view.Map = Map;
            _view.Player = Player;
            ScrollContainer side = Ui.Scroll(row);
            side.CustomMinimumSize = new Vector2(440f, 0f);
            side.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            PanelContainer card = Ui.Card(side, UiTheme.SurfaceRaised);
            card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _info = Ui.Rich(card, "", UiTheme.BodySize);
        }

        public override void Refresh()
        {
            ExplorationState ex = S.Exploration;
            StringBuilder sb = new StringBuilder();
            Dungeon dg = Dungeon.Current;
            RegionDefinition r = ex.CurrentRegion;
            if (dg != null) sb.AppendLine(Ui.Escape(Loc.F("map.in_dungeon", Loc.T("dungeon." + dg.Def.Id + ".name"))));
            else if (r != null)
            {
                sb.AppendLine(Ui.Bold(Loc.T("region." + r.Id + ".name")));
                sb.AppendLine(Ui.Colored(Loc.T("kingdom." + r.Kingdom + ".name") + " · " + Loc.F("world.recommended", r.MinLevel, r.MaxLevel), UiTheme.TextSecondary));
                sb.AppendLine(Ui.Escape(Loc.T(PvpRules.Allowed(r, false, false) ? "world.pvp_zone" : "world.safe_zone")));
            }
            sb.AppendLine();
            sb.AppendLine(Ui.Bold(Loc.T("map.dungeons_found")));
            int found = 0;
            foreach (DungeonDefinition d in Map.Dungeons)
            {
                if (!ex.IsDiscovered(d.Id)) continue;
                found++;
                sb.AppendLine(Ui.Escape(Loc.T("dungeon." + d.Id + ".name")) + " · " + Ui.Colored(Loc.T("rank." + d.Rank), UiTheme.Accent) + " · " + Ui.Escape(Loc.F("ui.level_short", d.EnemyLevel)));
            }
            if (found == 0) sb.AppendLine(Ui.Colored(Loc.T("map.none_found"), UiTheme.TextSecondary));
            sb.AppendLine();
            sb.Append(Ui.Colored(Loc.T("map.legend"), UiTheme.TextSecondary));
            _info.Text = sb.ToString();
            _view.QueueRedraw();
        }

        public override void Tick() { _view.QueueRedraw(); }   // marcador do jogador e Bosses vivos
    }

    public partial class MapView : Control
    {
        public WorldMap Map;
        public PlayerBody Player;
        public static readonly List<BossBody> FieldBosses = new List<BossBody>();

        float _minX, _maxX, _minZ, _maxZ;
        Rect2 _area;

        public MapView() { ClipContents = true; }

        /// <summary>Mundo → tela. Norte (z maior) fica em cima.</summary>
        Vector2 P(float x, float z)
        {
            return new Vector2(_area.Position.X + (x - _minX) / (_maxX - _minX) * _area.Size.X,
                               _area.Position.Y + (1f - (z - _minZ) / (_maxZ - _minZ)) * _area.Size.Y);
        }

        public override void _Draw()
        {
            if (Map == null || Player == null) return;
            _minX = float.MaxValue; _maxX = float.MinValue; _minZ = float.MaxValue; _maxZ = float.MinValue;
            foreach (KingdomDefinition k in Map.Kingdoms)
            {
                _minX = Mathf.Min(_minX, k.Bounds.MinX); _maxX = Mathf.Max(_maxX, k.Bounds.MaxX);
                _minZ = Mathf.Min(_minZ, k.Bounds.MinZ); _maxZ = Mathf.Max(_maxZ, k.Bounds.MaxZ);
            }
            float aspect = (_maxX - _minX) / (_maxZ - _minZ);
            Vector2 size = Size;
            Vector2 fit = size.X / size.Y > aspect ? new Vector2(size.Y * aspect, size.Y) : new Vector2(size.X, size.X / aspect);
            _area = new Rect2((size - fit) / 2f, fit);
            DrawRect(_area, new Color(0.03f, 0.08f, 0.06f));

            ExplorationState ex = Player.State.Exploration;
            Font font = GetThemeDefaultFont();
            bool secret = false;
            foreach (RegionDefinition r in Map.Regions) if (r.Kind == RegionKind.Secret && ex.IsDiscovered(r.Id)) secret = true;

            foreach (RegionDefinition r in Map.Regions)
            {
                if (r.Kind == RegionKind.Secret && !secret) continue;
                string hex;
                WorldBuilder.RegionColors.TryGetValue(r.Id, out hex);
                Vector2 a = P(r.Bounds.MinX, r.Bounds.MaxZ), b = P(r.Bounds.MaxX, r.Bounds.MinZ);
                DrawRect(new Rect2(a, b - a), Prims.Hex(hex ?? "#557755"));
            }
            Vector2 r0 = P(0f, _maxZ), r1 = P(0f, _minZ);
            DrawLine(r0, r1, Prims.Hex("#d9c08f"), 3f);

            foreach (RegionDefinition r in Map.Regions)
            {
                if (r.Kind == RegionKind.Secret && !secret) continue;
                float cz = r.Id == "fields_valtena" ? -70f : r.Id == "lunaris_woods" ? 380f : r.Bounds.CenterZ;
                Vector2 c = P(r.Bounds.CenterX, cz);
                Label(font, c + new Vector2(0f, -6f), Loc.T("region." + r.Id + ".name"), 15, Colors.White);
                Label(font, c + new Vector2(0f, 12f), Loc.F("ui.level_short", r.MinLevel + "–" + r.MaxLevel), 13, new Color(1f, 1f, 1f, 0.8f));
            }
            for (int i = 0; i < Map.Kingdoms.Count; i++)
            {
                KingdomDefinition k = Map.Kingdoms[i];
                bool north = i > 0;
                Vector2 at = P(k.Bounds.MinX, north ? k.Bounds.MinZ : k.Bounds.MaxZ) + new Vector2(8f, north ? -8f : 20f);
                DrawString(font, at, Loc.T("kingdom." + k.Id + ".name"), HorizontalAlignment.Left, -1f, 18, new Color(1f, 0.89f, 0.69f));
            }

            DrawCircle(P(Map.MissionAreaX, Map.MissionAreaZ), 8f, new Color(0.94f, 0.78f, 0.37f, 0.9f));
            foreach (DungeonDefinition d in Map.Dungeons)
            {
                if (!ex.IsDiscovered(d.Id)) continue;
                Vector2 c = P(d.EntranceX, d.EntranceZ);
                DrawRect(new Rect2(c - new Vector2(12f, 12f), new Vector2(24f, 24f)), UiTheme.Accent);
                Label(font, c + new Vector2(0f, 6f), d.Rank.ToString(), 16, UiTheme.OnAccent);
            }
            foreach (BossBody b in FieldBosses)
            {
                if (!IsInstanceValid(b) || b.IsDefeated) continue;
                Diamond(P(b.GlobalPosition.X, b.GlobalPosition.Z), 10f, UiTheme.Danger);
            }
            Vector3 p = Dungeon.Current != null ? Dungeon.Current.EntrancePosition : Player.GlobalPosition;
            Diamond(P(p.X, p.Z), 9f, Colors.White);
        }

        void Label(Font f, Vector2 center, string text, int size, Color color)
        {
            DrawString(f, new Vector2(center.X - 130f, center.Y), text, HorizontalAlignment.Center, 260f, size, color);
        }

        void Diamond(Vector2 c, float r, Color color)
        {
            DrawColoredPolygon(new[] { c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0) }, color);
        }
    }
}
