using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Visual;

namespace Nexoria.GodotApp.World
{
    /// <summary>
    /// Monta o mundo contínuo do WorldMap (Core): chão de cada região, estrada, arco da fronteira entre reinos (sem portal),
    /// vilas, florestas, pedreira, gruta secreta, área de missões e entradas de masmorra. Cenário provisório (formas simples):
    /// a arte final substitui estas peças. Coordenadas x/z idênticas às do servidor e da prévia web.
    /// </summary>
    public static class WorldBuilder
    {
        public static readonly Dictionary<string, string> RegionColors = new Dictionary<string, string>
        {
            { "village_valtena", "#b79f72" }, { "fields_valtena", "#93b15c" }, { "ashen_woods", "#617361" },
            { "old_quarry", "#a0968a" }, { "hidden_grotto", "#55516a" }, { "lunaris_border", "#4f9187" },
            { "village_lunaris", "#9fc4bd" }, { "lunaris_woods", "#3f717a" }
        };

        static WorldMap _map;
        static SeededRandomSource _rng;
        static float Rand() { return _rng.NextInt(100000) / 100000f; }
        static float Sq(float v) { return v * v; }

        public static Vector3 Center(WorldRect r) { return new Vector3(r.CenterX, 0f, r.CenterZ); }

        /// <summary>Ângulo para o eixo +Z apontar na direção (convenção do Core: yaw = atan2(x, z)).</summary>
        public static float YawTo(Vector3 dir) { return Mathf.Atan2(dir.X, dir.Z); }

        public static Node3D Build(Node3D world, WorldMap map)
        {
            _map = map;
            _rng = new SeededRandomSource(20261204);   // mesmo cenário em toda partida
            Node3D root = new Node3D { Name = "Mundo" };
            world.AddChild(root);

            Prims.Box("Fora do mapa", root, new Vector3(0f, -0.6f, 120f), new Vector3(2000f, 1f, 2000f), Prims.Hex("#3b5a46"), true).MaterialOverride = Toon.Ground(Prims.Hex("#3b5a46"), 0.4f);
            foreach (RegionDefinition r in map.Regions)
            {
                string hex;
                RegionColors.TryGetValue(r.Id, out hex);
                float y = r.Kind == RegionKind.Wild ? -0.5f : -0.48f;
                Color gc = Prims.Hex(hex ?? "#7a8a70");
                MeshInstance3D gm = Prims.Box(r.Id, root, new Vector3(r.Bounds.CenterX, y, r.Bounds.CenterZ), new Vector3(r.Bounds.Width, 1f, r.Bounds.Depth), gc, true);
                gm.MaterialOverride = Toon.Ground(gc, r.Kind == RegionKind.Wild ? 0.9f : 0.3f);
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
            Decor(root);
            Mountains(root);
            Clouds(root);

            Prims.Make(PrimShape.Cylinder, "Área de missões", root, new Vector3(map.MissionAreaX, 0.01f, map.MissionAreaZ),
                new Vector3(map.MissionAreaRadius * 2f, 0.01f, map.MissionAreaRadius * 2f), new Color(0.94f, 0.78f, 0.37f, 0.55f), false);

            Prims.FlushBatches(root);   // árvores e pedras: um MultiMesh por tipo e cor
            return root;
        }

        /// <summary>Paredes invisíveis nas bordas do mundo.</summary>
        static void BuildWorldEdges(Node3D root)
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
            for (int i = 0; i < 4; i++) Prims.Box("Limite do mundo", root, pos[i], size[i], Colors.Black, true).Visible = false;
        }

        static void Road(Node3D root, Vector3 a, Vector3 b, float width, Color color)
        {
            Vector3 d = b - a;
            Prims.Box("Estrada", root, (a + b) / 2f + new Vector3(0f, 0.01f, 0f), new Vector3(width, 0.02f, d.Length()), color, false,
                Prims.Yaw(YawTo(new Vector3(d.X, 0f, d.Z))));
        }

