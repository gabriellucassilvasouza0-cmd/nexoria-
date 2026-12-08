using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.App;

namespace Nexoria.GodotApp.Visual
{
    /// <summary>Articulação: nó + ângulos de Euler na ordem XYZ (mesma convenção dos modelos da versão web).</summary>
    public sealed class Pv
    {
        public Node3D N;
        public Vector3 E;
        public void Apply() { N.Basis = Basis.FromEuler(E, EulerOrder.Xyz).Scaled(N.Scale); }
        public void Set(float x, float y, float z) { E = new Vector3(x, y, z); Apply(); }
    }

    public sealed class Leg { public Pv Hip, Knee; public int Side; public float Sz; public int K; }
    public sealed class ArmRig { public Pv Sh, El; public Node3D Hand; }

    /// <summary>Um modelo articulado (humanoide, quadrúpede, aranha, espectro) e tudo que a animação precisa saber dele.</summary>
    public sealed class Rig
    {
        public string Kind = "biped";
        public Node3D Root;
        public Pv Body, Chest, Head;
        public Leg[] Legs = new Leg[0];
        public ArmRig[] Arms = new ArmRig[0];
        public Pv Tail, Cape;
        public Pv[] Wings;
        public float Hunch, Phase, CapeBase = 0.08f;
        public bool Fem;
        public readonly List<MeshInstance3D> Parts = new List<MeshInstance3D>();
        public readonly List<Node3D> GearNodes = new List<Node3D>();

        // estado de animação
        public Vector3 LastPos; public bool HasLast;
        public float SpeedS, Swing, GuardT;
        public bool Blocking;
        public StrikeMove Move;
        public int ComboI; public float LastStrike = -10f, Clock;
        public Material Overlay;

        public Node3D Hand { get { return Arms.Length > 1 ? Arms[1].Hand : null; } }

        // ---------- construção ----------
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            Mesh m;
            if (!_meshes.TryGetValue(key, out m)) { m = make(); _meshes[key] = m; }
            return m;
        }

        public static Mesh Cap(float r, float len) { return Cached("cap" + r + "," + len, () => new CapsuleMesh { Radius = r, Height = len + 2f * r, RadialSegments = 12, Rings = 4 }); }
        public static Mesh Sph(float r, int w = 14, int h = 10) { return Cached("sph" + r + "," + w + "," + h, () => new SphereMesh { Radius = r, Height = 2f * r, RadialSegments = w, Rings = h }); }
        public static Mesh Dome(float r, int w = 16, int h = 8) { return Cached("dome" + r + "," + w + "," + h, () => new SphereMesh { Radius = r, Height = r, IsHemisphere = true, RadialSegments = w, Rings = h }); }
        public static Mesh Cone(float r, float h, int s = 8) { return Cached("cone" + r + "," + h + "," + s, () => new CylinderMesh { TopRadius = 0f, BottomRadius = r, Height = h, RadialSegments = s, Rings = 1 }); }
        public static Mesh Cyl(float a, float b, float h, int s = 10) { return Cached("cyl" + a + "," + b + "," + h + "," + s, () => new CylinderMesh { TopRadius = a, BottomRadius = b, Height = h, RadialSegments = s, Rings = 1 }); }
        public static Mesh Tube(float a, float b, float h, int s = 14) { return Cached("tube" + a + "," + b + "," + h + "," + s, () => new CylinderMesh { TopRadius = a, BottomRadius = b, Height = h, RadialSegments = s, Rings = 3, CapTop = false, CapBottom = false }); }
        public static Mesh Box(float w, float h, float d) { return Cached("box" + w + "," + h + "," + d, () => new BoxMesh { Size = new Vector3(w, h, d) }); }
        /// <summary>Anel deitado no plano XZ (eixo Y). R = raio do anel, t = espessura.</summary>
        public static Mesh Ring(float R, float t) { return Cached("ring" + R + "," + t, () => new TorusMesh { InnerRadius = R - t, OuterRadius = R + t }); }
        /// <summary>Losango (octaedro aproximado): pedras mágicas e cristais.</summary>
        public static Mesh Gem(float r) { return Facet(r, 4, 2); }

