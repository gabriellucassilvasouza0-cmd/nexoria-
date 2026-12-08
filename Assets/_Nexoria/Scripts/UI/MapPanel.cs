using System.Collections.Generic;
using System.Text;
using Nexoria.Core;
using Nexoria.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Nexoria.UI
{
    /// <summary>
    /// Mapa (seção 5): nomes das regiões e vilas, nível recomendado, masmorras descobertas,
    /// áreas secretas descobertas, Boss de campo vivo, área de missões e a posição do jogador.
    /// Tudo posicionado por âncoras normalizadas, então o mapa se ajusta a qualquer tela.
    /// </summary>
    public sealed class MapPanel : MenuPanel
    {
        static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            { "village_valtena", "#cdb791" }, { "fields_valtena", "#93b15c" }, { "ashen_woods", "#617361" },
            { "old_quarry", "#a0968a" }, { "hidden_grotto", "#55516a" }, { "lunaris_border", "#4f9187" },
            { "village_lunaris", "#bcd9d2" }, { "lunaris_woods", "#3f717a" }
        };

        float _minX, _maxX, _minZ, _maxZ;
        RectTransform _area;
        RectTransform _player;
        Text _info;
        readonly List<GameObject> _secret = new List<GameObject>();
        readonly Dictionary<string, GameObject> _dungeons = new Dictionary<string, GameObject>();
        readonly List<KeyValuePair<BossController, GameObject>> _bosses = new List<KeyValuePair<BossController, GameObject>>();

        Vector2 Norm(float x, float z) { return new Vector2((x - _minX) / (_maxX - _minX), (z - _minZ) / (_maxZ - _minZ)); }

        RectTransform AtPoint(RectTransform rt, float x, float z, Vector2 size)
        {
            Vector2 n = Norm(x, z);
            rt.anchorMin = n; rt.anchorMax = n; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
            return rt;
        }

        protected override void Build()
        {
            _minX = float.MaxValue; _maxX = float.MinValue; _minZ = float.MaxValue; _maxZ = float.MinValue;
            foreach (KingdomDefinition k in Map.Kingdoms)
            {
                _minX = Mathf.Min(_minX, k.Bounds.MinX); _maxX = Mathf.Max(_maxX, k.Bounds.MaxX);
                _minZ = Mathf.Min(_minZ, k.Bounds.MinZ); _maxZ = Mathf.Max(_maxZ, k.Bounds.MaxZ);
            }

            HorizontalLayoutGroup row = Ui.HStack(Root, UiTheme.Space3, 0);
            row.childForceExpandHeight = true;

            RectTransform holder = Ui.Rect("Holder", Root);
            Ui.Size(holder, -1f, -1f, 1f);
            Image bg = Ui.Panel(holder, "Mapa", new Color(0.03f, 0.08f, 0.06f, 1f));
            _area = bg.rectTransform;
            Ui.Stretch(_area, 0f, 0f, 0f, 0f);
            AspectRatioFitter fit = _area.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (_maxX - _minX) / (_maxZ - _minZ);

            foreach (RegionDefinition r in Map.Regions)
            {
                string hex;
                Colors.TryGetValue(r.Id, out hex);
                Image img = Ui.Panel(_area, r.Id, Prims.Hex(hex ?? "#557755"));
                RectTransform rt = img.rectTransform;
                rt.anchorMin = Norm(r.Bounds.MinX, r.Bounds.MinZ);
                rt.anchorMax = Norm(r.Bounds.MaxX, r.Bounds.MaxZ);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                if (r.Kind == RegionKind.Secret) _secret.Add(img.gameObject);
            }
            Image road = Ui.Panel(_area, "Estrada", Prims.Hex("#d9c08f"));
            road.rectTransform.anchorMin = new Vector2(Norm(0f, 0f).x, 0f);
            road.rectTransform.anchorMax = new Vector2(Norm(0f, 0f).x, 1f);
            road.rectTransform.sizeDelta = new Vector2(3f, 0f);

            foreach (RegionDefinition r in Map.Regions)
            {
                float cz = r.Id == "fields_valtena" ? -70f : r.Id == "lunaris_woods" ? 380f : r.Bounds.CenterZ;
                Text t = Ui.Label(_area, "<b>" + Loc.T("region." + r.Id + ".name") + "</b>\n" + Loc.F("ui.level_short", r.MinLevel + "–" + r.MaxLevel),
                    UiTheme.SmallSize, Color.white, TextAnchor.MiddleCenter);
                AtPoint(t.rectTransform, r.Bounds.CenterX, cz, new Vector2(260f, 60f));
                if (r.Kind == RegionKind.Secret) _secret.Add(t.gameObject);
            }
            for (int i = 0; i < Map.Kingdoms.Count; i++)
            {
                KingdomDefinition k = Map.Kingdoms[i];
                bool north = i > 0;
                Text t = Ui.Label(_area, "<b>" + Loc.T("kingdom." + k.Id + ".name") + "</b>", UiTheme.BodySize, new Color(1f, 0.89f, 0.69f), TextAnchor.MiddleLeft);
                AtPoint(t.rectTransform, k.Bounds.MinX, north ? k.Bounds.MinZ : k.Bounds.MaxZ, new Vector2(300f, 36f));
                t.rectTransform.pivot = new Vector2(0f, north ? 0f : 1f);
                t.rectTransform.anchoredPosition = new Vector2(8f, north ? 4f : -4f);
            }

            Image mission = Ui.Panel(_area, "Missões", new Color(0.94f, 0.78f, 0.37f, 0.9f));
            AtPoint(mission.rectTransform, Map.MissionAreaX, Map.MissionAreaZ, new Vector2(18f, 18f));

            foreach (DungeonDefinition d in Map.Dungeons)
            {
                Image mark = Ui.Panel(_area, d.Id, UiTheme.Accent);
                AtPoint(mark.rectTransform, d.EntranceX, d.EntranceZ, new Vector2(30f, 30f));
                Text letter = Ui.Label(mark.transform, d.Rank.ToString(), UiTheme.SmallSize, new Color(0.1f, 0.05f, 0.02f), TextAnchor.MiddleCenter);
                letter.fontStyle = FontStyle.Bold;
                Ui.Stretch(letter.rectTransform, 0f, 0f, 0f, 0f);
                _dungeons[d.Id] = mark.gameObject;
            }

            foreach (BossController b in Object.FindObjectsByType<BossController>(FindObjectsSortMode.None))
            {
                if (b.ManagedRespawn) continue;   // Bosses de masmorra não aparecem no mapa aberto
                Image m = Ui.Panel(_area, b.NameKey, UiTheme.Danger);
                AtPoint(m.rectTransform, b.transform.position.x, b.transform.position.z, new Vector2(20f, 20f));
                m.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _bosses.Add(new KeyValuePair<BossController, GameObject>(b, m.gameObject));
            }

            Image player = Ui.Panel(_area, "Você", Color.white);
            _player = AtPoint(player.rectTransform, 0f, 0f, new Vector2(18f, 18f));
            _player.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image side = Ui.Panel(Root, "Info", UiTheme.SurfaceRaised);
            Ui.Size(side, 520f, -1f, 0f);
            Ui.VStack(side.rectTransform, UiTheme.Space1, 24).childForceExpandHeight = false;
            _info = Ui.Label(side.transform, "", UiTheme.BodySize, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_info, -1f, 640f, -1f);
        }

        public override void Refresh()
        {
            ExplorationState ex = S.Exploration;
            foreach (GameObject g in _secret) g.SetActive(SecretFound());
            foreach (KeyValuePair<string, GameObject> kv in _dungeons) kv.Value.SetActive(ex.IsDiscovered(kv.Key));

            StringBuilder sb = new StringBuilder();
            DungeonController dg = DungeonController.Current;
            RegionDefinition r = ex.CurrentRegion;
            if (dg != null) sb.AppendLine(Loc.F("map.in_dungeon", Loc.T("dungeon." + dg.Def.Id + ".name")));
            else if (r != null)
            {
                sb.AppendLine("<b>" + Loc.T("region." + r.Id + ".name") + "</b>");
                sb.AppendLine(Ui.Colored(Loc.T("kingdom." + r.Kingdom + ".name") + " · " + Loc.F("world.recommended", r.MinLevel, r.MaxLevel), UiTheme.TextSecondary));
                sb.AppendLine(Loc.T(PvpRules.Allowed(r, false, false) ? "world.pvp_zone" : "world.safe_zone"));
            }
            sb.AppendLine();
            sb.AppendLine("<b>" + Loc.T("map.dungeons_found") + "</b>");
            int found = 0;
            foreach (DungeonDefinition d in Map.Dungeons)
            {
                if (!ex.IsDiscovered(d.Id)) continue;
                found++;
                sb.AppendLine(Loc.T("dungeon." + d.Id + ".name") + " · " + Ui.Colored(Loc.T("rank." + d.Rank), UiTheme.Accent) + " · " + Loc.F("ui.level_short", d.EnemyLevel));
            }
            if (found == 0) sb.AppendLine(Ui.Colored(Loc.T("map.none_found"), UiTheme.TextSecondary));
            sb.AppendLine();
            sb.Append(Ui.Colored(Loc.T("map.legend"), UiTheme.TextSecondary));
            _info.text = sb.ToString();
        }

        bool SecretFound()
        {
            foreach (RegionDefinition r in Map.Regions) if (r.Kind == RegionKind.Secret && S.Exploration.IsDiscovered(r.Id)) return true;
            return false;
        }

        public override void Tick()
        {
            DungeonController dg = DungeonController.Current;
            Vector3 p = dg != null ? dg.EntrancePosition : Player.transform.position;
            Vector2 n = Norm(p.x, p.z);
            _player.anchorMin = n; _player.anchorMax = n;
            foreach (KeyValuePair<BossController, GameObject> kv in _bosses)
                if (kv.Key != null) kv.Value.SetActive(!kv.Key.IsDefeated);
        }
    }
}
