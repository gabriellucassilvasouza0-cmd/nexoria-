using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    // =====================================================================
    // ESTILOS DE LUTA (seção 15) e SUPREMES de arma/estilo (seção 11)
    // Sem arma: o estilo ativo decide o ataque. Com arma: o tipo da arma decide.
    // Valores são PLACEHOLDERS de balanceamento, todos configuráveis aqui.
    // =====================================================================
    public enum SupremeShape { Circle, Cone, Line }

    /// <summary>Uma habilidade suprema (raça usa RacePower; arma e estilo usam esta).</summary>
    public sealed class SupremeDef
    {
        public string Id;
        public SupremeShape Shape;
        public float Damage;      // multiplicador sobre Ataque (ou Poder Mágico se Magic)
        public float Reach;       // raio (círculo/cone) ou comprimento (linha)
        public float Offset;      // círculo: centro à frente do jogador (m)
        public float Mana, Cooldown, Stun;
        public bool Magic;
        public string Color = "#ffd27a";   // efeito visual
    }

    public enum LearnMethod { Start, Master, Scroll }

    public sealed class FightingStyle
    {
        public string Id;
        public WeaponProfile Profile;
        public LearnMethod Learn;
        public int MinLevel;
        public long Gold;
        public KingdomId MasterKingdom = KingdomId.Human;
        public string ScrollId;
        public SupremeDef Supreme;
    }

    public static class FightingStyles
    {
        public const string Default = "boxe";
        public const string ScrollDemonic = "scroll_style_demonic", ScrollAngelic = "scroll_style_angelic";

        public static readonly List<FightingStyle> All = new List<FightingStyle>
        {
            S("boxe", new WeaponProfile(0.80f, 0.85f, 7f, 0f, 1.2f, false, false), LearnMethod.Start, 1, 0,
              Sup("sty_boxe_jabs", SupremeShape.Cone, 2.6f, 3f, 0, 20, 14, 0, "#ffb06a")),
            S("karate", new WeaponProfile(0.90f, 0.90f, 8f, 0f, 1.3f, false, false), LearnMethod.Master, 15, 800,
              Sup("sty_karate_thunder", SupremeShape.Line, 3.0f, 4.5f, 0, 25, 18, 1.0f, "#fff27a")),
            S("taekwondo", new WeaponProfile(0.85f, 0.88f, 8f, 0f, 1.7f, false, false), LearnMethod.Master, 30, 1500,
              Sup("sty_tkd_cyclone", SupremeShape.Circle, 2.8f, 3.5f, 0, 25, 16, 0, "#8fe3ff")),
            S("muay_thai", new WeaponProfile(1.00f, 1.00f, 10f, 0f, 1.3f, false, false), LearnMethod.Master, 50, 3000,
              Sup("sty_muay_knee", SupremeShape.Cone, 4.0f, 2.2f, 0, 25, 18, 0.6f, "#ff7a5a")),
            S("kung_fu", new WeaponProfile(0.75f, 0.72f, 8f, 0f, 1.4f, false, false), LearnMethod.Master, 80, 6000,
              Sup("sty_kungfu_claws", SupremeShape.Circle, 3.0f, 3f, 0, 28, 18, 0, "#ffd84a")),
            // Estilo original de Nexoria: socos marcados com runas (gasta um pouco de mana por golpe)
            new FightingStyle { Id = "runic_fist", Profile = new WeaponProfile(0.95f, 0.90f, 6f, 3f, 1.5f, false, false), Learn = LearnMethod.Master,
              MinLevel = 250, Gold = 40000, MasterKingdom = KingdomId.Elficardia,
              Supreme = Sup("sty_runic_seal", SupremeShape.Circle, 3.6f, 5f, 0, 40, 22, 1.5f, "#7affd6") },
            // Demoníaco: pesado, lento, dano alto. Angelical: combos rápidos, dano menor por golpe (seção 15).
            new FightingStyle { Id = "demonic", Profile = new WeaponProfile(1.50f, 1.40f, 15f, 0f, 1.4f, false, false), Learn = LearnMethod.Scroll,
              MinLevel = 1, ScrollId = ScrollDemonic, Supreme = Sup("sty_demonic_abyss", SupremeShape.Circle, 4.5f, 4f, 0, 40, 26, 0, "#b04dff") },
            new FightingStyle { Id = "angelic", Profile = new WeaponProfile(0.60f, 0.52f, 5f, 0f, 1.3f, false, false), Learn = LearnMethod.Scroll,
              MinLevel = 1, ScrollId = ScrollAngelic, Supreme = Sup("sty_angelic_wings", SupremeShape.Cone, 3.4f, 5f, 0, 30, 14, 0, "#fff6c8") },
        };

        static FightingStyle S(string id, WeaponProfile p, LearnMethod m, int lvl, long gold, SupremeDef sup)
        {
            return new FightingStyle { Id = id, Profile = p, Learn = m, MinLevel = lvl, Gold = gold, Supreme = sup };
        }

        internal static SupremeDef Sup(string id, SupremeShape shape, float dmg, float reach, float offset, float mana, float cd, float stun, string color, bool magic = false)
        {
            return new SupremeDef { Id = id, Shape = shape, Damage = dmg, Reach = reach, Offset = offset, Mana = mana, Cooldown = cd, Stun = stun, Color = color, Magic = magic };
        }

        public static FightingStyle Get(string id)
        {
            foreach (FightingStyle s in All) if (s.Id == id) return s;
            return null;
        }

        public static FightingStyle ByScroll(string itemId)
        {
            foreach (FightingStyle s in All) if (s.ScrollId != null && s.ScrollId == itemId) return s;
            return null;
        }
    }

    /// <summary>Uma suprema por tipo de arma (nunca uma genérica para todas).</summary>
    public static class WeaponSupremes
    {
        static readonly Dictionary<WeaponType, SupremeDef> P = new Dictionary<WeaponType, SupremeDef>
        {
            { WeaponType.Sword, FightingStyles.Sup("wsup_sword_crescent", SupremeShape.Cone, 2.8f, 3.5f, 0, 25, 16, 0, "#ffd27a") },
            { WeaponType.Greatsword, FightingStyles.Sup("wsup_greatsword_cataclysm", SupremeShape.Circle, 3.6f, 4f, 0, 32, 22, 0.8f, "#ff9a4a") },
            { WeaponType.Katana, FightingStyles.Sup("wsup_katana_iai", SupremeShape.Line, 3.2f, 7f, 0, 28, 18, 0, "#bfe6ff") },
            { WeaponType.Axe, FightingStyles.Sup("wsup_axe_whirl", SupremeShape.Circle, 3.2f, 3.5f, 0, 30, 20, 0, "#ff7a5a") },
            { WeaponType.Hammer, FightingStyles.Sup("wsup_hammer_quake", SupremeShape.Circle, 3.4f, 4.5f, 0, 35, 24, 1.2f, "#d9b36a") },
            { WeaponType.Dagger, FightingStyles.Sup("wsup_dagger_thousand", SupremeShape.Cone, 3.0f, 2.5f, 0, 22, 14, 0, "#c9c9d6") },
            { WeaponType.Scythe, FightingStyles.Sup("wsup_scythe_harvest", SupremeShape.Circle, 3.4f, 4f, 0, 32, 20, 0, "#7a3aa8") },
            { WeaponType.Bow, FightingStyles.Sup("wsup_bow_piercer", SupremeShape.Line, 2.8f, 22f, 0, 25, 18, 0, "#9ff09a") },
            { WeaponType.Staff, FightingStyles.Sup("wsup_staff_arcane", SupremeShape.Circle, 3.2f, 5f, 6f, 35, 20, 0, "#8f9aff", true) },
            { WeaponType.Grimoire, FightingStyles.Sup("wsup_grimoire_forbidden", SupremeShape.Line, 3.4f, 16f, 0, 35, 22, 0.8f, "#c08fff", true) },
        };
        public static SupremeDef For(WeaponType t) { return P[t]; }
        public static IEnumerable<KeyValuePair<WeaponType, SupremeDef>> AllTypes { get { return P; } }
    }

    /// <summary>Geometria das supremes (mesma conta no servidor, no Unity e na prévia).</summary>
    public static class SupremeArea
    {
        public const float LineHalfWidth = 1.2f, ConeHalfAngle = 0.8f;   // ~46° para cada lado

        /// <summary>yaw: 0 = +z, sentido de Atan2(x, z). Coordenadas no mesmo plano (x, z).</summary>
        public static bool Hits(SupremeDef d, float px, float pz, float yaw, float ex, float ez, float targetRadius)
        {
            float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
            float dx = ex - px, dz = ez - pz;
            switch (d.Shape)
            {
                case SupremeShape.Circle:
                {
                    float cx = px + fx * d.Offset, cz = pz + fz * d.Offset;
                    float ox = ex - cx, oz = ez - cz, r = d.Reach + targetRadius;
                    return ox * ox + oz * oz <= r * r;
                }
                case SupremeShape.Cone:
                {
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (dist > d.Reach + targetRadius) return false;
                    if (dist < targetRadius + 0.5f) return true;
                    float along = (dx * fx + dz * fz) / dist;
                    return along >= Math.Cos(ConeHalfAngle);
                }
                default:
                {
                    float along = dx * fx + dz * fz, lateral = Math.Abs(dx * fz - dz * fx);
                    return along >= -targetRadius && along <= d.Reach + targetRadius && lateral <= LineHalfWidth + targetRadius;
                }
            }
        }
    }

    public enum StyleResult { Ok, Unknown, AlreadyKnown, LevelTooLow, NotEnoughGold, NeedScroll, NotLearned, WrongPlace }

    /// <summary>Voo do Dragão na super evolução (seção 10): só durante a forma, gasta stamina, sobe até 4 m.</summary>
    public static class FlightRules
    {
        public const float MaxAltitude = 4f, ClimbSpeed = 5f, StaminaPerSecond = 7f, SpeedBonus = 1.3f, AirborneAbove = 2f;
    }
}