        /// <summary>Esfera/poliedro com faces planas (rochas, montanhas, copas): normais por face dão o aspecto "pintado".</summary>
        public static Mesh Facet(float r, int seg, int rings)
        {
            return Cached("facet" + r + "," + seg + "," + rings, () =>
            {
                SurfaceTool st = new SurfaceTool();
                st.CreateFrom(new SphereMesh { Radius = r, Height = 2f * r, RadialSegments = seg, Rings = rings }, 0);
                st.Deindex();
                st.GenerateNormals();
                return st.Commit();
            });
        }

        public Pv Pivot(Node3D parent, float x, float y, float z)
        {
            Node3D n = new Node3D { Position = new Vector3(x, y, z) };
            parent.AddChild(n);
            return new Pv { N = n };
        }

        /// <summary>Peça visível. detail = pequena demais para valer a pena de longe (some além de 24 m, poupa desenho no celular).</summary>
        public MeshInstance3D Part(Mesh mesh, Material mat, Node3D parent, float x = 0f, float y = 0f, float z = 0f, bool detail = false)
        {
            MeshInstance3D mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = new Vector3(x, y, z) };
            if (detail) mi.VisibilityRangeEnd = GraphicsQuality.Current == GraphicsTier.Low ? 14f : 24f;
            parent.AddChild(mi);
            Parts.Add(mi);
            return mi;
        }

        /// <summary>Gira uma peça (ordem XYZ) preservando a escala dela.</summary>
        public static MeshInstance3D Rot(MeshInstance3D mi, float x, float y, float z)
        {
            mi.Basis = Basis.FromEuler(new Vector3(x, y, z), EulerOrder.Xyz).Scaled(mi.Scale);
            return mi;
        }

        public static MeshInstance3D Scl(MeshInstance3D mi, float x, float y, float z)
        {
            Basis b = mi.Basis;
            mi.Scale = new Vector3(x, y, z);
            return mi;
        }

        /// <summary>Camada de cor por cima de todas as peças (acerto, telegrafar golpe, atordoado). null limpa.</summary>
        public readonly List<MeshInstance3D> GearParts = new List<MeshInstance3D>();

        /// <summary>Peça de equipamento (armadura, manto): entra na lista de peças e pode ser retirada depois.</summary>
        public MeshInstance3D GearPart(Mesh mesh, Material mat, Node3D parent, float x = 0f, float y = 0f, float z = 0f)
        {
            MeshInstance3D mi = Part(mesh, mat, parent, x, y, z);
            if (Overlay != null) mi.MaterialOverlay = Overlay;
            GearParts.Add(mi);
            return mi;
        }

        public void ClearGear()
        {
            foreach (MeshInstance3D g in GearParts) { Parts.Remove(g); g.QueueFree(); }
            GearParts.Clear();
            foreach (Node3D n in GearNodes) n.QueueFree();
            GearNodes.Clear();
            if (GearCape) { Cape = null; GearCape = false; }
        }

        public bool GearCape;

        static readonly Dictionary<ShaderMaterial, ShaderMaterial> _noOutline = new Dictionary<ShaderMaterial, ShaderMaterial>();

        /// <summary>
        /// Nível Baixo (celular): tira a segunda passada do contorno das peças. Cada peça com contorno desenha duas vezes;
        /// em NPCs e monstros (dezenas de peças cada) isso dobrava os desenhos por quadro. O jogador mantém o contorno.
        /// </summary>
        public void Lite()
        {
            if (GraphicsQuality.Current != GraphicsTier.Low) return;
            foreach (MeshInstance3D p in Parts)
            {
                ShaderMaterial sm = p.MaterialOverride as ShaderMaterial;
                if (sm == null || sm.NextPass == null) continue;
                ShaderMaterial lite;
                if (!_noOutline.TryGetValue(sm, out lite))
                {
                    lite = (ShaderMaterial)sm.Duplicate();
                    lite.NextPass = null;
                    _noOutline[sm] = lite;
                }
                p.MaterialOverride = lite;
            }
        }

        public void SetOverlay(Material m)
        {
            if (ReferenceEquals(m, Overlay)) return;
            Overlay = m;
            foreach (MeshInstance3D p in Parts) p.MaterialOverlay = m;
        }
    }
}
