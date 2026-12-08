using System;
using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>As 8 raças jogáveis: base humanoide + peças de assinatura (orelhas, cauda, asas, auréola, chifres, capa...).</summary>
    public static class Races
    {
        sealed class RaceLook
        {
            public string Skin, Shirt, Pants, Hair, FHair, HairColor, Eyes, Trim, FSkirt, Mouth;
            public bool Angry; public float Bulk;
        }

        static readonly Dictionary<string, RaceLook> Table = new Dictionary<string, RaceLook>
        {
            { "Human", new RaceLook { Skin = "#f0c4a0", Shirt = "#3f6fb5", Pants = "#2f3a55", Hair = "short", FHair = "pony", HairColor = "#5a3a24", Eyes = "#3b5f8a", Trim = "#e8dcc0" } },
            { "Elf", new RaceLook { Skin = "#f6dcc2", Shirt = "#2f8f6f", Pants = "#2a4a3a", Hair = "long", FHair = "long", HairColor = "#ece4b8", Eyes = "#2fa36f", Trim = "#d8b45a", FSkirt = "#256f58" } },
            { "Orc", new RaceLook { Skin = "#7fae5a", Shirt = "#6b4a2e", Pants = "#3a3026", Hair = "pony", FHair = "pony", HairColor = "#1d1a16", Eyes = "#d9a83a", Angry = true, Trim = "#9a7a4a", Bulk = 1.08f } },
            { "BeastHumanoid", new RaceLook { Skin = "#dcae80", Shirt = "#8a5a3a", Pants = "#4a3426", Hair = "spiky", FHair = "long", HairColor = "#8a5a32", Eyes = "#e08a1f", Trim = "#f0e0c8" } },
            { "Vampire", new RaceLook { Skin = "#ece4ee", Shirt = "#2a1830", Pants = "#1a1220", Hair = "long", FHair = "long", HairColor = "#15121a", Eyes = "#d01f3a", Mouth = "#7a1a2a", Trim = "#b0203a", FSkirt = "#3a1830" } },
            { "Angel", new RaceLook { Skin = "#f7dfcc", Shirt = "#f4f6ff", Pants = "#d8dcef", Hair = "bun", FHair = "long", HairColor = "#f2d27a", Eyes = "#e0a82a", Trim = "#e0b84a", FSkirt = "#eef0fb" } },
            { "Demon", new RaceLook { Skin = "#c8604f", Shirt = "#3a1418", Pants = "#1e0c0e", Hair = "spiky", FHair = "long", HairColor = "#1a0c0e", Eyes = "#ff8a1f", Angry = true, Trim = "#ff6a2a" } },
            { "Dragon", new RaceLook { Skin = "#b4cfa2", Shirt = "#2f5a3a", Pants = "#203a28", Hair = "short", FHair = "pony", HairColor = "#2a5a34", Eyes = "#f0c02a", Trim = "#d8b45a" } },
        };

        static Material M(string c, float rim = 0.3f, float spec = 0f, bool outline = true, bool two = false) { return Toon.Mat(c, rim, spec, outline, two); }

        public static Rig Player(string race, bool female = false)
        {
            RaceLook L;
            if (race == null || !Table.TryGetValue(race, out L)) { race = "Human"; L = Table["Human"]; }
            Look look = new Look
            {
                Skin = L.Skin, Shirt = L.Shirt, Pants = L.Pants, HairColor = L.HairColor, Eyes = L.Eyes, Trim = L.Trim, Mouth = L.Mouth, Angry = L.Angry, Female = female,
                Hair = female ? (L.FHair == "pony" || L.FHair == "spiky" ? "long" : L.FHair) : L.Hair,
                Skirt = female ? (L.FSkirt ?? L.Pants) : null
            };
            if (female && race == "Human") look.Hair = "pony";
            Rig r = Humanoid.Build(look);
            Node3D head = r.Head.N, chest = r.Chest.N, body = r.Body.N;
            if (L.Bulk > 0f) r.Chest.N.Scale = new Vector3(L.Bulk + 0.06f, L.Bulk, L.Bulk);
            r.Chest.Apply();
            Material skin = Humanoid.Skin(L.Skin), trim = M(L.Trim);
            switch (race)
            {
                case "Human":   // aventureiro: lenço no pescoço e bolsa
                    r.Part(Rig.Ring(0.1f, 0.04f), M("#b8402e"), chest, 0f, 0.5f, 0.01f);
                    r.Part(Rig.Box(0.14f, 0.12f, 0.08f), M("#6a4426"), body, 0.2f, 0.96f, 0.1f);
                    r.Part(Rig.Box(0.03f, 0.14f, 0.085f), M("#3a2414", 0.2f, 0f, false), body, 0.2f, 0.98f, 0.1f, true);
                    break;
                case "Elf":
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.035f, 0.28f, 4), skin, head, s * 0.205f, 0.04f, -0.02f), -0.35f, 0f, -s * 1.2f);
                        Material leafM = M("#3fa37a");
                        MeshInstance3D leaf = r.Part(Rig.Cone(0.09f, 0.2f, 3), leafM, r.Arms[k].Sh.N, 0f, 0.06f, 0f);
                        Rig.Rot(leaf, 0f, 0f, -s * 1.3f); leaf.Scale = new Vector3(1f, 1f, 0.3f);
                    }
                    Rig.Rot(r.Part(Rig.Ring(0.205f, 0.012f), M("#d8b45a", 0.4f, 0.8f, false), head, 0f, 0.1f, 0f), -0.25f, 0f, 0f);
                    r.Part(Rig.Gem(0.03f), Toon.Glow("#7fffd0", 2f), head, 0f, 0.13f, 0.205f);
                    break;
                case "Orc":
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.03f, 0.12f, 5), M("#f4ead2"), head, s * 0.065f, -0.12f, 0.165f), Mathf.Pi - 0.3f, 0f, 0f);
                        r.Part(Rig.Box(0.012f, 0.08f, 0.01f), M("#a8322a", 0.2f, 0f, false), head, s * 0.11f, -0.03f, 0.188f, true);   // pintura de guerra
                    }
                    Rig.Rot(r.Part(Rig.Box(0.26f, 0.04f, 0.06f), skin, head, 0f, 0.1f, 0.17f), 0.2f, 0f, 0f);
                    r.Part(Rig.Sph(0.15f, 10, 8), M("#7a6a52"), r.Arms[0].Sh.N, 0f, 0.03f, 0f).Scale = new Vector3(1.3f, 0.8f, 1.2f);
                    r.Part(Rig.Cone(0.05f, 0.16f, 5), M("#e8dcc0"), r.Arms[0].Sh.N, 0f, 0.15f, 0f);
                    break;
                case "BeastHumanoid":
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.075f, 0.2f, 4), Humanoid.Hair(L.HairColor), head, s * 0.13f, 0.24f, -0.02f), 0f, 0f, -s * 0.3f);
                        Rig.Rot(r.Part(Rig.Cone(0.04f, 0.12f, 4), M("#f2a8a8", 0.2f, 0f, false), head, s * 0.13f, 0.235f, 0.012f), 0f, 0f, -s * 0.3f);
                    }
                    r.Part(Rig.Ring(0.13f, 0.06f), M(L.Trim), chest, 0f, 0.47f, 0f);
                    Tail(r, L.HairColor, 0.08f, p => r.Part(Rig.Sph(0.08f, 8, 6), M("#f0e0c8"), p, 0f, -0.1f, -0.28f));
                    break;
                case "Vampire":
                {
                    Material cw = M("#140c18", 0.35f, 0f, false, true), cr = M("#8a1430", 0.3f, 0f, false, true);
                    Pv cp = r.Pivot(chest, 0f, 0.47f, -0.03f);
                    cp.E = new Vector3(0.1f, 0f, 0f); cp.Apply(); r.Cape = cp; r.CapeBase = 0.1f;
                    r.Part(MeshLib.Arc(0.27f, 0.45f, 1.15f, 3, Mathf.Pi / 2f + 0.15f, Mathf.Pi - 0.3f, 16), cw, cp.N, 0f, -0.575f, 0f);
                    r.Part(MeshLib.Arc(0.262f, 0.44f, 1.13f, 1, Mathf.Pi / 2f + 0.17f, Mathf.Pi - 0.34f, 16), cr, cp.N, 0f, -0.575f, 0f);
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Box(0.22f, 0.3f, 0.01f), cr, chest, s * 0.17f, 0.58f, -0.05f), -0.3f, s * 0.5f, 0f);
                        Rig.Rot(r.Part(Rig.Cone(0.008f, 0.035f, 3), M("#ffffff", 0.2f, 0f, false), head, s * 0.022f, -0.125f, 0.18f, true), Mathf.Pi, 0f, 0f);   // presas
                    }
                    r.Part(Rig.Gem(0.035f), Toon.Glow("#ff2a4a", 2f), chest, 0f, 0.42f, 0.15f);
                    break;
                }
                case "Angel":
                    FeatherWings(r, "#ffffff", "#f2e2b0");
                    r.Part(Rig.Ring(0.17f, 0.02f), Toon.Glow("#ffe38a", 1.8f), head, 0f, 0.34f, 0f);
                    r.Part(Rig.Box(0.08f, 0.08f, 0.02f), Toon.Glow("#ffe38a", 1.8f), chest, 0f, 0.3f, 0.17f);
                    break;
                case "Demon":
                    CurvedHorns(r, head, "#2a0f10", 1.1f);
                    MembraneWings(r, "#5a1218", "#2a0f10");
                    Tail(r, L.Skin, 0.035f, p => Rig.Rot(r.Part(Rig.Cone(0.07f, 0.14f, 3), M("#2a0f10"), p, 0f, -0.08f, -0.32f), -1.6f, 0f, 0f));
                    for (int k = 0; k < 2; k++) r.Part(Rig.Box(0.012f, 0.06f, 0.01f), Toon.Glow("#ff7a2a", 1.8f), head, (k == 0 ? -1f : 1f) * 0.1f, -0.06f, 0.19f, true);
                    break;
                case "Dragon":
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.035f, 0.26f, 5), M("#e8dcc0", 0.4f, 0.4f), head, s * 0.1f, 0.18f, -0.08f), -1.0f, 0f, -s * 0.25f);
                        for (int i = 0; i < 3; i++) r.Part(Rig.Box(0.03f, 0.03f, 0.01f), M("#5f8f55", 0.2f, 0f, false), head, s * (0.15f + i * 0.012f), -0.02f - i * 0.04f, 0.12f, true);
                    }
                    for (int i = 0; i < 5; i++) r.Part(Rig.Cone(0.04f, 0.12f, 4), M("#3f7a4a"), chest, 0f, 0.45f - i * 0.12f, -0.2f - (i == 0 ? 0.02f : 0f));
                    MembraneWings(r, "#3f7a4a", "#d8d0b0");
                    Tail(r, L.Shirt, 0.09f, null);
                    break;
            }
            return r;
        }

        // cauda em 3 segmentos (balança na animação)
        public static void Tail(Rig rig, string color, float thick, Action<Node3D> tip)
        {
            Pv t = rig.Pivot(rig.Body.N, 0f, 0.95f, -0.14f);
            Node3D parent = t.N; float r = thick;
            for (int i = 0; i < 3; i++)
            {
                Pv seg = rig.Pivot(parent, 0f, 0f, i > 0 ? -0.2f : 0f);
                Rig.Rot(rig.Part(Rig.Cap(r, 0.18f), M(color), seg.N, 0f, -0.04f, -0.1f), -1.2f + i * 0.25f, 0f, 0f);
                parent = seg.N; r *= 0.78f;
            }
            if (tip != null) tip(parent);
            rig.Tail = t;
        }

        static void FeatherWings(Rig rig, string color, string tipColor)
        {
            Pv[] w = new Pv[2];
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                Pv p = rig.Pivot(rig.Chest.N, s * 0.1f, 0.32f, -0.17f);
                for (int i = 0; i < 7; i++)
                {
                    float len = 0.45f + i * 0.09f;
                    MeshInstance3D f = rig.Part(Rig.Box(0.09f, len, 0.02f), M(i > 4 ? tipColor : color, 0.5f, 0.2f), p.N,
                        s * (0.12f + i * 0.09f), 0.1f + i * 0.03f - len * 0.15f, -0.02f * i);
                    Rig.Rot(f, 0f, 0f, -s * (0.55f + i * 0.16f));
                }
                p.E = new Vector3(0f, s * 0.45f, 0f); p.Apply();
                w[k] = p;
            }
            rig.Wings = w;
        }

        static void MembraneWings(Rig rig, string color, string bone)
        {
            Pv[] w = new Pv[2];
            Material mem = M(color, 0.4f, 0f, false, true), bn = M(bone, 0.3f, 0f, false);
            Vector2[] ends = { new Vector2(1.05f, 0.38f), new Vector2(0.95f, -0.25f), new Vector2(0.62f, -0.38f) };
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                Pv p = rig.Pivot(rig.Chest.N, s * 0.1f, 0.32f, -0.17f);
                MeshInstance3D wing = rig.Part(MeshLib.BatWing(), mem, p.N);
                wing.Scale = new Vector3(s, 1f, 1f);
                foreach (Vector2 e in ends)
                {
                    float len = Mathf.Sqrt((e.X - 0.55f) * (e.X - 0.55f) + (e.Y - 0.5f) * (e.Y - 0.5f));
                    MeshInstance3D b = rig.Part(Rig.Cyl(0.018f, 0.012f, len, 5), bn, p.N, s * (0.55f + e.X) / 2f, (0.5f + e.Y) / 2f, 0.005f, true);
                    Rig.Rot(b, 0f, 0f, Mathf.Atan2(s * (e.X - 0.55f), -(e.Y - 0.5f)) + Mathf.Pi);
                }
                Rig.Rot(rig.Part(Rig.Cyl(0.025f, 0.02f, 0.74f, 5), bn, p.N, s * 0.27f, 0.25f, 0.005f), 0f, 0f, -s * 0.83f);
                p.E = new Vector3(0f, s * 0.5f, 0f); p.Apply();
                w[k] = p;
            }
            rig.Wings = w;
        }

        /// <summary>Chifre curvo feito de 4 segmentos que vão afinando e dobrando para trás (o Godot não tem toro parcial).</summary>
        public static void CurvedHorns(Rig rig, Node3D head, string color, float size)
        {
            Material hm = M(color, 0.5f, 0.7f);
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                Node3D parent = head; Vector3 at = new Vector3(s * 0.12f, 0.17f, -0.02f);
                float r = 0.03f * size, ang = 0.25f;
                for (int i = 0; i < 4; i++)
                {
                    Node3D seg = new Node3D { Position = at };
                    seg.Basis = Basis.FromEuler(new Vector3(-ang, 0f, -s * (0.35f + i * 0.12f)), EulerOrder.Xyz);
                    head.AddChild(seg);
                    float len = 0.07f * size;
                    rig.Part(Rig.Cyl(r * 0.72f, r, len, 6), hm, seg, 0f, len * 0.5f, 0f);
                    at += seg.Basis * new Vector3(0f, len * 0.92f, 0f);
                    r *= 0.72f; ang += 0.28f;
                }
            }
        }
    }
}
