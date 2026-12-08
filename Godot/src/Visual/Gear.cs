using System;
using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Armas, armaduras, mantos e os chefes de masmorra (porte do gear.js).</summary>
    public static class Gear
    {
        static Material Mt(string c, float rim = 0.3f, float spec = 0f, bool two = false) { return Toon.Mat(c, rim, spec, true, two); }
        static Material Steel(string c) { return Toon.Mat(c, 0.5f, 0.95f, true); }

        static MeshInstance3D Mk(Node3D p, Mesh m, Material mat, float x = 0f, float y = 0f, float z = 0f)
        {
            MeshInstance3D mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, Position = new Vector3(x, y, z) };
            p.AddChild(mi);
            return mi;
        }

        // ---------------- armas ----------------
        static void Hilt(Node3D g, float gripLen, float guardW, string gripC = "#3b2418", string guardC = "#b8a06a")
        {
            Mk(g, Rig.Cyl(0.03f, 0.034f, gripLen, 8), Mt(gripC));
            for (int i = 0; i < 4; i++) Mk(g, Rig.Ring(0.034f, 0.008f), Mt("#24150e", 0.1f), 0f, -gripLen / 2f + 0.04f + i * gripLen / 4f, 0f);
            Mk(g, Rig.Sph(0.045f, 10, 8), Steel(guardC), 0f, -gripLen / 2f - 0.03f, 0f);
            Mk(g, Rig.Box(guardW, 0.05f, 0.08f), Steel(guardC), 0f, gripLen / 2f + 0.02f, 0f);
        }

        /// <summary>Lâmina: corpo reto + ponta afilada + friso central mais escuro (dá leitura de "espada" mesmo de longe).</summary>
        static void Blade(Node3D g, float len, float w, float y0, Material m, float tip = 0.18f)
        {
            float body = len - tip;
            Mk(g, Rig.Box(w, body, 0.03f), m, 0f, y0 + body / 2f, 0f);
            MeshInstance3D t = Mk(g, Rig.Cone(w * 0.7071f, tip, 4), m, 0f, y0 + body + tip / 2f, 0f);
            t.Basis = Basis.FromEuler(new Vector3(0f, Mathf.Pi / 4f, 0f), EulerOrder.Xyz).Scaled(new Vector3(1f, 1f, 0.03f / w));
            MeshInstance3D f = Mk(g, Rig.Box(w * 0.18f, len * 0.7f, 0.05f), Toon.Mat("#8d98a2", 0.2f), 0f, y0 + len * 0.4f, 0f);
            f.Scale = new Vector3(1f, 1f, 0.5f);
        }

        static Mesh AxeHead()
        {
            List<Vector2> p = new List<Vector2> { new Vector2(0f, -0.18f) };
            MeshLib.Curve(p, new Vector2(0f, -0.18f), new Vector2(0.42f, -0.32f), new Vector2(0.5f, 0f));
            MeshLib.Curve(p, new Vector2(0.5f, 0f), new Vector2(0.42f, 0.32f), new Vector2(0f, 0.18f));
            return MeshLib.Extrude("axehead", p.ToArray(), 0.05f);
        }

        static Mesh ScytheBlade()
        {
            List<Vector2> p = new List<Vector2> { new Vector2(0f, 0f) };
            MeshLib.Curve(p, new Vector2(0f, 0f), new Vector2(0.55f, 0.22f), new Vector2(0.95f, -0.25f), 10);
            MeshLib.Curve(p, new Vector2(0.95f, -0.25f), new Vector2(0.5f, 0.02f), new Vector2(0f, -0.12f), 10);
            p.RemoveAt(p.Count - 1);
            return MeshLib.Extrude("scythe", p.ToArray(), 0.04f);
        }

        /// <summary>Modelo da arma. Devolve um nó de "empunhadura" já posicionado para ser filho da mão direita.</summary>
        public static Node3D Weapon(string type, string id = "")
        {
            id = id ?? "";
            Node3D g = new Node3D();
            bool legendary = id.StartsWith("lgd_");
            Material steel = Steel(id.Contains("steel") ? "#e3e9ee" : "#c7ced5");
            switch (type)
            {
                case "Sword":
                    Hilt(g, 0.26f, 0.32f, "#3b2418", legendary ? "#ffcf5a" : "#b8a06a");
                    if (id == "lgd_super_fire_sword")
                    {
                        Blade(g, 1.05f, 0.15f, 0.15f, Toon.Glow("#ff7a2a", 1.8f));
                        for (int i = 0; i < 5; i++)
                            Rig.Rot(Mk(g, Rig.Cone(0.05f, 0.22f, 5), Toon.Glow(i % 2 == 1 ? "#ffd24a" : "#ff4a1a", 2f), i % 2 == 1 ? 0.08f : -0.08f, 0.35f + i * 0.17f, 0f), 0f, 0f, i % 2 == 1 ? -0.5f : 0.5f);
                    }
                    else Blade(g, 0.95f, 0.12f, 0.15f, steel);
                    break;
                case "Greatsword": Hilt(g, 0.4f, 0.5f); Blade(g, 1.45f, 0.2f, 0.22f, steel, 0.25f); break;
                case "Katana":
                {
                    Mk(g, Rig.Cyl(0.028f, 0.03f, 0.34f, 8), Mt("#1f1f2a"));
                    Mk(g, Rig.Cyl(0.08f, 0.08f, 0.02f, 12), Steel("#b8a06a"), 0f, 0.18f, 0f);
                    bool moon = id.Contains("moon");
                    Material bm = moon ? (Material)Toon.Glow("#cfe8ff", 1.5f) : steel;
                    for (int i = 0; i < 6; i++)   // lâmina levemente curva, em segmentos
                    {
                        MeshInstance3D seg = Mk(g, Rig.Box(0.055f, 0.2f, 0.025f), bm, 0f, 0.29f + i * 0.19f, -Mathf.Pow(i / 6f, 2f) * 0.12f);
                        Rig.Rot(seg, -i * 0.035f, 0f, 0f);
                    }
                    break;
                }
                case "Dagger": Hilt(g, 0.16f, 0.18f); Blade(g, 0.4f, 0.09f, 0.1f, steel, 0.12f); break;
                case "Axe":
                {
                    bool giant = id == "lgd_giant_axe"; float k = giant ? 1.5f : 1f;
                    Mk(g, Rig.Cyl(0.035f * k, 0.04f * k, 1.25f * k, 8), Mt("#5a4030"), 0f, 0.45f * k, 0f);
                    Material hm = giant ? Mt("#9a2a2a", 0.4f, 0.5f, true) : Mt("#c7ced5", 0.5f, 0.95f, true);
                    MeshInstance3D head = Mk(g, AxeHead(), hm, 0.02f, 0.95f * k, 0f); head.Scale = new Vector3(k, k, k);
                    if (giant)
                    {
                        MeshInstance3D b = Mk(g, AxeHead(), hm, -0.02f, 0.95f * k, 0f); b.Scale = new Vector3(-k, k, k);
                        for (int i = 0; i < 3; i++) Mk(g, Rig.Box(0.05f, 0.05f, 0.06f), Toon.Glow("#ff9a4a", 2f), 0.25f + i * 0.12f, 1.42f, 0.03f);
                    }
                    break;
                }
                case "Hammer":
                    Mk(g, Rig.Cyl(0.035f, 0.04f, 1.2f, 8), Mt("#5a4030"), 0f, 0.45f, 0f);
                    Mk(g, Rig.Box(0.42f, 0.26f, 0.26f), Steel("#9aa3aa"), 0f, 1.08f, 0f);
                    for (int k = 0; k < 2; k++) Mk(g, Rig.Box(0.04f, 0.3f, 0.3f), Mt("#6a7178"), (k == 0 ? -1f : 1f) * 0.21f, 1.08f, 0f);
                    Mk(g, Rig.Cone(0.06f, 0.18f, 4), Steel("#9aa3aa"), 0f, 1.3f, 0f);
                    break;
                case "Scythe":
                {
                    bool shadow = id == "lgd_shadow_scythe";
                    Mk(g, Rig.Cyl(0.035f, 0.04f, 1.9f, 8), Mt("#2b2238"), 0f, 0.75f, 0f);
                    Mk(g, ScytheBlade(), shadow ? (Material)Toon.Glow("#9b5cff", 1.8f) : steel, 0f, 1.62f, 0f);
                    if (shadow) Mk(g, Rig.Sph(0.07f, 8, 6), Toon.Glow("#e0c8ff", 2f), 0f, 1.7f, 0f);
                    break;
                }
                case "Bow":
                {
                    bool cel = id == "lgd_celestial_bow";
                    Material lm = cel ? (Material)Toon.Glow("#ffe9a8", 1.6f) : Mt("#8a5a2b");
                    // arco: arco de círculo feito de 8 segmentos curtos (o Godot não tem toro parcial)
                    float R = 0.62f, half = Mathf.Pi * 0.425f;
                    Vector3 prev = Vector3.Zero; bool has = false;
                    for (int i = 0; i <= 8; i++)
                    {
                        float a = -half + i * (2f * half / 8f);
                        Vector3 p = new Vector3(0f, 0.35f + R * Mathf.Sin(a), -0.1f - R * Mathf.Cos(a));
                        if (has)
                        {
                            Vector3 mid = (p + prev) * 0.5f; float len = (p - prev).Length();
                            MeshInstance3D seg = Mk(g, Rig.Cap(0.03f, Mathf.Max(0.001f, len - 0.06f)), lm, mid.X, mid.Y, mid.Z);
                            Vector3 d = (p - prev).Normalized();
                            seg.Basis = Basis.FromEuler(new Vector3(Mathf.Atan2(d.Z, d.Y), 0f, 0f), EulerOrder.Xyz);
                        }
                        prev = p; has = true;
                    }
                    float topY = 0.35f + R * Mathf.Sin(half), botY = 0.35f - R * Mathf.Sin(half), tz = -0.1f - R * Mathf.Cos(half);
                    float sl = topY - botY;
                    Mk(g, Rig.Cyl(0.006f, 0.006f, sl, 4), Toon.Mat("#f1ecd8", 0.1f), 0f, (topY + botY) / 2f, tz);   // corda
                    Mk(g, Rig.Cyl(0.04f, 0.04f, 0.16f, 8), Mt("#3b2418"), 0f, 0.35f, -0.1f);
                    if (cel) foreach (float y in new[] { 0.85f, -0.15f }) Mk(g, Rig.Sph(0.05f, 8, 6), Toon.Glow("#ffffff", 2f), 0f, y, -0.25f);
                    break;
                }
                case "Staff":
                {
                    bool rune = id.Contains("rune");
                    Mk(g, Rig.Cyl(0.035f, 0.045f, 1.75f, 8), Mt(rune ? "#3a3a5a" : "#6b4a2e"), 0f, 0.6f, 0f);
                    for (int i = 0; i < 3; i++)
                        Rig.Rot(Mk(g, Rig.Cone(0.025f, 0.25f, 4), Mt(rune ? "#9aa8c8" : "#5a3a20"), Mathf.Cos(i * 2.1f) * 0.08f, 1.55f, Mathf.Sin(i * 2.1f) * 0.08f), Mathf.Sin(i * 2.1f) * 0.4f, 0f, -Mathf.Cos(i * 2.1f) * 0.4f);
                    Mk(g, Rig.Gem(0.13f), Toon.Glow(rune ? "#7fb8ff" : "#8ad3ff", 2.2f), 0f, 1.62f, 0f).Scale = new Vector3(1f, 1.5f, 1f);
                    if (rune) for (int i = 0; i < 4; i++) Mk(g, Rig.Box(0.08f, 0.02f, 0.09f), Toon.Glow("#7fb8ff", 1.8f), 0f, 0.3f + i * 0.25f, 0f);
                    break;
                }
                case "Grimoire":
                    Mk(g, Rig.Box(0.36f, 0.46f, 0.1f), Mt("#5a2f7a"), 0f, 0.12f, 0.06f);
                    Mk(g, Rig.Box(0.33f, 0.43f, 0.08f), Mt("#f1e8d0", 0.2f), 0.012f, 0.12f, 0.06f);
                    Mk(g, Rig.Box(0.02f, 0.46f, 0.1f), Steel("#c9a34a"), -0.18f, 0.12f, 0.06f);
                    Mk(g, Rig.Sph(0.05f, 8, 6), Toon.Glow("#d68aff", 2.2f), 0f, 0.14f, 0.12f);
                    break;
            }
            // Empunhadura: a mão fica na ponta do antebraço (apontando para baixo).
            Node3D hold = new Node3D { Name = "Weapon" };
            hold.AddChild(g);
            if (type == "Staff" || type == "Bow") g.Position = new Vector3(0.05f, -0.55f, 0.12f);
            else if (type == "Grimoire") { g.Basis = Basis.FromEuler(new Vector3(1.3f, 0f, 0f), EulerOrder.Xyz); g.Position = new Vector3(0f, -0.05f, 0.12f); }
            else { g.Basis = Basis.FromEuler(new Vector3(1.25f, 0f, 0f), EulerOrder.Xyz); g.Position = new Vector3(0f, 0f, 0.04f); }
            return hold;
        }

        /// <summary>Tipo e id para o modelo a partir do id do item do Core.</summary>
        public static string TypeOf(string itemId)
        {
            switch (itemId)
            {
                case "wpn_iron_sword": case "wpn_steel_sword": case "lgd_super_fire_sword": return "Sword";
                case "wpn_iron_greatsword": return "Greatsword";
                case "wpn_iron_katana": case "wpn_moon_katana": return "Katana";
                case "wpn_iron_axe": case "lgd_giant_axe": return "Axe";
                case "wpn_iron_hammer": return "Hammer";
                case "wpn_iron_dagger": return "Dagger";
                case "wpn_hunting_bow": case "lgd_celestial_bow": return "Bow";
                case "wpn_oak_staff": case "wpn_rune_staff": return "Staff";
                case "wpn_apprentice_grimoire": return "Grimoire";
                case "lgd_shadow_scythe": return "Scythe";
            }
            return null;
        }

        // ---------------- armaduras e mantos no corpo ----------------
        sealed class ArmorDef { public string Body, Trim, Shoulder; public bool Plate, Skirt, Greaves, Helm; }
        sealed class CloakDef { public string Color, Trim; public float Len; public bool Hood, Runes; }

        static readonly Dictionary<string, ArmorDef> Armor = new Dictionary<string, ArmorDef>
        {
            { "arm_leather", new ArmorDef { Body = "#7a5232", Trim = "#4a2f1c", Shoulder = "#6a4428" } },
            { "arm_chain", new ArmorDef { Body = "#8e959c", Trim = "#5a6066", Shoulder = "#a7aeb4", Skirt = true, Greaves = true } },
            { "arm_knight", new ArmorDef { Body = "#cfd6dc", Trim = "#d8b45a", Shoulder = "#e1e6ea", Plate = true, Skirt = true, Greaves = true, Helm = true } },
        };
        static readonly Dictionary<string, CloakDef> Cloak = new Dictionary<string, CloakDef>
        {
            { "clk_traveler", new CloakDef { Color = "#7a5a3c", Len = 0.95f, Hood = true } },
            { "clk_mage", new CloakDef { Color = "#2f4f9a", Len = 1.25f, Trim = "#d8b45a" } },
            { "clk_mystic", new CloakDef { Color = "#5a2a8a", Len = 1.3f, Trim = "#c38bff", Runes = true } },
        };

        /// <summary>Veste a armadura e o manto no rig (troca o que já estava). Ids nulos tiram a peça.</summary>
        public static void Apply(Rig rig, string armorId, string cloakId)
        {
            if (rig == null || rig.Kind != "biped") return;
            rig.ClearGear();
            ArmorDef A; bool fem = rig.Fem;
            if (armorId != null && Armor.TryGetValue(armorId, out A))
            {
                Material m = A.Plate ? Steel(A.Body) : Mt(A.Body), t = Mt(A.Trim), sh = A.Plate ? Steel(A.Shoulder) : Mt(A.Shoulder);
                Node3D chest = rig.Chest.N;
                MeshInstance3D c = rig.GearPart(Rig.Cap(0.215f, 0.27f), m, chest, 0f, 0.21f, 0.005f);
                c.Scale = new Vector3(fem ? 1.2f : 1.52f, 1.04f, fem ? 0.92f : 1f);
                if (fem) for (int k = 0; k < 2; k++) rig.GearPart(Rig.Sph(0.095f, 10, 8), m, chest, (k == 0 ? -1f : 1f) * 0.075f, 0.27f, 0.12f).Scale = new Vector3(1f, 0.9f, 0.85f);
                if (!A.Plate)
                {
                    for (int k = 0; k < 2; k++) Rig.Rot(rig.GearPart(Rig.Box(0.06f, 0.5f, 0.02f), t, chest, 0f, 0.22f, fem ? 0.21f : 0.205f), 0f, 0f, (k == 0 ? -1f : 1f) * 0.6f);
                    rig.GearPart(Rig.Box(0.09f, 0.09f, 0.03f), Steel("#d8b45a"), chest, 0f, 0.22f, fem ? 0.225f : 0.22f);
                }
                else rig.GearPart(Rig.Box(0.06f, 0.34f, 0.04f), t, chest, 0f, 0.24f, 0.22f);
                rig.GearPart(Rig.Ring(0.11f, 0.035f), t, chest, 0f, 0.46f, 0f);
                foreach (ArmRig a in rig.Arms)
                {
                    rig.GearPart(Rig.Sph(A.Plate ? 0.13f : 0.11f, 12, 8), sh, a.Sh.N, 0f, 0.02f, 0f).Scale = new Vector3(1.3f, 0.82f, 1.25f);
                    rig.GearPart(Rig.Cyl(0.075f, 0.068f, 0.17f, 10), A.Plate ? sh : t, a.El.N, 0f, -0.17f, 0f);
                }
                rig.GearPart(Rig.Cyl(fem ? 0.23f : 0.25f, fem ? 0.23f : 0.25f, 0.07f, 16), t, rig.Body.N, 0f, 1.04f, 0f);
                if (A.Skirt) rig.GearPart(Rig.Tube(0.25f, 0.32f, 0.24f, 16), Mt(A.Body, 0.3f, A.Plate ? 0.9f : 0f, true), rig.Body.N, 0f, 0.88f, 0f);
                if (A.Greaves || !A.Plate) foreach (Leg l in rig.Legs) rig.GearPart(Rig.Cyl(0.098f, 0.09f, 0.26f, 10), A.Plate ? sh : t, l.Knee.N, 0f, -0.2f, 0f);
                if (A.Helm)
                {
                    Rig.Rot(rig.GearPart(Rig.Dome(0.238f, 18, 9), Steel("#c4ccd2"), rig.Head.N, 0f, 0.03f, 0f), -0.12f, 0f, 0f);
                    rig.GearPart(Rig.Box(0.03f, 0.12f, 0.28f), t, rig.Head.N, 0f, 0.25f, -0.02f);
                }
            }
            CloakDef C;
            if (cloakId != null && Cloak.TryGetValue(cloakId, out C))
            {
                // capa curva atrás do corpo (meio cilindro aberto), presa nos ombros: não entra no tronco nem nas pernas
                Pv pc = rig.Pivot(rig.Chest.N, 0f, 0.47f, -0.03f);
                rig.GearNodes.Add(pc.N);
                Material cm = Toon.Mat(C.Color, 0.35f, 0f, true, true);
                rig.GearPart(MeshLib.Arc(0.27f, 0.46f, C.Len, 4, Mathf.Pi / 2f + 0.15f, Mathf.Pi - 0.3f, 16), cm, pc.N, 0f, -C.Len / 2f, 0f);
                if (C.Trim != null)
                {
                    rig.GearPart(MeshLib.Arc(0.262f, 0.452f, C.Len - 0.02f, 1, Mathf.Pi / 2f + 0.17f, Mathf.Pi - 0.34f, 16), Toon.Mat(C.Trim, 0.3f, 0f, false, true), pc.N, 0f, -C.Len / 2f, 0f).Scale = new Vector3(0.985f, 1f, 0.985f);
                    Material hem = C.Runes ? (Material)Toon.Glow(C.Trim, 1.8f) : Toon.Mat(C.Trim, 0.3f, 0.5f, false, true);
                    rig.GearPart(MeshLib.Arc(0.462f, 0.462f, 0.05f, 1, Mathf.Pi / 2f + 0.15f, Mathf.Pi - 0.3f, 16), hem, pc.N, 0f, -C.Len, 0f);
                }
                if (C.Runes)
                    for (int i = 0; i < 3; i++)
                    {
                        float ang = Mathf.Pi + (i - 1) * 0.5f;
                        rig.GearPart(Rig.Gem(0.035f), Toon.Glow("#e0c8ff", 2f), pc.N, Mathf.Sin(ang) * 0.4f, -C.Len * 0.62f, Mathf.Cos(ang) * 0.4f);
                    }
                for (int k = 0; k < 2; k++) rig.GearPart(Rig.Sph(0.04f, 8, 6), Steel("#d8b45a"), pc.N, (k == 0 ? -1f : 1f) * 0.2f, 0f, 0.12f);
                if (C.Hood)
                {
                    MeshInstance3D hd = rig.GearPart(Rig.Dome(0.2f, 12, 6), cm, pc.N, 0f, 0.04f, -0.06f);
                    Rig.Rot(hd, Mathf.Pi * 0.45f, 0f, 0f);
                }
                pc.E = new Vector3(0.1f, 0f, 0f); pc.Apply();
                rig.Cape = pc; rig.CapeBase = 0.1f; rig.GearCape = true;
            }
        }
    }
}
