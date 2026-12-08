using System;

namespace Nexoria.Core
{
    /// <summary>
    /// TODOS os números abaixo são PLACEHOLDERS de balanceamento da Fase 2 (o prompt não define valores).
    /// Ajuste aqui, nunca espalhado pelo código.
    /// </summary>
    public sealed class CombatConfig
    {
        public float StaminaRegenPerSec = 18f;
        public float StaminaRegenDelay = 0.8f;   // pausa de regeneração após gastar stamina
        public float ManaRegenPerSec = 4f;
        public float AttackStaminaCost = 10f;
        public float AttackCooldown = 0.35f;
        public float ComboWindow = 0.7f;
        public float[] ComboMultipliers = { 1.0f, 1.1f, 1.6f };
        public float DodgeStaminaCost = 22f;
        public float DodgeDuration = 0.35f;      // janela de invulnerabilidade
        public float DodgeCooldown = 0.6f;
        public float ParryWindow = 0.2f;         // bloqueio logo ao pressionar = parry
        public float BlockReduction = 0.7f;
        public float BlockStaminaPerDamage = 0.5f;
        public float DefenseConstant = 100f;     // mitigação = C / (C + defesa)
        public float SprintSpeedMultiplier = 1.6f;
        public float SprintStaminaPerSec = 12f;  // correr é "movimento especial" (seção 18)
        public float SprintMinStamina = 10f;     // para começar a correr
    }

    /// <summary>Fórmulas atributo -> estatística (placeholders).</summary>
    public static class StatFormulas
    {
        public static float MaxHealth(int vitality, int level) { return 100f + 10f * vitality + 2f * level; }
        public static float MaxStamina(int agility) { return 100f + agility; }
        public static float MaxMana(int spirit) { return 50f + 5f * spirit; }
        public static float Attack(int strength) { return 10f + 2f * strength; }
        public static float Defense(int resistance) { return 5f + 2f * resistance; }
        public static float MagicPower(int intelligence) { return 10f + 2.5f * intelligence; }
        public static float MagicResist(int spirit) { return 2f * spirit; }
        /// <summary>Agilidade: velocidade (até +50%). A esquiva vem da stamina extra (MaxStamina).</summary>
        public static float MoveSpeedMultiplier(int agility) { return 1f + Math.Min(0.5f, 0.004f * agility); }
        /// <summary>Precisão: chance de acerto de ataques à distância (70% base, até 100%).</summary>
        public static float RangedHitChance(int precision) { return Math.Min(1f, 0.7f + 0.005f * precision); }
    }

    public enum HitOutcome
    {
        Damaged = 0,
        Killed = 1,
        Evaded = 2,
        Parried = 3,
        Blocked = 4,
        GuardBroken = 5,
        FuryTriggered = 6,
        AlreadyDead = 7
    }

    public struct HitResult
    {
        public HitOutcome Outcome;
        public float DamageTaken;
    }

    public sealed class Combatant
    {
        private readonly CombatConfig _cfg;
        private float _baseHealth, _baseStamina, _baseMana, _baseAttack, _baseDefense;
        private float _attackCooldown, _comboTimer, _dodgeCooldown, _invulnTimer, _regenDelay, _blockHeld;
        private int _comboStep = -1;
        private bool _blocking;

        public float MaxHealth { get; private set; }
        public float Health { get; private set; }
        public float MaxStamina { get; private set; }
        public float Stamina { get; private set; }
        public float MaxMana { get; private set; }
        public float Mana { get; private set; }
        public bool TrySpendMana(float m) { if (IsDead || Mana < m) return false; Mana -= m; return true; }
        /// <summary>Gasto contínuo (voo): devolve false quando a stamina acaba.</summary>
        public bool DrainStamina(float amount) { if (IsDead) return false; Stamina = Math.Max(0f, Stamina - amount); _regenDelay = _cfg.StaminaRegenDelay; return Stamina > 0f; }   // sem regenerar enquanto gasta
        public float Attack { get; private set; }
        public float Defense { get; private set; }

        public bool IsDead { get { return Health <= 0f; } }
        public bool IsBlocking { get { return _blocking && !IsDead; } }
        public bool IsInvulnerable { get { return _invulnTimer > 0f; } }
        public bool IsRunning { get; private set; }
        public int ComboStep { get { return _comboStep; } }

        public Combatant(float maxHealth, float maxStamina, float maxMana, float attack, float defense, CombatConfig cfg)
        {
            _cfg = cfg;
            _baseHealth = maxHealth; _baseStamina = maxStamina; _baseMana = maxMana;
            _baseAttack = attack; _baseDefense = defense;
            ResetToBase();
        }

