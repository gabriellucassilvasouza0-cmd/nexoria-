using System;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Boss de campo ou de masmorra. Padrões e Fúria vêm do Core (BossBrain, BossEncounter).
    /// ManagedRespawn = true na masmorra: quem cuida da volta do Boss é o DungeonRun (3 min, todos ao início).
    /// </summary>
    public sealed class BossController : MonoBehaviour, IDamageable
    {
        public PlayerController Target;
        public string NameKey = "boss.stone_guardian";
        public int Level = 5;
        public bool Demonic;
        public float MoveSpeed = 3f;
        public float RespawnSeconds = 180f;
        /// <summary>Na masmorra o Boss espera a sala abrir.</summary>
        public bool Dormant;
        public bool ManagedRespawn;
        public string BossName { get { return Loc.T(NameKey); } }

        public event Action<BossController> Died;

        public BossEncounter Encounter { get; private set; }
        public bool IsAlive { get { return Encounter != null && !Encounter.Body.IsDead && !Dormant; } }
        public bool IsDefeated { get { return Encounter != null && Encounter.Body.IsDead; } }
        public bool InFury { get { return Encounter != null && Encounter.FuriesUsed > 0; } }

        Renderer _renderer;
        Collider _collider;
        Color _baseColor;
        Vector3 _home;
        Vector3 _baseScale;
        float _respawn;
        float _flash;
        BossAction _lastAction;

        public void Init(PlayerController target, string nameKey, int level, EnemyStats stats, Color color)
        {
            Target = target;
            NameKey = nameKey;
            Level = level;
            Combatant body = new Combatant(stats.Health, 100f, 0f, stats.Attack, stats.Defense, new CombatConfig());
            Encounter = new BossEncounter(body, new BossBrain(), 1, FuryProfile.Normal());
            _renderer = GetComponentInChildren<Renderer>();
            _collider = GetComponentInChildren<Collider>();
            _baseColor = color;
            _home = transform.position;
            _baseScale = transform.localScale;
            Paint();
        }

        void Update()
        {
            if (Encounter == null || Target == null) return;
            float dt = Time.deltaTime;
            Combatant body = Encounter.Body;

            if (body.IsDead)
            {
                if (ManagedRespawn) return;
                _respawn -= dt;
                if (_respawn <= 0f) Respawn();
                return;
            }
            if (Dormant) return;

            body.Tick(dt);
            _flash -= dt;

            Vector3 to = Target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            BossAction action = Encounter.Brain.Update(dt, dist, Target.IsAlive);
            _lastAction = action;

            if (to.sqrMagnitude > 0.01f && action != BossAction.Idle)
                transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);

            switch (action)
            {
                case BossAction.Chase:
                    Vector3 p = transform.position + to.normalized * MoveSpeed * dt;
                    p.y = _home.y;
                    transform.position = p;
                    break;
                case BossAction.StrikeSlash:
                case BossAction.StrikeSlam:
                    if (dist <= Encounter.Brain.CurrentStrikeRadius)
                        Target.ReceiveHit(body.Attack * Encounter.Brain.CurrentMultiplier, transform.position);
                    break;
            }
            Paint();
        }

        void Paint()
        {
            if (_renderer == null) return;
            Color c = InFury ? new Color(0.6f, 0.1f, 0.8f) : _baseColor;
            if (_lastAction == BossAction.TelegraphSlash) c = Color.yellow;
            if (_lastAction == BossAction.TelegraphSlam) c = new Color(1f, 0.45f, 0f);
            if (_flash > 0f) c = Color.white;
            _renderer.material.color = c;
        }

        public HitResult ReceiveHit(float rawDamage, Vector3 attackerPosition)
        {
            HitResult r = Encounter.ReceiveHit(rawDamage);
            _flash = 0.08f;
            if (r.Outcome == HitOutcome.FuryTriggered)
            {
                HudController.Toast(Loc.F("toast.fury", BossName));
                transform.localScale = _baseScale * 1.15f;
            }
            else if (r.Outcome == HitOutcome.Killed) Die();
            return r;
        }

        void Die()
        {
            // Ouro, XP e baú (1 rubi, 30% poção, 1% lendária; demoníaco soma 1 a 5 rubis): LootRules.ForBoss (Core).
            HudController.Toast(Loc.F("toast.boss_down", BossName));
            Target.OnBossKilled(Level, Demonic);
            _respawn = RespawnSeconds;
            if (_renderer != null) _renderer.enabled = false;
            if (_collider != null) _collider.enabled = false;
            if (Died != null) Died(this);
        }

        void Respawn()
        {
            Encounter.Reset();
            transform.position = _home;
            transform.localScale = _baseScale;
            if (_renderer != null) _renderer.enabled = true;
            if (_collider != null) _collider.enabled = true;
        }
    }
}
