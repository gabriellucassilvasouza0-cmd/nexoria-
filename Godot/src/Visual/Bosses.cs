using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Um visual próprio para o Boss de cada masmorra (porte do gear.js).</summary>
    public static class Bosses
    {
        static Material M(string c, float rim = 0.3f, float spec = 0f, bool outline = true, bool two = false) { return Toon.Mat(c, rim, spec, outline, two); }

        static void Crown(Rig r, Node3D head, string color = "#e0b84a")
        {
            Node3D c = new Node3D { Position = new Vector3(0f, 0.22f, 0f) };
            head.AddChild(c);
            Material m = Humanoid.Metal(color);
            r.Part(Rig.Cyl(0.17f, 0.17f, 0.06f, 14), m, c);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.Pi * 2f;
                r.Part(Rig.Cone(0.03f, 0.1f, 4), m, c, Mathf.Cos(a) * 0.16f, 0.07f, Mathf.Sin(a) * 0.16f);
            }
        }

        /// <summary>Modelo pelo nome do chefe (boss.dng_* = masmorra, boss.stone_guardian = chefe de campo, resto = rei genérico).</summary>
        public static Rig ForName(string nameKey, Color color)
        {
            Rig r = null;
            if (nameKey != null && nameKey.StartsWith("boss.dng_")) r = For(nameKey.Substring(5));
            else if (nameKey == "boss.stone_guardian") r = StoneGuardian();
            return r ?? Generic(color);
        }

        static Rig StoneGuardian()
        {
            Rig r = new Rig { Kind = "float" };
            Node3D root = new Node3D { Name = "Model" }, body = new Node3D();
            root.AddChild(body); r.Root = root; r.Body = new Pv { N = body }; r.Chest = new Pv { N = body };
            Material rock = M("#7d7a72", 0.3f), rock2 = M("#8d8a82", 0.3f), lim = M("#6d6a62", 0.3f);
            r.Part(Rig.Facet(1.6f, 6, 3), rock, body, 0f, 2.4f, 0f);
            r.Part(Rig.Facet(0.8f, 6, 3), rock2, body, 0f, 4.3f, 0f);
            for (int k = 0; k < 2; k++) r.Part(Rig.Box(0.8f, 2.2f, 0.8f), lim, body, (k == 0 ? -1.7f : 1.7f), 2.1f, 0f);
            r.Part(Rig.Box(0.7f, 0.14f, 0.05f), Toon.Glow("#ffb347", 2.4f), body, 0f, 4.4f, 0.75f);
            r.Arms = new ArmRig[0];
            return r;
        }

        static Rig Generic(Color c)
        {
            Rig r = Humanoid.Build(new Look { Skin = "#c9b8a8", Shirt = c.ToHtml(false), Pants = "#2a2030", Scale = 2.2f, Hair = "spiky", HairColor = "#1a1420", Angry = true, Eyes = "#c0392b" });
            Crown(r, r.Head.N);
            Gear.Apply(r, "arm_chain", "clk_mage");
            r.Hand.AddChild(Gear.Weapon("Greatsword"));
            return r;
        }

        public static Rig For(string dungeonId)
        {
            Rig r;
            switch (dungeonId)
            {
                case "dng_valtena_catacombs":   // Rei Esqueleto
                    r = Humanoid.Build(new Look { Skin = "#ebe4d2", Shirt = "#ebe4d2", Bones = true, EyeGlow = "#7fd0ff", Scale = 2.1f });
                    Crown(r, r.Head.N);
                    r.Hand.AddChild(Gear.Weapon("Greatsword"));
                    Gear.Apply(r, null, "clk_mystic");
                    return r;
                case "dng_valtena_mine":        // Golem de cristal
                {
                    r = new Rig { Kind = "float" };
                    Node3D root = new Node3D { Name = "Model" }, body = new Node3D();
                    root.AddChild(body); r.Root = root; r.Body = new Pv { N = body }; r.Chest = new Pv { N = body };
                    Material rock = M("#6a6f5e", 0.3f), cr = Toon.Glow("#8fffb0", 2.2f);
                    r.Part(Rig.Facet(1.3f, 6, 3), rock, body, 0f, 2.4f, 0f).Scale = new Vector3(1.2f, 1f, 0.9f);
                    r.Part(Rig.Facet(0.6f, 6, 3), rock, body, 0f, 3.8f, 0.2f);
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        r.Part(Rig.Facet(0.55f, 6, 3), rock, body, s * 1.6f, 2.6f, 0f);
                        r.Part(Rig.Facet(0.5f, 6, 3), rock, body, s * 1.8f, 1.6f, 0.2f);
                        r.Part(Rig.Facet(0.55f, 6, 3), rock, body, s * 0.6f, 0.6f, 0f);
                    }
                    for (int i = 0; i < 7; i++)
                    {
                        MeshInstance3D c = r.Part(Rig.Gem(0.25f), cr, body, (i % 3 - 1) * 0.6f, 3f + (i % 2) * 0.5f, -0.6f - (i % 2) * 0.2f);
                        c.Scale = new Vector3(1f, 2f, 1f); Rig.Rot(c, 0f, 0f, (i - 3) * 0.2f);
                    }
                    for (int k = 0; k < 2; k++) r.Part(Rig.Sph(0.1f, 8, 6), cr, body, (k == 0 ? -1f : 1f) * 0.22f, 3.85f, 0.72f);
                    r.Arms = new ArmRig[0];
                    return r;
                }
                case "dng_valtena_crypt":       // Espectro-mor com cajado rúnico
                {
                    r = Creatures.Wraith("#4a5a7a", "#9ff0ff");
                    r.Root.Scale = new Vector3(2f, 2f, 2f);
                    Node3D st = Gear.Weapon("Staff", "wpn_rune_staff");
                    st.Position = new Vector3(0.7f, 0.4f, 0.2f);
                    r.Root.AddChild(st);
                    return r;
                }
                case "dng_lunaris_roots":       // Fera de espinhos gigante
                    return Creatures.Quadruped(new Creatures.QuadLook { Color = "#3a5a2a", Dark = "#1a2a10", Eyes = "#ffe04a", Spikes = true, Horns = true, Scale = 2.6f });
                case "dng_lunaris_sanctum":     // Guardião de armadura
                    r = Humanoid.Build(new Look { Skin = "#f0e2d0", Shirt = "#d7e6e2", Pants = "#8fa7a0", Boots = "#6a7a76", Scale = 2.2f, Hair = "long", HairColor = "#e9e0b0", EyeGlow = "#7fffe0" });
                    Gear.Apply(r, "arm_knight", "clk_mage");
                    r.Hand.AddChild(Gear.Weapon("Greatsword"));
                    return r;
                case "dng_lunaris_abyss":       // Fera do abismo alada
                {
                    r = Creatures.Quadruped(new Creatures.QuadLook { Color = "#2a1f4a", Dark = "#120a24", Eyes = "#c38bff", Horns = true, Scale = 2.4f });
                    Material wm = M("#3a2a6a", 0.4f, 0f, false, true);
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        MeshInstance3D w = r.Part(MeshLib.BatWing(), wm, r.Body.N, s * 0.25f, 1.15f, 0.1f);
                        w.Scale = new Vector3(s * 1.5f, 1.5f, 1.5f); Rig.Rot(w, 0f, s * 0.3f, 0f);
                    }
                    return r;
                }
            }
            return null;
        }
    }
}
