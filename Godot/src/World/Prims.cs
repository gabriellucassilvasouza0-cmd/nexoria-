using System.Collections.Generic;
using Godot;
using Nexoria.GodotApp.Visual;

namespace Nexoria.GodotApp.World
{
    public enum PrimShape { Box, Cylinder, Capsule, Sphere, Cone, Rock, Dome }

    /// <summary>
    /// Peças de cenário com malhas simples (mesmas medidas das primitivas da Unity: cubo 1, cilindro/cápsula altura 2 raio 0,5,
    /// esfera diâmetro 1). Materiais compartilhados por cor. Peças repetidas vão para MultiMesh (uma chamada de desenho por grupo).
    /// Colisão: forma do tamanho real (a Godot não gosta de colisor com escala não uniforme).
    /// </summary>
    public static class Prims
    {
                static readonly Dictionary<PrimShape, Mesh> _meshes = new Dictionary<PrimShape, Mesh>();
        static readonly Dictionary<string, List<Transform3D>> _batches = new Dictionary<string, List<Transform3D>>();
        static readonly Dictionary<string, PrimShape> _batchShape = new Dictionary<string, PrimShape>();
        static readonly Dictionary<string, Color> _batchColor = new Dictionary<string, Color>();
        static readonly Dictionary<string, float> _batchSway = new Dictionary<string, float>();
        static readonly Dictionary<string, bool> _batchOutline = new Dictionary<string, bool>();

        public static Color Hex(string hex) { return Color.FromHtml(hex); }

        /// <summary>Material de anime (sombra em 3 tons, luz de borda). Compartilhado por cor.</summary>
        public static Material Mat(Color c) { return Toon.Mat(c, 0.16f); }

        /// <summary>Folhagem: igual ao toon, mas balança com o vento; com contorno.</summary>
        public static Material Foliage(Color c, float sway = 1f) { return Toon.Mat(c, 0.22f, 0f, true, false, 0f, sway); }

