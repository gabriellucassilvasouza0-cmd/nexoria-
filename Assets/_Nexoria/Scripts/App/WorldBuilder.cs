using System.Collections.Generic;
using Nexoria.Core;
using Nexoria.Gameplay;
using UnityEngine;

namespace Nexoria.App
{
    /// <summary>
    /// Monta o mundo contínuo do WorldMap (Core) com primitivas: chão de cada região, estrada, arco da fronteira
    /// entre reinos (sem portal), vilas, árvores, pedreira, gruta secreta, área de missões e entradas de masmorra.
    /// É um cenário provisório para testar a jogabilidade; a arte final substitui estas peças.
    /// </summary>
    public static class WorldBuilder
    {
        public static readonly Dictionary<string, string> RegionColors = new Dictionary<string, string>
        {
            { "village_valtena", "#cdb791" }, { "fields_valtena", "#93b15c" }, { "ashen_woods", "#617361" },
            { "old_quarry", "#a0968a" }, { "hidden_grotto", "#55516a" }, { "lunaris_border", "#4f9187" },
            { "village_lunaris", "#bcd9d2" }, { "lunaris_woods", "#3f717a" }
        };

        static WorldMap _map;
        static SeededRandomSource _rng;
        static float Rand() { return _rng.NextInt(100000) / 100000f; }

        public static Vector3 Center(WorldRect r) { return new Vector3(r.CenterX, 0f, r.CenterZ); }

        public static Transform Build(WorldMap map)
        {
            _map = map;
            _rng = new SeededRandomSource(20261204);   // mesmo cenário em toda partida
            Transform root = new GameObject("Mundo").transform;

            Prims.Box("Fora do mapa", root, new Vector3(0f, -0.6f, 120f), new Vector3(2000f, 1f, 2000f), Prims.Hex("#24342c"), true);
            foreach (RegionDefinition r in map.Regions)
            {
                string hex;
                RegionColors.TryGetValue(r.Id, out hex);
                float y = r.Kind == RegionKind.Wild ? -0.5f : -0.48f;
                Prims.Box(r.Id, root, new Vector3(r.Bounds.CenterX, y, r.Bounds.CenterZ), new Vector3(r.Bounds.Width, 1f, r.Bounds.Depth),
                    Prims.Hex(hex ?? "#7a8a70"), true);
            }
            BuildWorldEdges(root);
            BuildRoads(root);
            BuildBorderArch(root);
            BuildVillage(root, map.Region("village_valtena"), false);
            BuildVillage(root, map.Region("village_lunaris"), true);
            Forest(root, new[] { "ashen_woods" }, 90, Prims.Hex("#4a3d33"), Prims.Hex("#4f5f4c"), true);
            Forest(root, new[] { "fields_valtena" }, 25, Prims.Hex("#5a4632"), Prims.Hex("#6f9a45"), false);
            Forest(root, new[] { "lunaris_border", "lunaris_woods" }, 110, Prims.Hex("#e6eeea"), Prims.Hex("#5fb3a6"), true);
            Quarry(root);
            Grotto(root);

            GameObject ring = Prims.Make(PrimitiveType.Cylinder, "Área de missões", root, new Vector3(map.MissionAreaX, 0.01f, map.MissionAreaZ),
                new Vector3(map.MissionAreaRadius * 2f, 0.01f, map.MissionAreaRadius * 2f), Prims.Hex("#f0c75e"), false);
            ring.isStatic = true;

            // Junta as malhas com o mesmo material (bem menos chamadas de desenho).
            StaticBatchingUtility.Combine(root.gameObject);
            return root;
        }

