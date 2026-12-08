using System.Collections.Generic;
using Godot;
using Nexoria.Core;

using Nexoria.GodotApp.Ui;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Mostra o nome do reino/região ao entrar (seção 5) e marca descobertas no mapa
    /// (masmorras perto da entrada, áreas secretas ao pisar). Regras em ExplorationState (Core).
    /// </summary>
    public partial class RegionTracker : Node
    {
        public PlayerBody Player;
        public WorldMap Map;

        readonly List<DungeonDefinition> _found = new List<DungeonDefinition>();
        float _timer;

        public override void _Process(double delta)
        {
            if (Player == null || Player.State == null || Map == null || Dungeon.Current != null) return;
            if (Player.Reader != null && Player.Reader.Blocked) return;   // espera fechar apresentação/menus
            _timer -= (float)delta;
            if (_timer > 0f) return;
            _timer = 0.2f;

            _found.Clear();
            Vector3 p = Player.GlobalPosition;
            RegionChange c = Player.State.Exploration.Update(Map, p.X, p.Z, _found);
            foreach (DungeonDefinition d in _found)
                Hud.Toast(Loc.F("world.dungeon_found", Loc.T("dungeon." + d.Id + ".name"), Loc.T("rank." + d.Rank)));
            if (c == null) return;

            RegionDefinition r = c.Region;
            string sub = Loc.F("world.recommended", r.MinLevel, r.MaxLevel) + "  ·  " + Loc.T(PvpRules.Allowed(r, false, false) ? "world.pvp_zone" : "world.safe_zone");
            Hud.Banner(c.KingdomChanged ? Loc.T("kingdom." + c.Kingdom.Id + ".name") : "", Loc.T("region." + r.Id + ".name"), sub);
            if (r.Kind == RegionKind.Secret && c.FirstVisit) Hud.Toast(Loc.T("world.secret_found"));
        }
    }
}