        public static Mesh MeshOf(PrimShape s)
        {
            Mesh m;
            if (_meshes.TryGetValue(s, out m)) return m;
            switch (s)
            {
                case PrimShape.Cylinder: m = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 2f, RadialSegments = 12 }; break;
                case PrimShape.Capsule: m = new CapsuleMesh { Radius = 0.5f, Height = 2f, RadialSegments = 12, Rings = 4 }; break;
                case PrimShape.Sphere: m = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 12, Rings = 6 }; break;
                case PrimShape.Cone: m = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.5f, Height = 2f, RadialSegments = 7, Rings = 1 }; break;
                case PrimShape.Rock: m = Rig.Facet(0.5f, 7, 4); break;
                case PrimShape.Dome: m = new SphereMesh { Radius = 0.5f, Height = 0.5f, IsHemisphere = true, RadialSegments = 12, Rings = 5 }; break;
                default: m = new BoxMesh { Size = Vector3.One }; break;
            }
            _meshes[s] = m;
            return m;
        }

        public static Basis Yaw(float radians) { return new Basis(Vector3.Up, radians); }

        /// <summary>Peça individual (pode ser escondida, recolorida ou removida depois).
        /// Com colisão: StaticBody3D (sem escala) com a malha e a forma dentro; a malha volta como retorno.</summary>
        public static MeshInstance3D Make(PrimShape shape, string name, Node3D parent, Vector3 localPos, Vector3 scale, Color color, bool collider, Basis? rotation = null)
        {
            Basis rot = rotation ?? Basis.Identity;
            MeshInstance3D mi = new MeshInstance3D();
            mi.Name = name;
            mi.Mesh = MeshOf(shape);
            mi.MaterialOverride = Mat(color);
            if (!collider)
            {
                mi.Transform = new Transform3D(rot * Basis.FromScale(scale), localPos);
                parent.AddChild(mi);
                return mi;
            }
            StaticBody3D body = new StaticBody3D();
            body.Name = name;
            body.Transform = new Transform3D(rot, localPos);
            mi.Scale = scale;
            body.AddChild(mi);
            body.AddChild(ShapeFor(shape, scale));
            parent.AddChild(body);
            return mi;
        }

        /// <summary>Liga/desliga uma peça sólida criada por Make (porta de masmorra): some e para de colidir.</summary>
        public static void SetSolidActive(MeshInstance3D mi, bool on)
        {
            mi.Visible = on;
            StaticBody3D body = mi.GetParent() as StaticBody3D;
            if (body == null) return;
            foreach (Node n in body.GetChildren())
            {
                CollisionShape3D cs = n as CollisionShape3D;
                if (cs != null) cs.SetDeferred(CollisionShape3D.PropertyName.Disabled, !on);
            }
        }

        public static MeshInstance3D Box(string name, Node3D parent, Vector3 localPos, Vector3 scale, Color color, bool collider, Basis? rotation = null)
        {
            return Make(PrimShape.Box, name, parent, localPos, scale, color, collider, rotation);
        }

        /// <summary>Peça repetida e fixa (árvores, pedras): vai para um MultiMesh no Flush. Colisão continua individual.</summary>
        public static void Batch(PrimShape shape, Node3D parent, Vector3 pos, Vector3 scale, Color color, bool collider, Basis? rotation = null, float sway = 0f, bool outline = false)
        {
            Basis rot = rotation ?? Basis.Identity;
            string key = shape + "|" + color.ToHtml() + "|" + sway + "|" + outline;
            List<Transform3D> list;
            if (!_batches.TryGetValue(key, out list)) { list = new List<Transform3D>(); _batches[key] = list; _batchShape[key] = shape; _batchColor[key] = color; _batchSway[key] = sway; _batchOutline[key] = outline; }
            list.Add(new Transform3D(rot * Basis.FromScale(scale), pos));
            if (collider) AddCollider(parent, shape, pos, scale, rot);
        }

        /// <summary>Cria um MultiMeshInstance3D por (forma, cor) com tudo que foi para Batch.</summary>
        public static void FlushBatches(Node3D parent)
        {
            foreach (KeyValuePair<string, List<Transform3D>> kv in _batches)
            {
                MultiMesh mm = new MultiMesh();
                mm.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;   // antes do InstanceCount
                mm.Mesh = MeshOf(_batchShape[kv.Key]);
                mm.InstanceCount = kv.Value.Count;
                for (int i = 0; i < kv.Value.Count; i++) mm.SetInstanceTransform(i, kv.Value[i]);
                MultiMeshInstance3D node = new MultiMeshInstance3D();
                node.Name = "Lote " + kv.Key;
                node.Multimesh = mm;
                node.MaterialOverride = Toon.Mat(_batchColor[kv.Key], 0.2f, 0f, _batchOutline[kv.Key], false, 0f, _batchSway[kv.Key]);
                parent.AddChild(node);
            }
            _batches.Clear(); _batchShape.Clear(); _batchColor.Clear(); _batchSway.Clear(); _batchOutline.Clear();
        }

        static void AddCollider(Node3D parent, PrimShape shape, Vector3 pos, Vector3 scale, Basis rot)
        {
            StaticBody3D body = new StaticBody3D();
            body.Transform = new Transform3D(rot, pos);
            body.AddChild(ShapeFor(shape, scale));
            parent.AddChild(body);
        }

        static CollisionShape3D ShapeFor(PrimShape shape, Vector3 scale)
        {
            CollisionShape3D cs = new CollisionShape3D();
            switch (shape)
            {
                case PrimShape.Cylinder:
                case PrimShape.Cone:
                case PrimShape.Capsule:
                    cs.Shape = new CylinderShape3D { Radius = 0.5f * Mathf.Max(scale.X, scale.Z), Height = 2f * scale.Y };
                    break;
                case PrimShape.Sphere:
                case PrimShape.Rock:
                case PrimShape.Dome:
                    cs.Shape = new CylinderShape3D { Radius = 0.45f * Mathf.Max(scale.X, scale.Z), Height = scale.Y };
                    break;
                default:
                    cs.Shape = new BoxShape3D { Size = scale };
                    break;
            }
            return cs;
        }
    }
}
