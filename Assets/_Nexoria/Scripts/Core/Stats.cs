using System;

namespace Nexoria.Core
{
    /// <summary>
    /// Passivas raciais em frações (0,05 = +5%). PLACEHOLDERS, mas com uma regra fixa do criador:
    /// Elfo = Orc em força total; Anjo = Demônio; Anjo/Demônio mais fortes que Elfo/Orc.
    /// Implementado como "orçamento" igual por raridade (testado em CoreTests).
    /// </summary>
    public sealed class RaceTraits
    {
        public readonly float Health, Attack, Defense, Magic, Speed, Mana;

        public RaceTraits(float health, float attack, float defense, float magic, float speed, float mana)
        {
            Health = health; Attack = attack; Defense = defense; Magic = magic; Speed = speed; Mana = mana;
        }

        public float Budget { get { return Health + Attack + Defense + Magic + Speed + Mana; } }

        public RaceTraits Scaled(float k)
        {
            return new RaceTraits(Health * k, Attack * k, Defense * k, Magic * k, Speed * k, Mana * k);
        }
    }

    public static class RaceTraitCatalog
    {
        public static RaceTraits Get(RaceId id)
        {
            switch (id)
            {
                //                                  vida   ataque defesa magia  veloc. mana
                case RaceId.Human:         return new RaceTraits(0.01f, 0.01f, 0.01f, 0.01f, 0.01f, 0.01f); // 6%  equilibrado
                case RaceId.Elf:           return new RaceTraits(0f,    0f,    0f,    0.05f, 0.04f, 0.03f); // 12% magia/velocidade
                case RaceId.Orc:           return new RaceTraits(0.05f, 0.05f, 0.02f, 0f,    0f,    0f);    // 12% força bruta
                case RaceId.BeastHumanoid: return new RaceTraits(0.03f, 0.04f, 0f,    0f,    0.05f, 0f);    // 12% caçador ágil
                case RaceId.Vampire:       return new RaceTraits(0.03f, 0.06f, 0f,    0.04f, 0.05f, 0f);    // 18%
                case RaceId.Dragon:        return new RaceTraits(0.06f, 0.06f, 0.06f, 0f,    0f,    0f);    // 18% tanque
                case RaceId.Angel:         return new RaceTraits(0.05f, 0f,    0f,    0.07f, 0.06f, 0.06f); // 24% luz/velocidade
                case RaceId.Demon:         return new RaceTraits(0.06f, 0.08f, 0.05f, 0.05f, 0f,    0f);    // 24% ataques pesados
            }
            throw new ArgumentOutOfRangeException("id");
        }

        /// <summary>Cada etapa de evolução racial amplia as passivas em 15% (etapa 10 = ×2,5).</summary>
        public static float EvolutionScale(int stage) { return 1f + 0.15f * stage; }

        /// <summary>Equipamentos ficam mais fortes com a evolução racial (seção 35): +2% por etapa.</summary>
        public static float EquipmentEvolutionBonus(int stage) { return 1f + 0.02f * stage; }
    }

    /// <summary>Bônus raciais com armas lendárias (seção 16). Multiplicador é PLACEHOLDER.</summary>
    public static class RacialWeaponBonus
    {
        public const float Multiplier = 1.15f;
        /// <summary>"Elfo de alto nível racial": o prompt não define a etapa; padrão = 7.</summary>
        public const int ElfCelestialBowMinStage = 7;

        public static bool Applies(RaceId race, int evolutionStage, string weaponId)
        {
            switch (weaponId)
            {
                case ItemIds.GiantAxe: return race == RaceId.Orc;
                case ItemIds.ShadowScythe: return race == RaceId.Demon;
                case ItemIds.CelestialBow:
                    return race == RaceId.Angel || (race == RaceId.Elf && evolutionStage >= ElfCelestialBowMinStage);
            }
            return false;
        }
    }

    public struct DerivedStats
    {
        public float MaxHealth, MaxStamina, MaxMana, Attack, Defense, MagicPower, MagicResist, MoveSpeedMultiplier, RangedHitChance;
    }

    public static class StatCalculator
    {
        /// <summary>Atributos + nível + passivas da raça (escaladas pela evolução) + equipamento + poções ativas.</summary>
        public static DerivedStats Compute(CharacterProfile p, Equipment eq, ItemCatalog cat, BuffSet buffs)
        {
            AttributeSet a = p.Attributes;
            int stage = p.Evolution.Stage;
            RaceTraits t = RaceTraitCatalog.Get(p.Race).Scaled(RaceTraitCatalog.EvolutionScale(stage));
            float evoGear = RaceTraitCatalog.EquipmentEvolutionBonus(stage);

            float gAtk = 0f, gMag = 0f, gDef = 0f, gHp = 0f;
            if (eq != null)
            {
                for (int i = 0; i < Equipment.SlotCount; i++)
                {
                    ItemStack s = eq.Get((EquipSlot)i);
                    if (s == null) continue;
                    ItemDefinition d = cat.Get(s.ItemId);
                    float k = UpgradeRules.StatMultiplier(s.Upgrade) * evoGear;
                    if (d.Kind == ItemKind.Weapon && RacialWeaponBonus.Applies(p.Race, stage, d.Id)) k *= RacialWeaponBonus.Multiplier;
                    gAtk += d.Attack * k; gMag += d.Magic * k; gDef += d.Defense * k; gHp += d.Health * k;
                }
            }

            float bStr = buffs != null ? buffs.Multiplier(PotionEffect.Strength) : 1f;
            float bSpd = buffs != null ? buffs.Multiplier(PotionEffect.Speed) : 1f;
            float bRes = buffs != null ? buffs.Multiplier(PotionEffect.Resistance) : 1f;

            DerivedStats r = new DerivedStats();
            r.MaxHealth = (StatFormulas.MaxHealth(a.Get(AttributeType.Vitality), p.Level) + gHp) * (1f + t.Health);
            r.MaxStamina = StatFormulas.MaxStamina(a.Get(AttributeType.Agility));
            r.MaxMana = StatFormulas.MaxMana(a.Get(AttributeType.Spirit)) * (1f + t.Mana);
            r.Attack = (StatFormulas.Attack(a.Get(AttributeType.Strength)) + gAtk) * (1f + t.Attack) * bStr;
            r.Defense = (StatFormulas.Defense(a.Get(AttributeType.Resistance)) + gDef) * (1f + t.Defense) * bRes;
            r.MagicPower = (StatFormulas.MagicPower(a.Get(AttributeType.Intelligence)) + gMag) * (1f + t.Magic);
            r.MagicResist = StatFormulas.MagicResist(a.Get(AttributeType.Spirit));
            r.MoveSpeedMultiplier = StatFormulas.MoveSpeedMultiplier(a.Get(AttributeType.Agility)) * (1f + t.Speed) * bSpd;
            r.RangedHitChance = StatFormulas.RangedHitChance(a.Get(AttributeType.Precision));
            return r;
        }
    }
}
