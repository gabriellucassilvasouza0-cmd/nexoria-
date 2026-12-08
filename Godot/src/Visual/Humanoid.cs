using System;
using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    public sealed class Look
    {
        public string Skin = "#f0c4a0", Shirt = "#3f6fb5", Pants = "#3a3440", Boots = "#4a3426", Hair, HairColor = "#2a1d15", Eyes = "#4a3424",
            EyeGlow, Trim = "#e8dcc0", Belt = "#2b1f18", Mouth, Skirt;
        public float Scale = 1f, Hunch = 0f;
        public bool Bones, Female, Angry, NoFace;
    }

    /// <summary>Construção do humanoide articulado (porte do models.js, com rosto, cabelo e sombreamento de anime mais ricos).</summary>
    public static class Humanoid
    {
        // atalhos de material: contorno só nas peças grandes (a segunda passada dobra o desenho, então não vale nas miúdas)
        public static Material Skin(string c) { return Toon.Mat(c, 0.22f, 0f, true); }
        public static Material Cloth(string c, bool two = false) { return Toon.Mat(c, 0.32f, 0f, true, two); }
        public static Material Small(string c) { return Toon.Mat(c, 0.18f); }
        public static Material Hair(string c) { return Toon.Mat(c, 0.38f, 0.55f, true); }
        public static Material Metal(string c) { return Toon.Mat(c, 0.45f, 0.9f, true); }

        public static Rig Build(Look o)
        {
            Rig r = new Rig { Kind = "biped", Fem = o.Female };
            Node3D root = new Node3D { Name = "Model" };
            Node3D bodyN = new Node3D { Name = "Body" };
            root.AddChild(bodyN);
            r.Root = root; r.Body = new Pv { N = bodyN };
            Material skin = Skin(o.Skin), shirt = Cloth(o.Shirt), pants = Cloth(o.Pants), boots = Cloth(o.Boots);
            bool fem = o.Female;
            float thin = o.Bones ? 0.55f : fem ? 0.86f : 1.06f;

            // pernas: quadril -> coxa -> joelho -> canela -> bota
            List<Leg> legs = new List<Leg>();
            for (int si = 0; si < 2; si++)
            {
                float s = si == 0 ? -1f : 1f;
                Pv hip = r.Pivot(bodyN, s * (fem ? 0.115f : 0.13f), 0.94f, 0f);
                r.Part(Rig.Cap(0.1f * thin, 0.3f), o.Bones ? skin : pants, hip.N, 0f, -0.22f, 0f);
                Pv knee = r.Pivot(hip.N, 0f, -0.44f, 0f);
                r.Part(Rig.Cap(0.085f * thin, 0.28f), o.Bones ? skin : pants, knee.N, 0f, -0.19f, 0f);
                if (!o.Bones)
                {
                    r.Part(Rig.Box(0.17f, 0.13f, 0.3f), boots, knee.N, 0f, -0.42f, 0.04f);
                    r.Part(Rig.Box(0.175f, 0.05f, 0.31f), Small("#d9c8a6"), knee.N, 0f, -0.485f, 0.04f, true);   // sola clara
                }
                legs.Add(new Leg { Hip = hip, Knee = knee, Side = (int)s });
            }
            r.Legs = legs.ToArray();
            MeshInstance3D pelvis = r.Part(Rig.Sph(0.2f, 12, 8), o.Bones ? skin : pants, bodyN, 0f, 0.98f, 0f);
            pelvis.Scale = new Vector3(fem ? 1.12f : 1f, 0.62f, 0.72f);
            if (o.Skirt != null) r.Part(Rig.Tube(0.2f, 0.33f, 0.36f, 18), Cloth(o.Skirt, true), bodyN, 0f, 0.82f, 0f);

            // tronco (peito mais largo que a cintura) + cinto
            Pv chest = r.Pivot(bodyN, 0f, 1.08f, 0f);
            r.Chest = chest;
            if (o.Bones)
            {
                r.Part(Rig.Cyl(0.035f, 0.035f, 0.45f, 6), skin, chest.N, 0f, 0.2f, -0.02f);
                for (int i = 0; i < 4; i++)
                {
                    MeshInstance3D rib = r.Part(Rig.Ring(0.15f - i * 0.012f, 0.018f), skin, chest.N, 0f, 0.12f + i * 0.09f, 0.02f);
                    rib.Scale = new Vector3(1f, 1f, 0.7f);
                }
            }
            else
            {
                MeshInstance3D t = r.Part(Rig.Cap(0.2f, 0.28f), shirt, chest.N, 0f, 0.2f, 0f);
                if (fem)
                {
                    t.Scale = new Vector3(1.1f, 0.96f, 0.8f);
                    for (int k = 0; k < 2; k++)
                    {
                        float s2 = k == 0 ? -1f : 1f;
                        MeshInstance3D b = r.Part(Rig.Sph(0.085f, 10, 8), shirt, chest.N, s2 * 0.075f, 0.27f, 0.11f);
                        b.Scale = new Vector3(1f, 0.9f, 0.85f);
                    }
                }
                else t.Scale = new Vector3(1.4f, 1.02f, 0.9f);
                Rig.Rot(r.Part(Rig.Ring(0.1f, 0.025f), Small(o.Trim), chest.N, 0f, 0.47f, 0.01f), 0.25f, 0f, 0f);   // gola
                r.Part(Rig.Box(0.4f, 0.06f, 0.27f), Cloth(o.Belt), chest.N, 0f, -0.04f, 0f);
                r.Part(Rig.Box(0.07f, 0.05f, 0.02f), Metal("#d8b45a"), chest.N, 0f, -0.04f, 0.14f, true);
                // prega de tecido: faixa clara diagonal no peito, quebra o "boneco liso"
                MeshInstance3D sash = r.Part(Rig.Box(0.07f, 0.52f, 0.02f), Small(o.Trim), chest.N, 0.04f, 0.22f, 0.185f, true);
                Rig.Rot(sash, 0f, 0f, 0.5f);
            }

            // braços: ombro -> braço -> cotovelo -> antebraço -> mão (a arma vai na mão direita)
            List<ArmRig> arms = new List<ArmRig>();
            for (int si = 0; si < 2; si++)
            {
                float s = si == 0 ? -1f : 1f;
                Pv sh = r.Pivot(chest.N, s * (fem ? 0.245f : 0.3f), 0.4f, 0f);
                sh.E = new Vector3(0f, 0f, s * 0.12f); sh.Apply();
                r.Part(Rig.Cap(0.072f * thin, 0.22f), o.Bones ? skin : shirt, sh.N, 0f, -0.16f, 0f);
                Pv el = r.Pivot(sh.N, 0f, -0.33f, 0f);
                r.Part(Rig.Cap(0.062f * thin, 0.2f), skin, el.N, 0f, -0.13f, 0f);
                r.Part(Rig.Sph(0.07f, 8, 6), skin, el.N, 0f, -0.29f, 0.01f);
                Pv hand = r.Pivot(el.N, 0f, -0.31f, 0.06f);
                arms.Add(new ArmRig { Sh = sh, El = el, Hand = hand.N });
            }
            r.Arms = arms.ToArray();

            // pescoço e cabeça
            r.Part(Rig.Cyl(0.06f, 0.07f, 0.14f, 8), skin, chest.N, 0f, 0.5f, 0f);
            Pv head = r.Pivot(chest.N, 0f, 0.7f, 0.01f);
            r.Head = head;
            head.N.Scale = Vector3.One * 1.16f;   // cabeça maior: proporção de anime
            MeshInstance3D skull = r.Part(Rig.Sph(0.21f, 20, 14), skin, head.N);
            skull.Scale = new Vector3(fem ? 0.92f : 0.97f, 1.06f, 0.98f);
            r.Part(Rig.Box(0.2f, 0.08f, 0.14f), skin, head.N, 0f, -0.13f, 0.04f);   // queixo
            if (!o.NoFace) Face(r, head.N, o, fem);
            if (o.Hair != null) Hairdo(r, head.N, o.Hair, Hair(o.HairColor), o.HairColor, fem);

            r.Hunch = o.Hunch;
            r.Chest.E = new Vector3(r.Hunch, 0f, 0f); r.Chest.Apply();
            root.Scale = new Vector3(o.Scale, o.Scale, o.Scale);
            return r;
        }

        // ---------------- rosto estilo anime ----------------
        static void Face(Rig r, Node3D head, Look o, bool fem)
        {
            Material eyeC = o.EyeGlow != null ? (Material)Toon.Glow(o.EyeGlow) : Small(o.Eyes);
            Material dark = Small("#1a1210");
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                if (o.Bones)
                {
                    r.Part(Rig.Sph(0.05f, 8, 6), Small("#1b1512"), head, s * 0.075f, 0.02f, 0.16f);
                    if (o.EyeGlow != null) r.Part(Rig.Sph(0.02f, 6, 4), eyeC, head, s * 0.075f, 0.02f, 0.19f);
                    continue;
                }
                float er = fem ? 0.062f : 0.054f;
                if (o.EyeGlow == null)
                {
                    r.Part(Rig.Sph(er, 12, 8), Small("#ffffff"), head, s * 0.078f, 0.012f, 0.165f).Scale = new Vector3(1f, 1.3f, 0.45f);
                    // sombra da pálpebra sobre o branco: dá o olhar "pesado" do anime
                    r.Part(Rig.Sph(er * 0.98f, 10, 6), Small("#dccbc4"), head, s * 0.078f, 0.04f, 0.168f, true).Scale = new Vector3(1f, 0.45f, 0.4f);
                    // íris em camadas: anel escuro, cor, pupila
                    float ir = o.EyeGlow == null ? (fem ? 0.044f : 0.038f) : 0.036f;
                    r.Part(Rig.Sph(ir * 1.12f, 10, 8), Small("#1a1210"), head, s * 0.078f, 0.006f, 0.188f).Scale = new Vector3(1f, 1.38f, 0.45f);
                    r.Part(Rig.Sph(ir, 10, 8), eyeC, head, s * 0.078f, 0.004f, 0.191f).Scale = new Vector3(1f, 1.32f, 0.45f);
                    r.Part(Rig.Sph(ir * 0.46f, 6, 5), dark, head, s * 0.078f, 0.006f, 0.198f, true).Scale = new Vector3(1f, 1.3f, 0.4f);
                    r.Part(Rig.Sph(0.011f, 5, 4), Toon.Glow("#ffffff", 2f), head, s * 0.067f, 0.03f, 0.203f, true);   // brilho grande
                    r.Part(Rig.Sph(0.006f, 4, 4), Toon.Glow("#ffffff", 2f), head, s * 0.09f, -0.012f, 0.203f, true);  // brilho pequeno
                    // cílios: linha grossa em cima; nas mulheres sobe na ponta externa
                    float lw = fem ? 0.1f : 0.085f;
                    Rig.Rot(r.Part(Rig.Box(lw, fem ? 0.022f : 0.016f, 0.02f), dark, head, s * 0.082f, 0.075f, 0.186f, true), 0f, 0f, s * (fem ? -0.28f : -0.12f));
                    if (fem) Rig.Rot(r.Part(Rig.Box(0.03f, 0.014f, 0.02f), dark, head, s * 0.128f, 0.088f, 0.18f, true), 0f, 0f, s * -0.7f);
                    // bochecha corada
                    Color sk = Color.FromHtml(o.Skin); Color bl = sk.Lerp(new Color(0.96f, 0.5f, 0.52f), 0.35f);
                    r.Part(Rig.Sph(0.032f, 6, 5), Toon.Mat(bl, 0.1f), head, s * 0.125f, -0.05f, 0.155f, true).Scale = new Vector3(1.5f, 0.7f, 0.3f);
                }
                else
                {
                    r.Part(Rig.Sph(0.04f, 8, 6), eyeC, head, s * 0.078f, 0.006f, 0.19f).Scale = new Vector3(1f, 1.35f, 0.45f);
                }
                MeshInstance3D brow = r.Part(Rig.Box(0.075f, 0.014f, 0.02f), Small(o.HairColor), head, s * 0.078f, 0.1f, 0.172f, true);
                Rig.Rot(brow, 0f, 0f, s * (o.Angry ? 0.35f : -0.08f));
            }
            if (!o.Bones)
            {
                Rig.Rot(r.Part(Rig.Cone(0.022f, 0.06f, 5), Skin(o.Skin), head, 0f, -0.035f, 0.2f, true), Mathf.Pi / 2f, 0f, 0f);
                r.Part(Rig.Box(fem ? 0.06f : 0.07f, fem ? 0.02f : 0.012f, 0.012f), Small(o.Mouth ?? (fem ? "#c4505e" : "#8a4a40")), head, 0f, -0.105f, 0.178f, true);
            }
            else r.Part(Rig.Box(0.12f, 0.03f, 0.02f), Small("#2a2520"), head, 0f, -0.12f, 0.16f);
        }

        // ---------------- cabelos: curto, longo, espetado, rabo de cavalo, coque ----------------
        static void Hairdo(Rig r, Node3D head, string style, Material m, string hex, bool fem)
        {
            MeshInstance3D cap = r.Part(Rig.Dome(0.222f, 18, 9), m, head, 0f, 0.02f, -0.01f);
            cap.Scale = new Vector3(1f, 1.08f, 1f);
            Rig.Rot(cap, -0.25f, 0f, 0f);
            for (int i = -2; i <= 2; i++)   // franja
            {
                MeshInstance3D b = r.Part(Rig.Cone(0.05f, 0.14f, 4), m, head, i * 0.06f, 0.12f, 0.17f);
                Rig.Rot(b, Mathf.Pi - 0.5f, 0f, i * 0.15f);
            }
            if (style != "spiky" && style != "bun")
            {
                // mechas que emolduram o rosto (marca do visual anime)
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1f : 1f;
                    Rig.Rot(r.Part(Rig.Cap(0.032f, 0.2f), m, head, s * 0.178f, -0.03f, 0.1f), 0.06f, 0f, s * 0.1f);
                }
                // ahoge: fio que escapa do topo
                Rig.Rot(r.Part(Rig.Cone(0.022f, 0.16f, 4), m, head, 0.02f, 0.255f, 0.03f, true), 0.5f, 0f, -0.35f);
            }
            if (style == "long")
            {
                MeshInstance3D back = r.Part(Rig.Sph(0.215f, 14, 10), m, head, 0f, -0.06f, -0.06f);
                back.Scale = new Vector3(1.02f, 1.35f, 0.85f);
                for (int i = -2; i <= 2; i++) Rig.Rot(r.Part(Rig.Cap(0.055f, 0.28f), m, head, i * 0.075f, -0.24f, -0.1f - Mathf.Abs(i) * 0.01f), 0.15f, 0f, 0f);
                for (int k = 0; k < 2; k++) { float s = k == 0 ? -1f : 1f; Rig.Rot(r.Part(Rig.Cap(0.05f, 0.22f), m, head, s * 0.19f, -0.1f, 0.04f), 0f, 0f, s * 0.08f); }
            }
            if (style == "pony")
            {
                r.Part(Rig.Sph(0.07f, 8, 6), m, head, 0f, 0.06f, -0.22f);
                Rig.Rot(r.Part(Rig.Cap(0.06f, 0.32f), m, head, 0f, -0.16f, -0.27f), 0.25f, 0f, 0f);
                r.Part(Rig.Ring(0.05f, 0.014f), Small("#e0405a"), head, 0f, 0.06f, -0.2f, true);   // fita
            }
            if (style == "spiky")
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mathf.Pi * 2f;
                    Rig.Rot(r.Part(Rig.Cone(0.06f, 0.2f, 4), m, head, Mathf.Cos(a) * 0.12f, 0.17f, Mathf.Sin(a) * 0.12f - 0.02f), Mathf.Sin(a) * 0.7f, 0f, -Mathf.Cos(a) * 0.7f);
                }
            if (style == "bun") r.Part(Rig.Sph(0.09f, 10, 8), m, head, 0f, 0.2f, -0.12f);
        }
    }
}
