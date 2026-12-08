using System.Collections.Generic;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Mostra o nome do reino/região ao entrar (seção 5) e marca descobertas no mapa
    /// (masmorras perto da entrada, áreas secretas ao pisar nelas). Regras em ExplorationState (Core).
    /// </summary>
    public sealed class RegionTracker : MonoBehaviour
    {
        public PlayerController Player;
        public WorldMap Map;

        readonly List<DungeonDefinition> _found = new List<DungeonDefinition>();
        float _timer;

        void Update()
        {
            if (Player == null || Player.State == null || Map == null || DungeonController.Current != null) return;
            if (Player.Reader != null && Player.Reader.Blocked) return;   // espera fechar a apresentação/menus para mostrar a mensagem
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.2f;

            _found.Clear();
            Vector3 p = Player.transform.position;
            RegionChange c = Player.State.Exploration.Update(Map, p.x, p.z, _found);
            for (int i = 0; i < _found.Count; i++)
                HudController.Toast(Loc.F("world.dungeon_found", Loc.T("dungeon." + _found[i].Id + ".name"), Loc.T("rank." + _found[i].Rank)));
            if (c == null) return;

            RegionDefinition r = c.Region;
            string sub = Loc.F("world.recommended", r.MinLevel, r.MaxLevel) + "  ·  "
                + Loc.T(PvpRules.Allowed(r, false, false) ? "world.pvp_zone" : "world.safe_zone");
            HudController.Banner(c.KingdomChanged ? Loc.T("kingdom." + c.Kingdom.Id + ".name") : "", Loc.T("region." + r.Id + ".name"), sub);
            if (r.Kind == RegionKind.Secret && c.FirstVisit) HudController.Toast(Loc.T("world.secret_found"));
        }
    }
}
