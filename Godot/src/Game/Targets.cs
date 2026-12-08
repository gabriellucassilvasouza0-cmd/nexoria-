using System.Collections.Generic;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.Game
{
    /// <summary>Algo que leva golpe (inimigo, Boss, jogador).</summary>
    public interface IHittable
    {
        bool IsAlive { get; }
        Vector3 Where { get; }
        /// <summary>Raio no chão (para alcance e área das supremes).</summary>
        float Radius { get; }
        /// <param name="rawDamage">ataque do atacante × multiplicador (quem recebe faz a mitigação)</param>
        HitResult ReceiveHit(float rawDamage, Vector3 from, float stunSeconds);
    }

    /// <summary>
    /// Lista dos alvos vivos na cena. Os golpes usam distância no plano (x, z), a mesma conta do servidor:
    /// sem depender de consultas de física, o resultado é igual em qualquer aparelho.
    /// </summary>
    public static class Targets
    {
        static readonly List<IHittable> _all = new List<IHittable>();

        public static void Add(IHittable h) { if (!_all.Contains(h)) _all.Add(h); }
        public static void Remove(IHittable h) { _all.Remove(h); }

        public static float FlatDistance(Vector3 a, Vector3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return Mathf.Sqrt(dx * dx + dz * dz); }

        public static IHittable Nearest(Vector3 from, float range, IHittable except)
        {
            IHittable best = null;
            float bd = float.MaxValue;
            foreach (IHittable h in _all)
            {
                if (h == except || !h.IsAlive) continue;
                float d = FlatDistance(from, h.Where) - h.Radius;
                if (d <= range && d < bd) { bd = d; best = h; }
            }
            return best;
        }

        /// <summary>Todos os alvos vivos dentro do raio (centro no plano).</summary>
        public static void InRadius(Vector3 center, float radius, IHittable except, List<IHittable> into)
        {
            into.Clear();
            foreach (IHittable h in _all)
                if (h != except && h.IsAlive && FlatDistance(center, h.Where) <= radius + h.Radius) into.Add(h);
        }

        /// <summary>Alvos dentro da área de uma suprema (círculo, cone ou linha do Core).</summary>
        public static void InSupreme(SupremeDef d, Vector3 from, float yaw, IHittable except, List<IHittable> into)
        {
            into.Clear();
            foreach (IHittable h in _all)
                if (h != except && h.IsAlive && SupremeArea.Hits(d, from.X, from.Z, yaw, h.Where.X, h.Where.Z, h.Radius)) into.Add(h);
        }

        /// <summary>Primeiro alvo ao longo de um raio no plano (arco e magia).</summary>
        public static IHittable FirstAlong(Vector3 from, Vector3 dir, float range, float halfWidth, IHittable except, out float distance)
        {
            IHittable best = null;
            distance = range;
            foreach (IHittable h in _all)
            {
                if (h == except || !h.IsAlive) continue;
                float dx = h.Where.X - from.X, dz = h.Where.Z - from.Z;
                float along = dx * dir.X + dz * dir.Z, lateral = Mathf.Abs(dx * dir.Z - dz * dir.X);
                if (along < -h.Radius || along > range + h.Radius || lateral > halfWidth + h.Radius) continue;
                if (along < distance) { distance = Mathf.Max(0f, along); best = h; }
            }
            return best;
        }
    }
}