        static void BuildRoads(Node3D root)
        {
            Color main = Prims.Hex("#bba277"), side = Prims.Hex("#a89068");
            KingdomDefinition north = _map.Kingdoms[_map.Kingdoms.Count - 1], south = _map.Kingdoms[0];
            Road(root, new Vector3(0f, 0f, south.Bounds.MinZ + 10f), new Vector3(0f, 0f, north.Bounds.MaxZ - 10f), 5f, main);
            foreach (DungeonDefinition d in _map.Dungeons)
                Road(root, Center(_map.Region(d.VillageId).Bounds), new Vector3(d.EntranceX, 0f, d.EntranceZ), 3f, side);
            Road(root, Center(_map.Region("village_valtena").Bounds), new Vector3(_map.MissionAreaX, 0f, _map.MissionAreaZ), 3f, side);
        }

        /// <summary>Fronteira entre Reino Humano e Elficardia: um arco sobre a estrada. Passa-se a pé, sem portal.</summary>
        static void BuildBorderArch(Node3D root)
        {
            float z = _map.Kingdom(KingdomId.Elficardia).Bounds.MinZ;
            Color stone = Prims.Hex("#8d8a82");
            Prims.Box("Arco da fronteira", root, new Vector3(-5f, 4.5f, z), new Vector3(1.6f, 9f, 1.6f), stone, true);
            Prims.Box("Arco da fronteira", root, new Vector3(5f, 4.5f, z), new Vector3(1.6f, 9f, 1.6f), stone, true);
            Prims.Box("Arco da fronteira", root, new Vector3(0f, 9.4f, z), new Vector3(12f, 1.4f, 2f), stone, false);
            for (float x = -150f; x <= 150f; x += 15f)
                if (Mathf.Abs(x) > 10f) Prims.Batch(PrimShape.Box, root, new Vector3(x, 1.1f, z), new Vector3(1f, 2.2f, 1f), Prims.Hex("#7c8a86"), true);
        }

        static void BuildVillage(Node3D root, RegionDefinition village, bool elf)
        {
            Vector3 c = Center(village.Bounds);
            Node3D g = new Node3D { Name = village.Id, Position = c };
            root.AddChild(g);
            if (!elf)
            {
                Prims.Make(PrimShape.Cylinder, "Fonte", g, new Vector3(0f, 0.45f, 0f), new Vector3(5.6f, 0.45f, 5.6f), Prims.Hex("#9a948a"), true);
                Prims.Make(PrimShape.Cylinder, "Água", g, new Vector3(0f, 0.92f, 0f), new Vector3(4.6f, 0.03f, 4.6f), Prims.Hex("#5aa9d6"), false);
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.Pi * 2f + Mathf.Pi / 8f;   // casas fora das estradas
                    Vector3 p = new Vector3(Mathf.Cos(a) * 15f, 0f, Mathf.Sin(a) * 15f);
                    Basis face = Prims.Yaw(YawTo(-p));
                    Prims.Box("Casa", g, p + new Vector3(0f, 1.6f, 0f), new Vector3(5f, 3.2f, 4f), Prims.Hex("#eadcc0"), true, face);
                    Prims.Box("Telhado", g, p + new Vector3(0f, 3.6f, 0f), new Vector3(3.6f, 3.6f, 4.2f), Prims.Hex("#a9573f"), false,
                        face * new Basis(Vector3.Forward, Mathf.Pi / 4f));
                    // porta, janelas e chaminé (frente da casa = +Z local da orientação "face")
                    Vector3 fwd = face * Vector3.Forward * -1f, right = face * Vector3.Right;
                    Vector3 front = p + fwd * 2.03f;
                    Prims.Box("Porta", g, front + new Vector3(0f, 1.0f, 0f), new Vector3(1.1f, 2f, 0.12f), Prims.Hex("#6b4a30"), false, face);
                    for (int k = -1; k <= 1; k += 2)
                        Prims.Box("Janela", g, front + right * (1.55f * k) + new Vector3(0f, 1.9f, 0f), new Vector3(0.9f, 0.9f, 0.1f), Prims.Hex("#ffe3a0"), false, face);
                    Prims.Box("Chaminé", g, p + right * 1.4f + new Vector3(0f, 4.6f, 0f), new Vector3(0.7f, 1.8f, 0.7f), Prims.Hex("#8a7f74"), false, face);
                }
                for (int i = 0; i < 6; i++)
                {   // lampiões em volta da fonte
                    float a = i / 6f * Mathf.Pi * 2f;
                    Vector3 lp = new Vector3(Mathf.Cos(a) * 8.2f, 0f, Mathf.Sin(a) * 8.2f);
                    Prims.Box("Poste", g, lp + new Vector3(0f, 1.3f, 0f), new Vector3(0.18f, 2.6f, 0.18f), Prims.Hex("#4a3a2c"), true);
                    MeshInstance3D lamp = new MeshInstance3D { Name = "Lampião", Mesh = new SphereMesh { Radius = 0.28f, Height = 0.56f }, MaterialOverride = Toon.Glow("#ffcf70", 2f), Position = lp + new Vector3(0f, 2.75f, 0f) };
                    g.AddChild(lamp);
                }
            }
            else
            {
                Prims.Make(PrimShape.Cylinder, "Pedestal", g, new Vector3(0f, 1.5f, 0f), new Vector3(2.4f, 1.5f, 2.4f), Prims.Hex("#d8ece6"), true);
                Prims.Make(PrimShape.Sphere, "Orbe", g, new Vector3(0f, 3.6f, 0f), new Vector3(1.8f, 1.8f, 1.8f), Prims.Hex("#bff5ea"), false);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.Pi * 2f + Mathf.Pi / 6f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * 14f, 0f, Mathf.Sin(a) * 14f);
                    Prims.Make(PrimShape.Cylinder, "Torre", g, p + new Vector3(0f, 3f, 0f), new Vector3(4.2f, 3f, 4.2f), Prims.Hex("#e8f1ee"), true);
                    Prims.Make(PrimShape.Capsule, "Cúpula", g, p + new Vector3(0f, 7f, 0f), new Vector3(4.6f, 2.4f, 4.6f), Prims.Hex("#3f8f8a"), false);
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

