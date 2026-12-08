using System;

namespace Nexoria.Core
{
    /// <summary>Curva de XP. O prompt não define: PLACEHOLDER (DECISIONS_PENDING).</summary>
    public static class XpCurve
    {
        /// <summary>XP para sair do nível 'level': 100 × nível^1,5 (nível 1 = 100; 50 ≈ 35 mil; 250 ≈ 395 mil).</summary>
        public static long ToNext(int level)
        {
            return (long)Math.Round(100.0 * Math.Pow(Math.Max(1, level), 1.5));
        }
    }

    /// <summary>Recompensas por abate. PLACEHOLDERS.</summary>
    public static class KillRewards
    {
        public static long EnemyXp(int level) { return (long)Math.Round(10.0 + 10.0 * Math.Pow(Math.Max(1, level), 1.1)); }
        public static long EnemyGold(int level) { return 5L + 3L * Math.Max(1, level); }
        public static long BossXp(int level) { return EnemyXp(level) * 15L; }
        public static long BossGold(int level) { return EnemyGold(level) * 20L; }
    }

    public struct EnemyStats
    {
        public float Health, Attack, Defense;
    }

    /// <summary>Atributos de inimigos comuns por nível. PLACEHOLDERS.</summary>
    public static class EnemyScaling
    {
        public static EnemyStats For(int level)
        {
            int l = Math.Max(1, level);
            EnemyStats s = new EnemyStats();
            s.Health = 40f + 20f * l;
            s.Attack = 6f + 2f * l;
            s.Defense = 2f + l;
            return s;
        }
    }

    /// <summary>Bosses de campo e de masmorra por nível. PLACEHOLDERS.</summary>
    public static class BossScaling
    {
        public static EnemyStats For(int level)
        {
            EnemyStats s = EnemyScaling.For(level);
            s.Health *= 12f;
            s.Attack *= 1.6f;
            s.Defense *= 1.5f;
            return s;
        }
    }

    /// <summary>Poções: 1 a 10 minutos conforme o tamanho (seção 26). Potência é PLACEHOLDER.</summary>
    public static class PotionRules
    {
        private static readonly float[] Magnitudes = { 0.10f, 0.15f, 0.20f, 0.25f };
        private static readonly float[] Durations = { 60f, 180f, 360f, 600f };

        public static float Magnitude(PotionSize s) { return Magnitudes[(int)s]; }
        public static float DurationSeconds(PotionSize s) { return Durations[(int)s]; }
    }

    public enum BuffApplyResult { Applied = 0, WeakerThanActive = 1 }

    /// <summary>Efeitos temporários das poções de força, velocidade e resistência.</summary>
    public sealed class BuffSet
    {
        private const int Count = 3;
        private readonly float[] _magnitude = new float[Count];
        private readonly float[] _remaining = new float[Count];

        public int Version { get; private set; }

        public float MagnitudeOf(PotionEffect e) { return _magnitude[(int)e]; }
        public float RemainingOf(PotionEffect e) { return _remaining[(int)e]; }

        /// <summary>Poção igual ou mais forte substitui (e renova o tempo). Mais fraca é recusada e não é consumida.</summary>
        public BuffApplyResult Apply(PotionEffect e, float magnitude, float durationSeconds)
        {
            int i = (int)e;
            if (_remaining[i] > 0f && magnitude < _magnitude[i]) return BuffApplyResult.WeakerThanActive;
            _magnitude[i] = magnitude;
            _remaining[i] = durationSeconds;
            Version++;
            return BuffApplyResult.Applied;
        }

        /// <summary>Avança o tempo. Devolve true se algum efeito acabou (recalcular atributos).</summary>
        public bool Tick(float dt)
        {
            bool expired = false;
            for (int i = 0; i < Count; i++)
            {
                if (_remaining[i] <= 0f) continue;
                _remaining[i] -= dt;
                if (_remaining[i] <= 0f)
                {
                    _remaining[i] = 0f;
                    _magnitude[i] = 0f;
                    expired = true;
                }
            }
            if (expired) Version++;
            return expired;
        }

        public float Multiplier(PotionEffect e)
        {
            int i = (int)e;
            return _remaining[i] > 0f ? 1f + _magnitude[i] : 1f;
        }

        public float Remaining(PotionEffect e) { return _remaining[(int)e]; }
        public float Magnitude(PotionEffect e) { return _remaining[(int)e] > 0f ? _magnitude[(int)e] : 0f; }
    }
}