        /// <summary>Paredes invisíveis nas bordas do mundo.</summary>
        static void BuildWorldEdges(Transform root)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (KingdomDefinition k in _map.Kingdoms)
            {
                minX = Mathf.Min(minX, k.Bounds.MinX); maxX = Mathf.Max(maxX, k.Bounds.MaxX);
                minZ = Mathf.Min(minZ, k.Bounds.MinZ); maxZ = Mathf.Max(maxZ, k.Bounds.MaxZ);
            }
            float w = maxX - minX, d = maxZ - minZ, cx = (minX + maxX) / 2f, cz = (minZ + maxZ) / 2f;
            Vector3[] pos = { new Vector3(minX - 0.5f, 5f, cz), new Vector3(maxX + 0.5f, 5f, cz), new Vector3(cx, 5f, minZ - 0.5f), new Vector3(cx, 5f, maxZ + 0.5f) };
            Vector3[] size = { new Vector3(1f, 10f, d), new Vector3(1f, 10f, d), new Vector3(w, 10f, 1f), new Vector3(w, 10f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                GameObject wall = Prims.Box("Limite do mundo", root, pos[i], size[i], Color.black, true);
                wall.GetComponent<Renderer>().enabled = false;
            }
        }

        static void Road(Transform root, Vector3 a, Vector3 b, float width, Color color)
        {
            Vector3 d = b - a;
            GameObject r = Prims.Box("Estrada", root, (a + b) / 2f + new Vector3(0f, 0.01f, 0f), new Vector3(width, 0.02f, d.magnitude), color, false);
            r.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z).normalized, Vector3.up);
        }

        static void BuildRoads(Transform root)
        {
            Color main = Prims.Hex("#bba277"), side = Prims.Hex("#a89068");
            KingdomDefinition north = _map.Kingdoms[_map.Kingdoms.Count - 1], south = _map.Kingdoms[0];
            Road(root, new Vector3(0f, 0f, south.Bounds.MinZ + 10f), new Vector3(0f, 0f, north.Bounds.MaxZ - 10f), 5f, main);
            foreach (DungeonDefinition d in _map.Dungeons)
                Road(root, Center(_map.Region(d.VillageId).Bounds), new Vector3(d.EntranceX, 0f, d.EntranceZ), 3f, side);
            Road(root, Center(_map.Region("village_valtena").Bounds), new Vector3(_map.MissionAreaX, 0f, _map.MissionAreaZ), 3f, side);
        }

        /// <summary>Fronteira entre Reino Humano e Elficardia: um arco sobre a estrada. Passa-se a pé, sem portal.</summary>
        static void BuildBorderArch(Transform root)
        {
            float z = _map.Kingdom(KingdomId.Elficardia).Bounds.MinZ;
            Color stone = Prims.Hex("#8d8a82");
            Prims.Box("Arco da fronteira", root, new Vector3(-5f, 4.5f, z), new Vector3(1.6f, 9f, 1.6f), stone, true);
            Prims.Box("Arco da fronteira", root, new Vector3(5f, 4.5f, z), new Vector3(1.6f, 9f, 1.6f), stone, true);
            Prims.Box("Arco da fronteira", root, new Vector3(0f, 9.4f, z), new Vector3(12f, 1.4f, 2f), stone, false);
            for (float x = -150f; x <= 150f; x += 15f)
                if (Mathf.Abs(x) > 10f) Prims.Box("Marco", root, new Vector3(x, 1.1f, z), new Vector3(1f, 2.2f, 1f), Prims.Hex("#7c8a86"), true);
        }

        static void BuildVillage(Transform root, RegionDefinition village, bool elf)
        {
            Vector3 c = Center(village.Bounds);
            Transform g = new GameObject(village.Id).transform;
            g.SetParent(root, false);
            g.localPosition = c;
            if (!elf)
            {
                Prims.Make(PrimitiveType.Cylinder, "Fonte", g, new Vector3(0f, 0.45f, 0f), new Vector3(5.6f, 0.45f, 5.6f), Prims.Hex("#9a948a"), true);
                Prims.Make(PrimitiveType.Cylinder, "Água", g, new Vector3(0f, 0.92f, 0f), new Vector3(4.6f, 0.03f, 4.6f), Prims.Hex("#5aa9d6"), false);
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f + Mathf.PI / 8f;   // casas fora das estradas
                    Vector3 p = new Vector3(Mathf.Cos(a) * 15f, 0f, Mathf.Sin(a) * 15f);
                    Quaternion face = Quaternion.LookRotation(-p.normalized, Vector3.up);
                    GameObject walls = Prims.Box("Casa", g, p + new Vector3(0f, 1.6f, 0f), new Vector3(5f, 3.2f, 4f), Prims.Hex("#eadcc0"), true);
                    walls.transform.localRotation = face;
                    GameObject roof = Prims.Box("Telhado", g, p + new Vector3(0f, 3.6f, 0f), new Vector3(3.6f, 3.6f, 4.2f), Prims.Hex("#a9573f"), false);
                    roof.transform.localRotation = face * Quaternion.Euler(0f, 0f, 45f);
                }
            }
            else
            {
                Prims.Make(PrimitiveType.Cylinder, "Pedestal", g, new Vector3(0f, 1.5f, 0f), new Vector3(2.4f, 1.5f, 2.4f), Prims.Hex("#d8ece6"), true);
                Prims.Make(PrimitiveType.Sphere, "Orbe", g, new Vector3(0f, 3.6f, 0f), new Vector3(1.8f, 1.8f, 1.8f), Prims.Hex("#bff5ea"), false);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + Mathf.PI / 6f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * 14f, 0f, Mathf.Sin(a) * 14f);
                    Prims.Make(PrimitiveType.Cylinder, "Torre", g, p + new Vector3(0f, 3f, 0f), new Vector3(4.2f, 3f, 4.2f), Prims.Hex("#e8f1ee"), true);
                    Prims.Make(PrimitiveType.Capsule, "Cúpula", g, p + new Vector3(0f, 7f, 0f), new Vector3(4.6f, 2.4f, 4.6f), Prims.Hex("#3f8f8a"), false);
                }
            }
            // Marcos nos cantos: dentro da vila o PvP é desligado.
            WorldRect b = village.Bounds;
            float[,] corners = { { b.MinX, b.MinZ }, { b.MaxX, b.MinZ }, { b.MinX, b.MaxZ }, { b.MaxX, b.MaxZ } };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(corners[i, 0], 0f, corners[i, 1]);
                Prims.Box("Marco da vila", root, p + new Vector3(0f, 1.6f, 0f), new Vector3(0.4f, 3.2f, 0.4f), Prims.Hex("#6b5a48"), true);
                Prims.Box("Bandeira", root, p + new Vector3(0f, 2.7f, 0f), new Vector3(1.4f, 0.9f, 0.08f), elf ? Prims.Hex("#8fd6b8") : Prims.Hex("#3f8f6f"), false);
            }
        }

        /// <summary>Evita estradas, vilas, entradas, grupos de inimigos, área de missões e a fronteira.</summary>
        static bool Blocked(float x, float z)
        {
            if (Mathf.Abs(x) < 7f) return true;
            foreach (RegionDefinition r in _map.Regions)
                if (r.Kind != RegionKind.Wild && x > r.Bounds.MinX - 6f && x < r.Bounds.MaxX + 6f && z > r.Bounds.MinZ - 6f && z < r.Bounds.MaxZ + 6f) return true;
            foreach (DungeonDefinition d in _map.Dungeons) if (Sq(d.EntranceX - x) + Sq(d.EntranceZ - z) < 144f) return true;
            foreach (SpawnGroup s in _map.Spawns) if (Sq(s.CenterX - x) + Sq(s.CenterZ - z) < Sq(s.Radius * 0.7f)) return true;
            foreach (FieldBossDefinition f in _map.FieldBosses) if (Sq(f.X - x) + Sq(f.Z - z) < 300f) return true;
            if (Sq(_map.MissionAreaX - x) + Sq(_map.MissionAreaZ - z) < 150f) return true;
            return Mathf.Abs(z - _map.Kingdom(KingdomId.Elficardia).Bounds.MinZ) < 4f;
        }

        static float Sq(float v) { return v * v; }

        static void Forest(Transform root, string[] regionIds, int count, Color trunk, Color crown, bool pine)
        {
            List<RegionDefinition> rs = new List<RegionDefinition>();
            foreach (string id in regionIds) rs.Add(_map.Region(id));
            int placed = 0, guard = 0;
            while (placed < count && guard++ < count * 20)
            {
                RegionDefinition r = rs[_rng.NextInt(rs.Count)];
                float x = r.Bounds.MinX + Rand() * r.Bounds.Width, z = r.Bounds.MinZ + Rand() * r.Bounds.Depth;
                if (_map.RegionAt(x, z) != r || Blocked(x, z)) continue;
                float k = 0.8f + Rand() * 0.6f;
                Prims.Make(PrimitiveType.Cylinder, "Tronco", root, new Vector3(x, 1.2f * k, z), new Vector3(0.6f * k, 1.2f * k, 0.6f * k), trunk, true);
                if (pine) Prims.Make(PrimitiveType.Capsule, "Copa", root, new Vector3(x, 4f * k, z), new Vector3(2.6f * k, 2.6f * k, 2.6f * k), crown, false);
                else Prims.Make(PrimitiveType.Sphere, "Copa", root, new Vector3(x, 3.8f * k, z), new Vector3(3.6f * k, 3.2f * k, 3.6f * k), crown, false);
                placed++;
            }
        }

        static void Quarry(Transform root)
        {
            RegionDefinition q = _map.Region("old_quarry");
            int placed = 0, guard = 0;
            while (placed < 40 && guard++ < 1000)
            {
                float x = q.Bounds.MinX + Rand() * q.Bounds.Width, z = q.Bounds.MinZ + Rand() * q.Bounds.Depth;
                if (Blocked(x, z)) continue;
                float k = 0.8f + Rand() * 2.2f;
                Prims.Make(PrimitiveType.Sphere, "Pedra", root, new Vector3(x, k * 0.35f, z), new Vector3(k * 1.6f, k, k * 1.3f), Prims.Hex("#8a8278"), true);
                placed++;
            }
        }

        static void Grotto(Transform root)
        {
            RegionDefinition g = null;
            foreach (RegionDefinition r in _map.Regions) if (r.Kind == RegionKind.Secret) g = r;
            if (g == null) return;
            Vector3 c = Center(g.Bounds);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Prims.Make(PrimitiveType.Sphere, "Rocha", root, c + new Vector3(Mathf.Cos(a) * 13f, 1.2f, Mathf.Sin(a) * 13f), new Vector3(4f, 3f, 4f), Prims.Hex("#4b475a"), true);
            }
            Prims.Make(PrimitiveType.Cube, "Cristal", root, c + new Vector3(0f, 2.4f, 0f), new Vector3(1.6f, 2.6f, 1.6f), Prims.Hex("#7ff0ff"), false)
                .transform.rotation = Quaternion.Euler(0f, 45f, 45f);
        }

        /// <summary>Arco de pedra de uma masmorra, virado para a vila dela, com a placa do rank.</summary>
        public static Transform DungeonEntrance(DungeonDefinition d)
        {
            Transform g = new GameObject(Loc.T("dungeon." + d.Id + ".name") + " (entrada)").transform;
            g.position = new Vector3(d.EntranceX, 0f, d.EntranceZ);
            Vector3 toVillage = Center(_map.Region(d.VillageId).Bounds) - g.position;
            toVillage.y = 0f;
            if (toVillage.sqrMagnitude > 0.01f) g.rotation = Quaternion.LookRotation(toVillage.normalized, Vector3.up);
            Color stone = d.VillageId == "village_lunaris" ? Prims.Hex("#9fb7b2") : Prims.Hex("#6f6a63");
            Prims.Box("Pilar", g, new Vector3(-2.4f, 2.5f, 0f), new Vector3(1.3f, 5f, 1.3f), stone, true);
            Prims.Box("Pilar", g, new Vector3(2.4f, 2.5f, 0f), new Vector3(1.3f, 5f, 1.3f), stone, true);
            Prims.Box("Lintel", g, new Vector3(0f, 5.4f, 0f), new Vector3(6.2f, 1.1f, 1.6f), stone, false);
            Prims.Box("Passagem", g, new Vector3(0f, 2.4f, -0.2f), new Vector3(3.6f, 4.6f, 0.1f), Prims.Hex("#2a1638"), false);
            Prims.Box("Placa do rank", g, new Vector3(0f, 7f, 0f), new Vector3(1.2f, 1.2f, 0.2f), Prims.Hex("#ff8a5b"), false);
            return g;
        }
    }
}