        static void Forest(Node3D root, string[] regionIds, int count, Color trunk, Color crown, bool pine)
        {
            List<RegionDefinition> rs = new List<RegionDefinition>();
            foreach (string id in regionIds) rs.Add(_map.Region(id));
            int placed = 0, guard = 0;
            Color crownLight = crown.Lerp(new Color(1f, 1f, 0.7f), 0.22f), crownDark = crown.Lerp(new Color(0.1f, 0.2f, 0.3f), 0.2f);
            while (placed < count && guard++ < count * 20)
            {
                RegionDefinition r = rs[_rng.NextInt(rs.Count)];
                float x = r.Bounds.MinX + Rand() * r.Bounds.Width, z = r.Bounds.MinZ + Rand() * r.Bounds.Depth;
                if (_map.RegionAt(x, z) != r || Blocked(x, z)) continue;
                float k = 0.8f + Rand() * 0.6f;
                Basis tw = Prims.Yaw(Rand() * 6.28f);
                Prims.Batch(PrimShape.Cylinder, root, new Vector3(x, 1.2f * k, z), new Vector3(0.6f * k, 1.2f * k, 0.6f * k), trunk, true, null, 0f, true);
                if (pine)
                {   // pinheiro em 3 andares que afinam; o de cima mais claro (luz do sol)
                    Prims.Batch(PrimShape.Cone, root, new Vector3(x, 3.2f * k, z), new Vector3(3.2f * k, 2.2f * k, 3.2f * k), crownDark, false, tw, 0.6f, true);
                    Prims.Batch(PrimShape.Cone, root, new Vector3(x, 4.6f * k, z), new Vector3(2.5f * k, 1.9f * k, 2.5f * k), crown, false, tw, 0.8f, true);
                    Prims.Batch(PrimShape.Cone, root, new Vector3(x, 5.9f * k, z), new Vector3(1.7f * k, 1.6f * k, 1.7f * k), crownLight, false, tw, 1f, true);
                }
                else
                {   // copa de nuvem: um bloco central + dois laterais, com tons diferentes
                    Prims.Batch(PrimShape.Sphere, root, new Vector3(x, 3.7f * k, z), new Vector3(3.8f * k, 3.2f * k, 3.8f * k), crown, false, tw, 0.8f, true);
                    Prims.Batch(PrimShape.Sphere, root, new Vector3(x + 1.2f * k, 3.2f * k, z + 0.4f * k), new Vector3(2.4f * k, 2.1f * k, 2.4f * k), crownDark, false, tw, 0.7f, true);
                    Prims.Batch(PrimShape.Sphere, root, new Vector3(x - 0.7f * k, 4.7f * k, z - 0.5f * k), new Vector3(2.5f * k, 2.2f * k, 2.5f * k), crownLight, false, tw, 1f, true);
                }
                placed++;
            }
        }

