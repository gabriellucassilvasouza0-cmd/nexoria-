using System;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Monstros e inimigos humanoides (porte do models.js).</summary>
    public static class Creatures
    {
        static Material M(string c, float rim = 0.3f, float spec = 0f, bool outline = true, bool two = false) { return Toon.Mat(c, rim, spec, outline, two); }

        public sealed class QuadLook { public string Color, Dark = "#2b2622", Eyes = "#ffd24a"; public bool Spikes, Horns; public float Scale = 1f; }

        public static Rig Quadruped(QuadLook o)
        {
            Rig r = new Rig { Kind = "quad" };
            Node3D root = new Node3D { Name = "Model" }, body = new Node3D();
            root.AddChild(body); r.Root = root; r.Body = new Pv { N = body };
            Material fur = M(o.Color, 0.34f, 0f, true), dark = M(o.Dark);
            MeshInstance3D torso = r.Part(Rig.Cap(0.32f, 0.9f), fur, body, 0f, 0.82f, 0f);
            Rig.Rot(torso, Mathf.Pi / 2f, 0f, 0f); torso.Scale = new Vector3(1f, 1f, 0.9f);
            r.Part(Rig.Sph(0.36f, 14, 10), fur, body, 0f, 0.88f, 0.42f);   // peito
            Pv neck = r.Pivot(body, 0f, 1.0f, 0.62f);
            Pv head = r.Pivot(neck.N, 0f, 0.12f, 0.2f);
            r.Head = head;
            r.Part(Rig.Sph(0.24f, 14, 10), fur, head.N);
            Rig.Rot(r.Part(Rig.Cone(0.13f, 0.36f, 8), fur, head.N, 0f, -0.05f, 0.27f), Mathf.Pi / 2f, 0f, 0f);
            r.Part(Rig.Sph(0.05f, 6, 6), dark, head.N, 0f, -0.04f, 0.45f, true);
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                Rig.Rot(r.Part(Rig.Cone(0.07f, 0.2f, 4), fur, head.N, s * 0.13f, 0.22f, -0.04f), 0f, 0f, -s * 0.25f);
                r.Part(Rig.Sph(0.04f, 6, 6), Toon.Glow(o.Eyes, 2f), head.N, s * 0.1f, 0.06f, 0.18f, true);
            }
            if (o.Horns)
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1f : 1f;
                    Rig.Rot(r.Part(Rig.Cone(0.06f, 0.35f, 5), M("#e8dcc0", 0.4f, 0.5f), head.N, s * 0.15f, 0.2f, 0.02f), -0.6f, 0f, -s * 0.5f);
                }
            // pernas: (-x,+z) (+x,+z) (-x,-z) (+x,-z)
            float[][] pos = { new[] { -1f, 1f }, new[] { 1f, 1f }, new[] { -1f, -1f }, new[] { 1f, -1f } };
            System.Collections.Generic.List<Leg> legs = new System.Collections.Generic.List<Leg>();
            foreach (float[] pp in pos)
            {
                float sx = pp[0], sz = pp[1];
                Pv hip = r.Pivot(body, sx * 0.2f, 0.72f, sz * 0.4f);
                r.Part(Rig.Cap(0.085f, 0.26f), fur, hip.N, 0f, -0.17f, 0f);
                Pv knee = r.Pivot(hip.N, 0f, -0.36f, 0f);
                r.Part(Rig.Cap(0.065f, 0.24f), fur, knee.N, 0f, -0.14f, sz > 0f ? 0.02f : -0.02f);
                r.Part(Rig.Sph(0.08f, 8, 6), dark, knee.N, 0f, -0.3f, 0.04f);
                legs.Add(new Leg { Hip = hip, Knee = knee, Sz = sz });
            }
            r.Legs = legs.ToArray();
            Pv tail = r.Pivot(body, 0f, 0.92f, -0.55f);
            Rig.Rot(r.Part(Rig.Cap(0.07f, 0.45f), fur, tail.N, 0f, 0.05f, -0.25f), -0.9f, 0f, 0f);
            r.Tail = tail;
            if (o.Spikes)
                for (int i = 0; i < 7; i++)
                    Rig.Rot(r.Part(Rig.Cone(0.09f, 0.42f, 5), M("#c9a46b", 0.4f, 0.4f), body, i % 2 == 1 ? 0.12f : -0.12f, 1.15f, -0.5f + i * 0.17f), -0.4f, 0f, 0f);
            r.Chest = new Pv { N = body }; // não usado por quadrúpedes, evita nulos
            root.Scale = new Vector3(o.Scale, o.Scale, o.Scale);
            return r;
        }

        public static Rig Spider(string color)
        {
            Rig r = new Rig { Kind = "spider" };
            Node3D root = new Node3D { Name = "Model" }, body = new Node3D();
            root.AddChild(body); r.Root = root; r.Body = new Pv { N = body };
            Material m = M(color, 0.4f, 0.3f), mark = M("#b8322e");
            r.Part(Rig.Sph(0.55f, 16, 12), m, body, 0f, 0.85f, -0.45f).Scale = new Vector3(1f, 0.85f, 1.15f);
            Rig.Rot(r.Part(Rig.Box(0.12f, 0.05f, 0.6f), mark, body, 0f, 1.3f, -0.45f), 0.15f, 0f, 0f);
            r.Part(Rig.Sph(0.3f, 14, 10), m, body, 0f, 0.72f, 0.25f);
            for (int i = 0; i < 6; i++)
                r.Part(Rig.Sph(i < 2 ? 0.055f : 0.035f, 6, 6), Toon.Glow("#ff3b3b", 2f), body, (i % 2 == 1 ? 1f : -1f) * (0.06f + (i / 2) * 0.05f), 0.86f - (i / 2) * 0.04f, 0.5f - (i / 2) * 0.03f, true);
            for (int k = 0; k < 2; k++)
                Rig.Rot(r.Part(Rig.Cone(0.035f, 0.18f, 4), M("#e8e0d0"), body, (k == 0 ? -1f : 1f) * 0.07f, 0.56f, 0.5f), Mathf.Pi - 0.3f, 0f, 0f);
            System.Collections.Generic.List<Leg> legs = new System.Collections.Generic.List<Leg>();
            for (int i = 0; i < 8; i++)
            {
                float s = i < 4 ? -1f : 1f; int k = i % 4;
                Pv hip = r.Pivot(body, s * 0.22f, 0.78f, 0.4f - k * 0.2f);
                hip.E = new Vector3(0f, s * (-0.6f + k * 0.4f), 0f); hip.Apply();
                Rig.Rot(r.Part(Rig.Cap(0.04f, 0.5f), m, hip.N, s * 0.3f, 0.18f, 0f), 0f, 0f, -s * 1.0f);
                Rig.Rot(r.Part(Rig.Cap(0.035f, 0.6f), m, hip.N, s * 0.68f, -0.25f, 0f), 0f, 0f, s * 0.45f);
                legs.Add(new Leg { Hip = hip, Knee = hip, Side = (int)s, K = k });
            }
            r.Legs = legs.ToArray();
            r.Chest = new Pv { N = body };
            return r;
        }

        /// <summary>Espectro: manto afunilado, capuz vazio com olhos que brilham e braços de pano. Translúcido (único caso com alfa).</summary>
        public static Rig Wraith(string color, string eyes)
        {
            Rig r = new Rig { Kind = "float", Phase = (float)GD.Randf() * 6f };
            Node3D root = new Node3D { Name = "Model" }, body = new Node3D();
            root.AddChild(body); r.Root = root; r.Body = new Pv { N = body };
            Color c = Color.FromHtml(color); c.A = 0.85f;
            Material m = Toon.Mat(c, 0.55f, 0f, false, true);
            r.Part(Rig.Tube(0.62f, 0.03f, 1.9f, 16), m, body, 0f, 1.15f, 0f);
            for (int i = 0; i < 5; i++)   // farrapos da barra
            {
                float a = i / 5f * Mathf.Pi * 2f;
                Rig.Rot(r.Part(Rig.Cone(0.07f, 0.4f, 4), m, body, Mathf.Cos(a) * 0.06f, 0.12f, Mathf.Sin(a) * 0.06f), Mathf.Sin(a) * 0.35f, 0f, -Mathf.Cos(a) * 0.35f);
            }
            MeshInstance3D hood = r.Part(Rig.Dome(0.34f, 16, 8), m, body, 0f, 2.1f, 0f);
            Rig.Rot(hood, -0.35f, 0f, 0f);
            r.Part(Rig.Sph(0.24f, 12, 8), M("#07060a", 0.1f, 0f, false), body, 0f, 2.03f, 0.08f);
            for (int k = 0; k < 2; k++) r.Part(Rig.Sph(0.045f, 6, 6), Toon.Glow(eyes, 2.4f), body, (k == 0 ? -1f : 1f) * 0.08f, 2.06f, 0.28f);
            System.Collections.Generic.List<ArmRig> arms = new System.Collections.Generic.List<ArmRig>();
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                Pv p = r.Pivot(body, s * 0.38f, 1.7f, 0.05f);
                Rig.Rot(r.Part(Rig.Tube(0.02f, 0.12f, 0.75f, 8), m, p.N, 0f, -0.32f, 0.05f), Mathf.Pi, 0f, 0f);
                p.E = new Vector3(0f, 0f, s * 0.4f); p.Apply();
                arms.Add(new ArmRig { Sh = p, El = p, Hand = p.N });
            }
            r.Arms = arms.ToArray();
            r.Chest = new Pv { N = body };
            return r;
        }

        static MeshInstance3D Cap(Rig r, Node3D head, string color, float rad, float yOff, float rx)
        {
            MeshInstance3D hood = r.Part(Rig.Dome(rad, 16, 8), M(color), head, 0f, yOff, -0.02f);
            Rig.Rot(hood, rx, 0f, 0f);
            return hood;
        }

        /// <summary>Inimigos de campo pelo id usado no Core (bandit, wolf, skeleton...). Retorna null se o id não tem modelo.</summary>
        public static Rig Enemy(string kind)
        {
            Rig r; Node3D head;
            switch (kind)
            {
                case "bandit":
                    r = Humanoid.Build(new Look { Skin = "#d9a27e", Shirt = "#7a4b3a", Pants = "#3b2e26", Hair = "short", HairColor = "#2b1d14", Angry = true });
                    head = r.Head.N;
                    Cap(r, head, "#3d2f2a", 0.23f, 0.02f, -0.3f);
                    r.Part(Rig.Box(0.3f, 0.1f, 0.05f), M("#2a2220"), head, 0f, -0.08f, 0.17f, true);   // pano no rosto
                    return r;
                case "raider":
                    r = Humanoid.Build(new Look { Skin = "#c98d6b", Shirt = "#b86a2b", Pants = "#4a2f20", Hair = "spiky", HairColor = "#6a2a1a", Angry = true });
                    r.Part(Rig.Ring(0.205f, 0.03f), M("#7a1f1f"), r.Head.N, 0f, 0.08f, 0f);
                    for (int k = 0; k < 2; k++) r.Part(Rig.Sph(0.11f, 8, 6), Humanoid.Metal("#5a5f66"), r.Arms[k].Sh.N, 0f, 0.02f, 0f);
                    return r;
                case "brute":
                    r = Humanoid.Build(new Look { Skin = "#8f6b4f", Shirt = "#6b4a2e", Pants = "#3a2a1c", Scale = 1.4f, Hunch = 0.2f, Angry = true, Eyes = "#2a1a10" });
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.025f, 0.09f, 4), M("#f4ead2"), r.Head.N, s * 0.06f, -0.12f, 0.17f), Mathf.Pi, 0f, 0f);
                        Rig.Rot(r.Part(Rig.Cone(0.06f, 0.22f, 5), Humanoid.Metal("#c9c2b0"), r.Arms[k].Sh.N, 0f, 0.1f, 0f), 0f, 0f, -s * 0.6f);
                    }
                    return r;
                case "skeleton":
                    return Humanoid.Build(new Look { Skin = "#ebe4d2", Shirt = "#ebe4d2", Bones = true, EyeGlow = "#7fd0ff", Scale = 0.98f });
                case "ghoul":
                    return Humanoid.Build(new Look { Skin = "#8fa27a", Shirt = "#4f6a3e", Pants = "#3a4a2e", Hunch = 0.45f, EyeGlow = "#d4ff5a", Hair = "long", HairColor = "#3a3a2a" });
                case "sentinel":
                    r = Humanoid.Build(new Look { Skin = "#f0e2d0", Shirt = "#d7e6e2", Pants = "#8fa7a0", Boots = "#6a7a76", Scale = 1.1f, Hair = "long", HairColor = "#e9e0b0", Eyes = "#2f8f7f" });
                    Rig.Rot(r.Part(Rig.Dome(0.228f, 16, 8), Humanoid.Metal("#bcd0cc"), r.Head.N, 0f, 0.03f, 0f), -0.15f, 0f, 0f);
                    Rig.Rot(r.Part(Rig.Box(0.7f, 1.1f, 0.012f), M("#2f7f78", 0.4f, 0f, false, true), r.Chest.N, 0f, 0f, -0.19f), 0.1f, 0f, 0f);   // estandarte nas costas
                    return r;
                case "giant_orc":
                    r = Humanoid.Build(new Look { Skin = "#6f9a4a", Shirt = "#5a3a22", Pants = "#3a2a1c", Boots = "#2a1c12", Hair = "pony", HairColor = "#1d1a16", Eyes = "#ffcf3a", Angry = true, Scale = 3f, Hunch = 0.15f, Belt = "#7a1f1f" });
                    for (int k = 0; k < 2; k++)
                    {
                        float s = k == 0 ? -1f : 1f;
                        Rig.Rot(r.Part(Rig.Cone(0.03f, 0.11f, 4), M("#f4ead2"), r.Head.N, s * 0.07f, -0.12f, 0.17f), Mathf.Pi, 0f, 0f);
                        r.Part(Rig.Sph(0.13f, 8, 6), Humanoid.Metal("#4a4f56"), r.Arms[k].Sh.N, 0f, 0.03f, 0f).Scale = new Vector3(1.3f, 0.8f, 1.3f);
                    }
                    return r;
                case "wolf": return Quadruped(new QuadLook { Color = "#6d6a66", Dark = "#2b2622", Eyes = "#ffd24a" });
                case "thorn_beast": return Quadruped(new QuadLook { Color = "#3f6b3a", Dark = "#1f2f1a", Eyes = "#ff6a2a", Spikes = true, Horns = true, Scale = 1.35f });
                case "forest_spider": return Spider("#2c2a33");
                case "wraith": return Wraith("#9fb4c8", "#e8fbff");
                case "shade": return Wraith("#3a2f5c", "#c38bff");
            }
            return null;
        }
    }
}
