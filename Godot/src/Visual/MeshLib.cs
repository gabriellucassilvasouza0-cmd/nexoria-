using System;
using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Malhas que as primitivas do Godot não trazem prontas: tubo aberto em arco (capas) e membrana de asa.</summary>
    public static class MeshLib
    {
        static readonly Dictionary<string, Mesh> _cache = new Dictionary<string, Mesh>();

        /// <summary>
        /// Trecho de um tronco de cone aberto. thetaStart/thetaLen em radianos, medidos como no three.js: x = r·sen(θ), z = r·cos(θ).
        /// Normais radiais explícitas (suaves); a face "de fora" é a horária vista de fora, que é a frente no Godot.
        /// </summary>
        public static Mesh Arc(float rTop, float rBot, float h, int rows, float thetaStart, float thetaLen, int segs)
        {
            string key = "arc" + rTop + "," + rBot + "," + h + "," + rows + "," + thetaStart + "," + thetaLen + "," + segs;
            Mesh m;
            if (_cache.TryGetValue(key, out m)) return m;
            SurfaceTool st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            Func<int, int, Vector3> P = (i, j) =>
            {
                float th = thetaStart + thetaLen * i / segs;
                float v = (float)j / rows;
                float r = rTop + (rBot - rTop) * v;
                return new Vector3(r * Mathf.Sin(th), h * 0.5f - h * v, r * Mathf.Cos(th));
            };
            Func<int, Vector3> N = i =>
            {
                float th = thetaStart + thetaLen * i / segs;
                return new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th)).Normalized();
            };
            Action<int, int> V = (i, j) => { st.SetNormal(N(i)); st.AddVertex(P(i, j)); };
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < segs; i++)
                {
                    // TL, TR, BR  e  TL, BR, BL  (horário visto de fora)
                    V(i, j); V(i + 1, j); V(i + 1, j + 1);
                    V(i, j); V(i + 1, j + 1); V(i, j + 1);
                }
            m = st.Commit();
            _cache[key] = m;
            return m;
        }

        /// <summary>Contorno da asa de morcego/dragão (lado +x), no plano XY, triangulado. Normal +Z; o material é de dois lados.</summary>
        public static Mesh BatWing()
        {
            Mesh m;
            if (_cache.TryGetValue("batwing", out m)) return m;
            List<Vector2> pts = new List<Vector2>();
            pts.Add(new Vector2(0f, 0f));
            pts.Add(new Vector2(0.55f, 0.5f));
            pts.Add(new Vector2(1.05f, 0.38f));
            Quad(pts, new Vector2(1.05f, 0.38f), new Vector2(0.85f, 0.05f), new Vector2(0.95f, -0.25f));
            Quad(pts, new Vector2(0.95f, -0.25f), new Vector2(0.7f, -0.1f), new Vector2(0.62f, -0.38f));
            Quad(pts, new Vector2(0.62f, -0.38f), new Vector2(0.4f, -0.15f), new Vector2(0f, 0f));
            pts.RemoveAt(pts.Count - 1);   // o último ponto repete o primeiro
            Vector2[] poly = pts.ToArray();
            int[] idx = Geometry2D.TriangulatePolygon(poly);
            SurfaceTool st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            for (int n = 0; n < idx.Length; n++)
            {
                Vector2 q = poly[idx[n]];
                st.SetNormal(new Vector3(0f, 0f, 1f));
                st.SetUV(q);
                st.AddVertex(new Vector3(q.X, q.Y, 0f));
            }
            m = st.Commit();
            _cache["batwing"] = m;
            return m;
        }

        static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }

        /// <summary>Emite um triângulo com a ordem de vértices certa para a normal pedida (no Godot a frente é a face horária).</summary>
        static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            if (Cross(b - a, c - a).Dot(n) > 0f) { Vector3 t = b; b = c; c = t; }
            st.SetNormal(n); st.AddVertex(a);
            st.SetNormal(n); st.AddVertex(b);
            st.SetNormal(n); st.AddVertex(c);
        }

        /// <summary>
        /// Chapa extrudada de um contorno 2D (lâmina de machado, foice, espada). Plano XY, espessura em Z centrada na origem.
        /// Normais por face (visual "pintado"). Triangulação do Godot (aceita contornos côncavos, como a foice).
        /// </summary>
        public static Mesh Extrude(string key, Vector2[] poly, float depth)
        {
            Mesh m;
            if (_cache.TryGetValue("ext" + key, out m)) return m;
            SurfaceTool st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            int[] idx = Geometry2D.TriangulatePolygon(poly);
            float h = depth * 0.5f;
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                Vector2 a = poly[idx[i]], b = poly[idx[i + 1]], c = poly[idx[i + 2]];
                Tri(st, new Vector3(a.X, a.Y, h), new Vector3(b.X, b.Y, h), new Vector3(c.X, c.Y, h), new Vector3(0f, 0f, 1f));
                Tri(st, new Vector3(a.X, a.Y, -h), new Vector3(b.X, b.Y, -h), new Vector3(c.X, c.Y, -h), new Vector3(0f, 0f, -1f));
            }
            // área com sinal decide para que lado fica "fora" nas laterais
            float area = 0f;
            for (int i = 0; i < poly.Length; i++) { Vector2 p = poly[i], q = poly[(i + 1) % poly.Length]; area += p.X * q.Y - q.X * p.Y; }
            float sgn = area >= 0f ? 1f : -1f;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Length];
                Vector2 e = q - p;
                Vector3 n = new Vector3(e.Y * sgn, -e.X * sgn, 0f).Normalized();
                Vector3 a = new Vector3(p.X, p.Y, h), b = new Vector3(q.X, q.Y, h), c = new Vector3(q.X, q.Y, -h), d = new Vector3(p.X, p.Y, -h);
                Tri(st, a, b, c, n); Tri(st, a, c, d, n);
            }
            m = st.Commit();
            _cache["ext" + key] = m;
            return m;
        }

        /// <summary>Pontos de uma curva quadrática (para contornos curvos).</summary>
        public static void Curve(List<Vector2> pts, Vector2 a, Vector2 c, Vector2 b, int n = 8)
        {
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                pts.Add(new Vector2(u * u * a.X + 2f * u * t * c.X + t * t * b.X, u * u * a.Y + 2f * u * t * c.Y + t * t * b.Y));
            }
        }

        static void Quad(List<Vector2> pts, Vector2 a, Vector2 c, Vector2 b)
        {
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f, u = 1f - t;
                pts.Add(new Vector2(u * u * a.X + 2f * u * t * c.X + t * t * b.X, u * u * a.Y + 2f * u * t * c.Y + t * t * b.Y));
            }
        }
    }
}