        /// <summary>Grama, flores, arbustos e pedras soltas: o que dá vida ao chão (um MultiMesh por tipo/cor).</summary>
        static void Decor(Node3D root)
        {
            string[] ids = { "fields_valtena", "ashen_woods", "lunaris_border", "lunaris_woods", "old_quarry" };
            List<RegionDefinition> rs = new List<RegionDefinition>();
            foreach (string id in ids) { RegionDefinition r = _map.Region(id); if (r != null) rs.Add(r); }
            Color[] flowers = { Prims.Hex("#fff3a8"), Prims.Hex("#ff9fb8"), Prims.Hex("#ffffff"), Prims.Hex("#b9a3ff") };
            int grass = 0, flower = 0, bush = 0, rock = 0, guard = 0;
            while ((grass < 2400 || flower < 260 || bush < 90 || rock < 70) && guard++ < 20000)
            {
                RegionDefinition r = rs[_rng.NextInt(rs.Count)];
                float x = r.Bounds.MinX + Rand() * r.Bounds.Width, z = r.Bounds.MinZ + Rand() * r.Bounds.Depth;
                if (_map.RegionAt(x, z) != r || Blocked(x, z)) continue;
                string hex; RegionColors.TryGetValue(r.Id, out hex);
                Color ground = Prims.Hex(hex ?? "#7a8a70");
                float roll = Rand();
                if (roll < 0.6f && grass < 2400)
                {
                    float h = 0.5f + Rand() * 0.7f;
                    Color g = ground.Lerp(new Color(0.55f, 0.85f, 0.4f), 0.35f).Darkened(0.05f + Rand() * 0.12f);
                    for (int i = 0; i < 3; i++)   // tufo de 3 lâminas
                    {
                        float ox = (Rand() - 0.5f) * 0.5f, oz = (Rand() - 0.5f) * 0.5f;
                        Basis b = Basis.FromEuler(new Vector3((Rand() - 0.5f) * 0.4f, Rand() * 6.28f, (Rand() - 0.5f) * 0.4f), EulerOrder.Xyz);
                        Prims.Batch(PrimShape.Cone, root, new Vector3(x + ox, h * 0.5f, z + oz), new Vector3(0.18f, h * 0.5f, 0.18f), g, false, b, 1.4f, false);
                    }
                    grass++;
                }
                else if (roll < 0.72f && flower < 260 && r.Id != "old_quarry")
                {
                    Color fc = flowers[_rng.NextInt(flowers.Length)];
                    Prims.Batch(PrimShape.Cylinder, root, new Vector3(x, 0.2f, z), new Vector3(0.04f, 0.2f, 0.04f), Prims.Hex("#4f7a3a"), false, null, 1.2f, false);
                    Prims.Batch(PrimShape.Sphere, root, new Vector3(x, 0.45f, z), new Vector3(0.28f, 0.2f, 0.28f), fc, false, null, 1.2f, false);
                    flower++;
                }
                else if (roll < 0.84f && bush < 90 && r.Id != "old_quarry")
                {
                    float k = 0.8f + Rand() * 0.9f;
                    Color bc = ground.Lerp(new Color(0.3f, 0.6f, 0.3f), 0.4f).Darkened(0.1f);
                    Prims.Batch(PrimShape.Dome, root, new Vector3(x, 0f, z), new Vector3(1.8f * k, 1.6f * k, 1.8f * k), bc, false, Prims.Yaw(Rand() * 6.28f), 0.5f, true);
                    bush++;
                }
                else if (rock < 70)
                {
                    float k = 0.5f + Rand() * 1.1f;
                    Color rc = Prims.Hex("#8f8a84").Lerp(ground, 0.18f);
                    Prims.Batch(PrimShape.Rock, root, new Vector3(x, k * 0.3f, z), new Vector3(k * 1.5f, k, k * 1.2f), rc, k > 1.1f, Basis.FromEuler(new Vector3(0f, Rand() * 6.28f, 0f), EulerOrder.Xyz), 0f, true);
                    rock++;
                }
            }
        }

