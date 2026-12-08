using System.Collections.Generic;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Peças de cenário com primitivas da Unity (sem assets). Materiais são compartilhados por cor,
    /// para a Unity poder juntar tudo com StaticBatchingUtility e rodar bem no celular.
    /// </summary>
    public static class Prims
    {
        static Material _template;
        static readonly Dictionary<Color, Material> _cache = new Dictionary<Color, Material>();

        public static Material Mat(Color c)
        {
            Material m;
            if (_cache.TryGetValue(c, out m)) return m;
            if (_template == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _template = tmp.GetComponent<Renderer>().sharedMaterial;   // material padrão do pipeline em uso
                Object.Destroy(tmp);
            }
            m = new Material(_template);
            m.color = c;
            _cache[c] = m;
            return m;
        }

        public static GameObject Make(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Color color, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(color);
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Color color, bool collider)
        {
            return Make(PrimitiveType.Cube, name, parent, position, scale, color, collider);
        }

        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }
    }
}