        public static Combatant FromAttributes(AttributeSet a, int level, CombatConfig cfg)
        {
            return new Combatant(
                StatFormulas.MaxHealth(a.Get(AttributeType.Vitality), level),
                StatFormulas.MaxStamina(a.Get(AttributeType.Agility)),
                StatFormulas.MaxMana(a.Get(AttributeType.Spirit)),
                StatFormulas.Attack(a.Get(AttributeType.Strength)),
                StatFormulas.Defense(a.Get(AttributeType.Resistance)),
                cfg);
        }

        public static float Mitigate(float raw, float defense, float constant)
        {
            float v = raw * constant / (constant + Math.Max(0f, defense));
            return Math.Max(1f, v);
        }

        public void ResetToBase()
        {
            MaxHealth = _baseHealth; Health = _baseHealth;
            MaxStamina = _baseStamina; Stamina = _baseStamina;
            MaxMana = _baseMana; Mana = _baseMana;
            Attack = _baseAttack; Defense = _baseDefense;
            _attackCooldown = _comboTimer = _dodgeCooldown = _invulnTimer = _regenDelay = _blockHeld = 0f;
            _comboStep = -1;
            _blocking = false;
            IsRunning = false;
        }

        public void Tick(float dt)
        {
            if (IsDead) return;
            _attackCooldown = Math.Max(0f, _attackCooldown - dt);
            _dodgeCooldown = Math.Max(0f, _dodgeCooldown - dt);
            _invulnTimer = Math.Max(0f, _invulnTimer - dt);
            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) _comboStep = -1;
            }
            if (_blocking) _blockHeld += dt;
            float regenTime = dt;
            if (_regenDelay > 0f)
            {
                float used = Math.Min(_regenDelay, dt);
                _regenDelay -= used;
                regenTime = dt - used;   // só o tempo que sobrou depois do atraso regenera
            }
            if (regenTime > 0f && !_blocking) Stamina = Math.Min(MaxStamina, Stamina + _cfg.StaminaRegenPerSec * regenTime);
            Mana = Math.Min(MaxMana, Mana + _cfg.ManaRegenPerSec * dt);
            // Vida NÃO regenera: Bosses não se curam sozinhos após serem atacados.
        }

        public bool TryAttack(out float multiplier)
        {
            return DoAttack(_cfg.AttackStaminaCost, 0f, 1f, 1f, out multiplier);
        }

        /// <summary>Ataque com a arma equipada: custo (stamina ou mana), velocidade e dano dependem do tipo.</summary>
        public bool TryAttack(WeaponProfile weapon, out float multiplier)
        {
            if (weapon == null) weapon = WeaponProfile.Unarmed;
            return DoAttack(weapon.StaminaCost, weapon.ManaCost, weapon.CooldownScale, weapon.DamageScale, out multiplier);
        }

        private bool DoAttack(float staminaCost, float manaCost, float cooldownScale, float damageScale, out float multiplier)
        {
            multiplier = 0f;
            if (IsDead || _blocking || _attackCooldown > 0f || Stamina < staminaCost || Mana < manaCost) return false;
            bool chain = _comboTimer > 0f && _comboStep >= 0;
            _comboStep = chain ? (_comboStep + 1) % _cfg.ComboMultipliers.Length : 0;
            multiplier = _cfg.ComboMultipliers[_comboStep] * damageScale;
            if (staminaCost > 0f)
            {
                Stamina -= staminaCost;
                _regenDelay = _cfg.StaminaRegenDelay;
            }
            Mana -= manaCost;
            _attackCooldown = _cfg.AttackCooldown * cooldownScale;
            _comboTimer = _cfg.ComboWindow;
            return true;
        }

        /// <summary>
        /// Atualiza os valores-base (atributos, equipamento, poções) sem reiniciar o combate.
        /// refill=true enche vida/stamina/mana (ex.: subir de nível); senão só limita ao novo máximo.
        /// </summary>
        public void Rebase(float maxHealth, float maxStamina, float maxMana, float attack, float defense, bool refill)
        {
            _baseHealth = maxHealth; _baseStamina = maxStamina; _baseMana = maxMana;
            _baseAttack = attack; _baseDefense = defense;
            MaxHealth = maxHealth; MaxStamina = maxStamina; MaxMana = maxMana;
            Attack = attack; Defense = defense;
            if (refill && !IsDead)
            {
                Health = MaxHealth; Stamina = MaxStamina; Mana = MaxMana;
            }
            else
            {
                Health = Math.Min(Health, MaxHealth);
                Stamina = Math.Min(Stamina, MaxStamina);
                Mana = Math.Min(Mana, MaxMana);
            }
        }

        /// <summary>
        /// Corrida: chame depois de Tick, a cada quadro. Gasta stamina por segundo e pausa a regeneração.
        /// Para sozinha quando a stamina acaba, ao bloquear ou ao parar de andar. Devolve true enquanto corre.
        /// </summary>
        public bool TickSprint(float dt, bool wantsToRun, bool moving)
        {
            if (IsDead || _blocking || !wantsToRun || !moving) { IsRunning = false; return false; }
            if (!IsRunning && Stamina < _cfg.SprintMinStamina) return false;
            float cost = _cfg.SprintStaminaPerSec * dt;
            _regenDelay = _cfg.StaminaRegenDelay;
            if (Stamina < cost) { Stamina = 0f; IsRunning = false; return false; }
            Stamina -= cost;
            IsRunning = true;
            return true;
        }

        public float SprintSpeedMultiplier { get { return _cfg.SprintSpeedMultiplier; } }

        public bool TryDodge()
        {
            if (IsDead || _dodgeCooldown > 0f || Stamina < _cfg.DodgeStaminaCost) return false;
            Stamina -= _cfg.DodgeStaminaCost;
            _regenDelay = _cfg.StaminaRegenDelay;
            _invulnTimer = _cfg.DodgeDuration;
            _dodgeCooldown = _cfg.DodgeCooldown;
            _blocking = false;
            return true;
        }

        public void SetBlocking(bool on)
        {
            if (IsDead) { _blocking = false; return; }
            if (on && !_blocking) _blockHeld = 0f;
            _blocking = on;
        }

        /// <summary>Aplica um golpe (dano bruto = ataque × multiplicador do atacante).</summary>
        public HitResult ReceiveHit(float rawDamage)
        {
            HitResult r = new HitResult();
            if (IsDead) { r.Outcome = HitOutcome.AlreadyDead; return r; }
            if (IsInvulnerable) { r.Outcome = HitOutcome.Evaded; return r; }

            float dmg = Mitigate(rawDamage, Defense, _cfg.DefenseConstant);
            HitOutcome outcome = HitOutcome.Damaged;

            if (_blocking)
            {
                if (_blockHeld <= _cfg.ParryWindow)
                {
                    r.Outcome = HitOutcome.Parried;
                    return r;
                }
                float staminaCost = rawDamage * _cfg.BlockStaminaPerDamage;
                if (Stamina >= staminaCost)
                {
                    Stamina -= staminaCost;
                    _regenDelay = _cfg.StaminaRegenDelay;
                    dmg = Math.Max(1f, dmg * (1f - _cfg.BlockReduction));
                    outcome = HitOutcome.Blocked;
                }
                else
                {
                    Stamina = 0f;
                    _blocking = false;
                    outcome = HitOutcome.GuardBroken;
                }
            }

            Health = Math.Max(0f, Health - dmg);
            r.DamageTaken = dmg;
            r.Outcome = IsDead ? HitOutcome.Killed : outcome;
            return r;
        }

        /// <summary>Fúria: aumenta atributos e recupera a vida por completo.</summary>
        public void ApplyFury(FuryProfile p)
        {
            MaxHealth *= p.MaxHealthScale;
            Health = MaxHealth;
            Attack *= p.AttackScale;
            Defense *= p.DefenseScale;
            _invulnTimer = 0f;
        }
    }

    public sealed class FuryProfile
    {
        public float MaxHealthScale = 1.0f;
        public float AttackScale = 1.35f;
        public float DefenseScale = 1.2f;
        public float WindupScale = 0.75f;   // ataques mais rápidos

        /// <summary>Boss normal: uma Fúria; aumenta atributos e cura tudo.</summary>
        public static FuryProfile Normal() { return new FuryProfile(); }
        /// <summary>Boss de evento: duas Fúrias; também aumenta a vida máxima.</summary>
        public static FuryProfile Event() { FuryProfile p = new FuryProfile(); p.MaxHealthScale = 1.25f; return p; }
    }

    /// <summary>
    /// Boss com Fúrias. A Fúria é disparada quando a vida zera (consistente com o prompt dos Bosses de evento:
    /// "ao zerar vida em cada Fúria, recuperam toda a vida"). Ver DECISIONS_PENDING.
    /// </summary>
    public sealed class BossEncounter
    {
        public readonly Combatant Body;
        public readonly BossBrain Brain;
        public readonly int FuriesTotal;
        public readonly FuryProfile Fury;
        public int FuriesUsed { get; private set; }

        public BossEncounter(Combatant body, BossBrain brain, int furiesTotal, FuryProfile fury)
        {
            Body = body; Brain = brain; FuriesTotal = furiesTotal; Fury = fury;
        }

        public HitResult ReceiveHit(float rawDamage)
        {
            HitResult r = Body.ReceiveHit(rawDamage);
            if (Body.IsDead && FuriesUsed < FuriesTotal)
            {
                FuriesUsed++;
                Body.ApplyFury(Fury);
                Brain.WindupScale *= Fury.WindupScale;
                r.Outcome = HitOutcome.FuryTriggered;
            }
            return r;
        }

        /// <summary>Respawn: volta ao estado inicial, com Fúrias disponíveis de novo.</summary>
        public void Reset()
        {
            FuriesUsed = 0;
            Body.ResetToBase();
            Brain.Reset();
        }
    }
}