        /// <summary>Montanhas distantes em volta do mundo (sem colisão: as paredes invisíveis seguram o jogador).</summary>
        static void Mountains(Node3D root)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (KingdomDefinition k in _map.Kingdoms)
            {
                minX = Mathf.Min(minX, k.Bounds.MinX); maxX = Mathf.Max(maxX, k.Bounds.MaxX);
                minZ = Mathf.Min(minZ, k.Bounds.MinZ); maxZ = Mathf.Max(maxZ, k.Bounds.MaxZ);
            }
            float cx = (minX + maxX) / 2f, cz = (minZ + maxZ) / 2f, hw = (maxX - minX) / 2f, hd = (maxZ - minZ) / 2f;
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.Pi * 2f + Rand() * 0.1f;
                // projeta num retângulo um pouco maior que o mundo
                float dx = Mathf.Cos(a), dz = Mathf.Sin(a);
                float t = Mathf.Min(Mathf.Abs(dx) < 0.001f ? 1e9f : (hw + 70f) / Mathf.Abs(dx), Mathf.Abs(dz) < 0.001f ? 1e9f : (hd + 70f) / Mathf.Abs(dz));
                float x = cx + dx * t, z = cz + dz * t;
                float h = 45f + Rand() * 70f, w = 55f + Rand() * 60f;
                float tone = 0.55f + Rand() * 0.2f;
                Color c = new Color(0.36f * tone + 0.12f, 0.46f * tone + 0.14f, 0.58f * tone + 0.16f);
                Prims.Batch(PrimShape.Cone, root, new Vector3(x, h * 0.5f - 4f, z), new Vector3(w, h * 0.5f, w), c, false, Prims.Yaw(Rand() * 6.28f), 0f, true);
                Prims.Batch(PrimShape.Cone, root, new Vector3(x, h * 0.78f - 4f, z), new Vector3(w * 0.42f, h * 0.22f, w * 0.42f), Prims.Hex("#f2f6fa"), false, Prims.Yaw(Rand() * 6.28f), 0f, false);
            }
        }

        /// <summary>Nuvens fofas (blocos arredondados) que derivam devagar.</summary>
        static void Clouds(Node3D root)
        {
            Node3D drift = new CloudDrift { Name = "Nuvens" };
            root.AddChild(drift);
            Material cm = Toon.Mat(new Color(1f, 1f, 1f), 0.5f);
            for (int i = 0; i < 16; i++)
            {
                Node3D c = new Node3D { Position = new Vector3((Rand() - 0.5f) * 700f, 90f + Rand() * 50f, (Rand() - 0.2f) * 700f) };
                drift.AddChild(c);
                int puffs = 3 + _rng.NextInt(3);
                for (int j = 0; j < puffs; j++)
                {
                    float r = 8f + Rand() * 9f;
                    MeshInstance3D m = new MeshInstance3D { Mesh = Prims.MeshOf(PrimShape.Sphere), MaterialOverride = cm,
                        Position = new Vector3((j - puffs / 2f) * 11f, Rand() * 4f, (Rand() - 0.5f) * 7f), Scale = new Vector3(r * 1.5f, r * 0.8f, r), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    c.AddChild(m);
                }
            }
        }

        static void Quarry(Node3D root)
        {
            RegionDefinition q = _map.Region("old_quarry");
            int placed = 0, guard = 0;
            while (placed < 40 && guard++ < 1000)
            {
                float x = q.Bounds.MinX + Rand() * q.Bounds.Width, z = q.Bounds.MinZ + Rand() * q.Bounds.Depth;
                if (Blocked(x, z)) continue;
                float k = 0.8f + Rand() * 2.2f;
                Prims.Batch(PrimShape.Rock, root, new Vector3(x, k * 0.35f, z), new Vector3(k * 1.6f, k, k * 1.3f), Prims.Hex("#8a8278"), true, Prims.Yaw(Rand() * 6.28f), 0f, true);
                placed++;
            }
        }

        static void Grotto(Node3D root)
        {
            RegionDefinition g = null;
            foreach (RegionDefinition r in _map.Regions) if (r.Kind == RegionKind.Secret) g = r;
            if (g == null) return;
            Vector3 c = Center(g.Bounds);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.Pi * 2f;
                Prims.Batch(PrimShape.Rock, root, c + new Vector3(Mathf.Cos(a) * 13f, 1.2f, Mathf.Sin(a) * 13f), new Vector3(4f, 3f, 4f), Prims.Hex("#4b475a"), true, null, 0f, true);
            }
            Color cc = Prims.Hex("#7ff0ff");
            for (int i = 0; i < 5; i++)   // cristais brilhantes (luz própria, alimenta o brilho do ambiente)
            {
                MeshInstance3D cr = Prims.Make(PrimShape.Cone, "Cristal", root, c + new Vector3((i - 2) * 0.9f, 1.8f + (i % 2) * 0.4f, (i % 3 - 1) * 0.7f),
                    new Vector3(0.9f, 1.6f + (i % 3) * 0.5f, 0.9f), cc, false, Basis.FromEuler(new Vector3((i - 2) * 0.12f, i * 1.1f, (2 - i) * 0.14f), EulerOrder.Xyz));
                cr.MaterialOverride = Toon.Glow(cc, 1.9f);
            }
            OmniLight3D cl = new OmniLight3D { Position = c + new Vector3(0f, 3f, 0f), LightColor = cc, LightEnergy = 1.6f, OmniRange = 28f };
            root.AddChild(cl);
        }

        /// <summary>Arco de pedra de uma masmorra, virado para a vila dela, com a placa do rank.</summary>
        public static Node3D DungeonEntrance(Node3D world, DungeonDefinition d)
        {
            Node3D g = new Node3D { Name = d.Id + " (entrada)", Position = new Vector3(d.EntranceX, 0f, d.EntranceZ) };
            Vector3 toVillage = Center(_map.Region(d.VillageId).Bounds) - g.Position;
            toVillage.Y = 0f;
            if (toVillage.LengthSquared() > 0.01f) g.Rotation = new Vector3(0f, YawTo(toVillage), 0f);
            world.AddChild(g);
            Color stone = d.VillageId == "village_lunaris" ? Prims.Hex("#9fb7b2") : Prims.Hex("#6f6a63");
            Prims.Box("Pilar", g, new Vector3(-2.4f, 2.5f, 0f), new Vector3(1.3f, 5f, 1.3f), stone, true);
            Prims.Box("Pilar", g, new Vector3(2.4f, 2.5f, 0f), new Vector3(1.3f, 5f, 1.3f), stone, true);
            Prims.Box("Lintel", g, new Vector3(0f, 5.4f, 0f), new Vector3(6.2f, 1.1f, 1.6f), stone, false);
            Prims.Box("Passagem", g, new Vector3(0f, 2.4f, -0.2f), new Vector3(3.6f, 4.6f, 0.1f), Prims.Hex("#2a1638"), false);
            Prims.Box("Placa do rank", g, new Vector3(0f, 7f, 0f), new Vector3(1.2f, 1.2f, 0.2f), Prims.Hex("#ff8a5b"), false);
            Label3D rank = new Label3D { Text = d.Rank.ToString(), FontSize = 96, Position = new Vector3(0f, 7f, 0.15f), Modulate = Colors.Black };
            g.AddChild(rank);
            return g;
        }
    }
}
