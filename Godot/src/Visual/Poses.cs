using System;
using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>
    /// Pose de luta. A0/A1 = braço [ombro.x, ombro.y, ombro.z, cotovelo.x]; L0/L1 = perna [quadril.x, quadril.z, joelho.x];
    /// Cy = giro do tronco, By = giro do corpo inteiro, Lean = inclinação do tronco. Membro 0 fica em -x, membro 1 em +x.
    /// Sinais: ombro/quadril.x negativo = para frente; cotovelo negativo = dobra para cima; joelho positivo = dobra para trás.
    /// </summary>
    public sealed class Pose
    {
        public float[] A0, A1, L0, L1;
        public float Cy, By, Lean;

        public Pose Clone()
        {
            return new Pose { A0 = (float[])A0.Clone(), A1 = (float[])A1.Clone(), L0 = (float[])L0.Clone(), L1 = (float[])L1.Clone(), Cy = Cy, By = By, Lean = Lean };
        }

        public static Pose Lerp(Pose a, Pose b, float k)
        {
            Pose o = a.Clone();
            for (int j = 0; j < 4; j++) { o.A0[j] = a.A0[j] + (b.A0[j] - a.A0[j]) * k; o.A1[j] = a.A1[j] + (b.A1[j] - a.A1[j]) * k; }
            for (int j = 0; j < 3; j++) { o.L0[j] = a.L0[j] + (b.L0[j] - a.L0[j]) * k; o.L1[j] = a.L1[j] + (b.L1[j] - a.L1[j]) * k; }
            o.Cy = a.Cy + (b.Cy - a.Cy) * k; o.By = a.By + (b.By - a.By) * k; o.Lean = a.Lean + (b.Lean - a.Lean) * k;
            return o;
        }
    }

    /// <summary>Alterações parciais de uma pose (o que não é informado vem da guarda).</summary>
    public sealed class Part
    {
        public float[] A0, A1, L0, L1;
        public float? Cy, By, Lean;
        public Part Arm(int i, float x, float y, float z, float e) { if (i == 0) A0 = new[] { x, y, z, e }; else A1 = new[] { x, y, z, e }; return this; }
        public Part Leg(int i, float h, float z, float k) { if (i == 0) L0 = new[] { h, z, k }; else L1 = new[] { h, z, k }; return this; }
        public Part C(float v) { Cy = v; return this; }
        public Part B(float v) { By = v; return this; }
        public Part Ln(float v) { Lean = v; return this; }
    }

    public sealed class StrikeKey { public float T; public Part P; public StrikeKey(float t, Part p) { T = t; P = p; } }

    public sealed class StrikeMove
    {
        public List<StrikeKey> Keys;
        public float T, Dur;
        public string Name;
        public bool Frozen;
    }

    public static class Poses
    {
        public static readonly Pose Guard = new Pose
        {
            A0 = new[] { -0.95f, 0.35f, -0.12f, -1.95f }, A1 = new[] { -0.85f, -0.35f, 0.12f, -1.9f },
            L0 = new[] { 0.18f, -0.06f, 0.25f }, L1 = new[] { -0.28f, 0.06f, 0.3f }, Cy = 0.15f, By = 0f, Lean = 0.1f
        };

        static float Sg(int i) { return i == 1 ? 1f : -1f; }
        static float In(int i) { return i == 1 ? -1f : 1f; }
        static Part P() { return new Part(); }
        static StrikeKey K(float t, Part p) { return new StrikeKey(t, p); }
        static StrikeKey[] A(params StrikeKey[] k) { return k; }

        /// <summary>Os golpes sem arma (versão web). Cada um é uma lista de quadros-chave de 0 a 1.</summary>
        public static StrikeKey[] Move(string name, int i)
        {
            int j = 1 - i;
            switch (name)
            {
                case "jab": return A(
                    K(0.3f, P().Arm(i, -1.15f, 0.1f * In(i), Sg(i) * 0.1f, -1.6f)),
                    K(0.5f, P().Arm(i, -1.58f, 0.12f * In(i), Sg(i) * 0.08f, -0.05f).C(-0.25f * Sg(i))));
                case "cross": return A(
                    K(0.32f, P().Arm(i, -0.9f, 0f, Sg(i) * 0.1f, -1.9f).C(0.35f * Sg(i))),
                    K(0.52f, P().Arm(i, -1.62f, 0.3f * In(i), Sg(i) * 0.05f, 0f).C(-0.55f * Sg(i)).B(-0.15f * Sg(i)).Leg(i, 0.35f, 0f, 0.6f)));
                case "hook": return A(
                    K(0.32f, P().Arm(i, -1.25f, -0.7f * In(i), Sg(i) * 0.5f, -1.45f).C(0.4f * Sg(i))),
                    K(0.52f, P().Arm(i, -1.35f, 0.95f * In(i), Sg(i) * 0.4f, -1.5f).C(-0.7f * Sg(i))));
                case "uppercut": return A(
                    K(0.32f, P().Arm(i, 0.15f, 0f, Sg(i) * 0.15f, -1.7f).Ln(0.3f).Leg(0, -0.1f, -0.05f, 0.7f).Leg(1, -0.4f, 0.05f, 0.8f)),
                    K(0.52f, P().Arm(i, -2.35f, 0.25f * In(i), Sg(i) * 0.1f, -1.35f).Ln(-0.15f).C(-0.3f * Sg(i))));
                case "elbow": return A(
                    K(0.3f, P().Arm(i, -1.0f, -0.45f * In(i), Sg(i) * 0.6f, -2.4f).C(0.45f * Sg(i))),
                    K(0.5f, P().Arm(i, -1.45f, 0.85f * In(i), Sg(i) * 0.7f, -2.55f).C(-0.75f * Sg(i))));
                case "palm": return A(
                    K(0.3f, P().Arm(i, -0.7f, 0f, Sg(i) * 0.2f, -2.0f).C(0.3f * Sg(i))),
                    K(0.5f, P().Arm(i, -1.5f, 0.2f * In(i), Sg(i) * 0.05f, -0.25f).C(-0.45f * Sg(i)).Ln(0.15f).Leg(i, 0.4f, 0f, 0.5f).Leg(j, -0.55f, 0f, 0.6f)));
                case "hammer": return A(
                    K(0.42f, P().Arm(0, -2.9f, 0.2f, -0.1f, -0.5f).Arm(1, -2.9f, -0.2f, 0.1f, -0.5f).Ln(-0.25f)),
                    K(0.6f, P().Arm(0, -0.7f, 0.35f, -0.05f, -0.2f).Arm(1, -0.7f, -0.35f, 0.05f, -0.2f).Ln(0.45f).Leg(0, -0.4f, -0.1f, 0.9f).Leg(1, 0.2f, 0.1f, 0.9f)));
                case "frontKick": return A(
                    K(0.32f, P().Leg(i, -1.45f, 0f, 1.9f).Ln(-0.05f)),
                    K(0.52f, P().Leg(i, -1.55f, 0f, 0.05f).Ln(-0.2f).Arm(0, -0.6f, 0.4f, -0.3f, -1.9f).Arm(1, -0.6f, -0.4f, 0.3f, -1.9f)));
                case "knee": return A(
                    K(0.3f, P().Leg(i, -0.9f, 0f, 1.7f).Arm(0, -1.4f, 0.5f, -0.1f, -1.6f).Arm(1, -1.4f, -0.5f, 0.1f, -1.6f)),
                    K(0.5f, P().Leg(i, -1.75f, 0f, 2.3f).Ln(-0.1f).Arm(0, -0.5f, 0.6f, -0.1f, -1.9f).Arm(1, -0.5f, -0.6f, 0.1f, -1.9f)));
                case "roundhouse": return A(
                    K(0.32f, P().Leg(i, -1.0f, Sg(i) * 0.9f, 1.8f).B(0.7f * In(i))),
                    K(0.52f, P().Leg(i, -0.55f, Sg(i) * 1.45f, 0.1f).B(1.25f * In(i)).Ln(-0.1f).C(0.3f * Sg(i))));
                case "sideKick": return A(
                    K(0.32f, P().Leg(i, -0.4f, Sg(i) * 1.0f, 2.0f).B(1.35f * In(i))),
                    K(0.52f, P().Leg(i, -0.1f, Sg(i) * 1.55f, 0f).B(1.5f * In(i)).Ln(-0.05f).C(0.2f * Sg(i))));
                case "axeKick": return A(
                    K(0.4f, P().Leg(i, -2.5f, Sg(i) * 0.15f, 0.05f).Ln(-0.25f).Arm(0, -0.4f, 0.3f, -0.5f, -1.2f).Arm(1, -0.4f, -0.3f, 0.5f, -1.2f)),
                    K(0.6f, P().Leg(i, -0.35f, 0f, 0f).Ln(0.25f)));
                case "spinKick": return A(
                    K(0.25f, P().B(2.4f * In(i)).Leg(i, -0.6f, Sg(i) * 0.8f, 1.6f)),
                    K(0.55f, P().B(5.2f * In(i)).Leg(i, -0.45f, Sg(i) * 1.5f, 0.05f).Ln(-0.1f)),
                    K(0.8f, P().B(6.283f * In(i))));
            }
            return A(K(0.5f, P()));
        }

        static readonly HashSet<string> Kicks = new HashSet<string> { "frontKick", "knee", "roundhouse", "sideKick", "axeKick", "spinKick" };

        /// <summary>Sequência do combo de cada estilo. Boxe: só socos. Os outros misturam socos e chutes.</summary>
        public static readonly Dictionary<string, KeyValuePair<string, int>[]> Combos = new Dictionary<string, KeyValuePair<string, int>[]>
        {
            { "boxe", C("jab", 1, "cross", 0, "hook", 1, "uppercut", 0) },
            { "karate", C("cross", 0, "frontKick", 1, "palm", 1, "sideKick", 0) },
            { "taekwondo", C("roundhouse", 1, "sideKick", 0, "axeKick", 1, "spinKick", 0) },
            { "muay_thai", C("jab", 1, "cross", 0, "elbow", 1, "knee", 0, "roundhouse", 0) },
            { "kung_fu", C("palm", 1, "palm", 0, "frontKick", 0, "hook", 1, "roundhouse", 1) },
            { "runic_fist", C("jab", 1, "palm", 0, "frontKick", 1, "uppercut", 0) },
            { "demonic", C("hammer", 0, "axeKick", 0, "uppercut", 1) },
            { "angelic", C("jab", 1, "jab", 0, "jab", 1, "cross", 0, "spinKick", 1) },
        };

        static KeyValuePair<string, int>[] C(params object[] kv)
        {
            KeyValuePair<string, int>[] r = new KeyValuePair<string, int>[kv.Length / 2];
            for (int n = 0; n < r.Length; n++) r[n] = new KeyValuePair<string, int>((string)kv[n * 2], (int)kv[n * 2 + 1]);
            return r;
        }

        /// <summary>Começa o próximo golpe do combo do estilo. speed = escala de duração (estilo lento = golpe mais longo).</summary>
        public static string Strike(Rig rig, string style, float speed = 1f)
        {
            KeyValuePair<string, int>[] list;
            if (style == null || !Combos.TryGetValue(style, out list)) list = Combos["boxe"];
            rig.ComboI = rig.Clock - rig.LastStrike < 1.6 ? (rig.ComboI + 1) % list.Length : 0;
            rig.LastStrike = rig.Clock;
            KeyValuePair<string, int> s = list[rig.ComboI];
            rig.Move = new StrikeMove
            {
                Keys = new List<StrikeKey>(Move(s.Key, s.Value)), T = 0f, Name = s.Key,
                Dur = (Kicks.Contains(s.Key) ? 0.42f : 0.3f) * Mathf.Clamp(speed, 0.5f, 1.6f)
            };
            rig.GuardT = 1.8f;
            return s.Key;
        }

        static float Ease(float x) { return x * x * (3f - 2f * x); }

        static Pose Full(Part p)
        {
            Pose o = Guard.Clone();
            if (p.A0 != null) o.A0 = p.A0; if (p.A1 != null) o.A1 = p.A1;
            if (p.L0 != null) o.L0 = p.L0; if (p.L1 != null) o.L1 = p.L1;
            if (p.Cy.HasValue) o.Cy = p.Cy.Value; if (p.By.HasValue) o.By = p.By.Value; if (p.Lean.HasValue) o.Lean = p.Lean.Value;
            return o;
        }

        static Pose MovePose(StrikeMove m)
        {
            float k = Mathf.Min(1f, m.T / m.Dur);
            List<KeyValuePair<float, Pose>> keys = new List<KeyValuePair<float, Pose>>();
            keys.Add(new KeyValuePair<float, Pose>(0f, Guard));
            foreach (StrikeKey sk in m.Keys) keys.Add(new KeyValuePair<float, Pose>(sk.T, Full(sk.P)));
            Pose last = keys[keys.Count - 1].Value;
            // segura o impacto um instante e volta à guarda
            keys.Add(new KeyValuePair<float, Pose>(Mathf.Min(0.95f, keys[keys.Count - 1].Key + 0.15f), last));
            keys.Add(new KeyValuePair<float, Pose>(1f, Guard));
            for (int i = 0; i < keys.Count - 1; i++)
            {
                float t0 = keys[i].Key, t1 = keys[i + 1].Key;
                if (k <= t1) return Pose.Lerp(keys[i].Value, keys[i + 1].Value, Ease((k - t0) / Mathf.Max(1e-4f, t1 - t0)));
            }
            return Guard;
        }

        /// <summary>Aplica uma pose às articulações misturando com o que já estava (w = peso, 0..1).</summary>
        public static void Apply(Rig rig, Pose p, float w)
        {
            for (int i = 0; i < rig.Arms.Length && i < 2; i++)
            {
                float[] v = i == 0 ? p.A0 : p.A1; ArmRig a = rig.Arms[i];
                a.Sh.E = new Vector3(Mix(a.Sh.E.X, v[0], w), Mix(a.Sh.E.Y, v[1], w), Mix(a.Sh.E.Z, v[2], w));
                a.El.E = new Vector3(Mix(a.El.E.X, v[3], w), a.El.E.Y, a.El.E.Z);
            }
            for (int i = 0; i < rig.Legs.Length && i < 2; i++)
            {
                float[] v = i == 0 ? p.L0 : p.L1; Leg l = rig.Legs[i];
                l.Hip.E = new Vector3(Mix(l.Hip.E.X, v[0], w), l.Hip.E.Y, Mix(l.Hip.E.Z, v[1], w));
                l.Knee.E = new Vector3(Mix(l.Knee.E.X, v[2], w), l.Knee.E.Y, l.Knee.E.Z);
            }
            rig.Chest.E = new Vector3(Mix(rig.Chest.E.X, rig.Hunch + p.Lean, w), Mix(rig.Chest.E.Y, p.Cy, w), rig.Chest.E.Z);
            rig.Body.E = new Vector3(rig.Body.E.X, Mix(rig.Body.E.Y, p.By, w), rig.Body.E.Z);
        }

        static float Mix(float cur, float v, float w) { return cur + (v - cur) * w; }

        // ---------------- animação por quadro ----------------
        /// <summary>Anda, respira, balança cauda/asas/capa e executa a guarda e o golpe atual. pos = posição no mundo.</summary>
        public static void Animate(Rig rig, Vector3 pos, float dt, float scaleX = 1f)
        {
            if (rig == null || rig.Body == null) return;
            rig.Clock += dt;
            float raw = 0f;
            if (rig.HasLast) { Vector3 d = pos - rig.LastPos; d.Y = 0f; raw = Mathf.Min(14f, d.Length() / Mathf.Max(dt, 1e-4f)) / Mathf.Max(0.01f, scaleX); }
            rig.LastPos = pos; rig.HasLast = true;
            rig.SpeedS += (raw - rig.SpeedS) * Mathf.Min(1f, dt * 10f);
            float sp = rig.SpeedS;
            float walk = Mathf.Min(1f, sp / 4f);
            rig.Phase += dt * (2f + sp * 1.5f);
            float s = Mathf.Sin(rig.Phase);

            if (rig.Kind == "biped")
            {
                Leg l0 = rig.Legs[0], l1 = rig.Legs[1];
                l0.Hip.E.X = s * 0.75f * walk; l1.Hip.E.X = -s * 0.75f * walk;
                l0.Knee.E.X = Mathf.Max(0f, -s) * walk; l1.Knee.E.X = Mathf.Max(0f, s) * walk;
                ArmRig a0 = rig.Arms[0], a1 = rig.Arms[1];
                float swing = rig.Swing;
                a0.Sh.E.X = -s * 0.6f * walk; a0.El.E.X = -0.3f * walk - 0.1f;
                a1.Sh.E.X = swing > 0f ? -2.4f + (1f - swing / 0.25f) * 2.6f : s * 0.6f * walk;
                a1.El.E.X = swing > 0f ? -0.2f : -0.3f * walk - 0.1f;
                if (rig.Swing > 0f) rig.Swing = Mathf.Max(0f, rig.Swing - dt);
                if (rig.Blocking) { a0.Sh.E.X = -1.3f; a0.Sh.E.Y = 0.6f; a0.El.E.X = -1.2f; } else a0.Sh.E.Y = 0f;
                Vector3 bp = rig.Body.N.Position;
                bp.Y = Mathf.Abs(Mathf.Cos(rig.Phase)) * 0.05f * walk + Mathf.Sin(rig.Phase * 0.35f) * 0.008f * (1f - walk);
                rig.Body.N.Position = bp;
                rig.Chest.E.X = rig.Hunch + sp * 0.012f;
                if (rig.Tail != null) { rig.Tail.E.Y = Mathf.Sin(rig.Phase * 0.5f) * 0.4f; rig.Tail.Apply(); }
                if (rig.Wings != null) for (int i = 0; i < rig.Wings.Length; i++) { rig.Wings[i].E.Y = (i == 1 ? -1f : 1f) * (0.5f + Mathf.Sin(rig.Phase * 0.6f) * 0.15f); rig.Wings[i].Apply(); }
                if (rig.Cape != null) { rig.Cape.E.X = rig.CapeBase + Mathf.Min(0.5f, sp * 0.07f); rig.Cape.Apply(); }
                for (int i = 0; i < 2; i++)
                {
                    ArmRig a = rig.Arms[i];
                    if (!(i == 0 && rig.Blocking)) a.Sh.E.Y = 0f;
                    a.Sh.E.Z = (i == 1 ? 1f : -1f) * 0.12f;
                }
                l0.Hip.E.Z = 0f; l1.Hip.E.Z = 0f;
                rig.Chest.E.Y = 0f; rig.Body.E.Y = 0f;
                if (rig.GuardT > 0f) rig.GuardT -= dt;
                if (rig.Move != null)
                {
                    if (!rig.Move.Frozen) rig.Move.T += dt;
                    if (rig.Move.T >= rig.Move.Dur) rig.Move = null;
                    else Apply(rig, MovePose(rig.Move), 1f);
                }
                if (rig.Move == null && rig.GuardT > 0f && !rig.Blocking) Apply(rig, Guard, Mathf.Min(1f, rig.GuardT) * (1f - walk * 0.75f));
                Flush(rig);
            }
            else if (rig.Kind == "quad")
            {
                for (int i = 0; i < rig.Legs.Length; i++)
                {
                    Leg l = rig.Legs[i];
                    float ph = s * (i == 0 || i == 3 ? 1f : -1f);
                    l.Hip.E.X = ph * 0.6f * walk;
                    l.Knee.E.X = Mathf.Max(0f, -ph) * 0.8f * walk * (l.Sz > 0f ? -1f : 1f);
                }
                Vector3 bp = rig.Body.N.Position; bp.Y = Mathf.Abs(Mathf.Cos(rig.Phase)) * 0.06f * walk; rig.Body.N.Position = bp;
                if (rig.Tail != null) rig.Tail.E.Y = Mathf.Sin(rig.Phase * 0.8f) * 0.5f;
                if (rig.Head != null) rig.Head.E.X = Mathf.Sin(rig.Phase * 0.5f) * 0.05f;
                Flush(rig);
            }
            else if (rig.Kind == "spider")
            {
                foreach (Leg l in rig.Legs) l.Hip.E.X = Mathf.Sin(rig.Phase * 1.5f + l.K * 1.3f + (l.Side > 0 ? Mathf.Pi : 0f)) * 0.35f * walk;
                Vector3 bp = rig.Body.N.Position; bp.Y = Mathf.Sin(rig.Phase * 3f) * 0.03f * walk; rig.Body.N.Position = bp;
                Flush(rig);
            }
            else if (rig.Kind == "float")
            {
                Vector3 bp = rig.Body.N.Position; bp.Y = 0.25f + Mathf.Sin(rig.Phase * 0.8f) * 0.15f; rig.Body.N.Position = bp;
                for (int i = 0; i < rig.Arms.Length; i++) { rig.Arms[i].Sh.E.X = -0.4f - walk * 0.6f + Mathf.Sin(rig.Phase + i) * 0.1f; }
                Flush(rig);
            }
        }

        /// <summary>Aplica os ângulos acumulados em todas as articulações do rig (um quadro, uma vez).</summary>
        static void Flush(Rig rig)
        {
            foreach (Leg l in rig.Legs) { l.Hip.Apply(); l.Knee.Apply(); }
            foreach (ArmRig a in rig.Arms) { a.Sh.Apply(); a.El.Apply(); }
            rig.Chest.Apply(); rig.Body.Apply();
            if (rig.Head != null) rig.Head.Apply();
        }
    }
}
