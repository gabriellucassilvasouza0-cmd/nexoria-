using System;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    public sealed class EnemyController : MonoBehaviour, IDamageable
    {
        public PlayerController Target;
        public string Kind = "bandit";
        public int Level = 1;
        /// <summary>Inimigo de missão: não reaparece sozinho; o MissionSpawner cuida dos ciclos.</summary>
        public bool IsMissionEnemy;
        /// <summary>Some ao morrer (masmorra: os inimigos só voltam junto com o Boss).</summary>
        public bool DespawnOnDeath;
        /// <summary>Na masmorra, inimigos de áreas fechadas esperam a porta abrir.</summary>
        public bool Dormant;
        /// <summary>Ao reaparecer, sorteia de novo se nasce demoníaco (inimigos do mundo).</summary>
        public bool RerollDemonic;
        public bool Demonic { get; private set; }
        public float MoveSpeed = 3.5f;
        public float RespawnSeconds = 30f;   // inimigos comuns: 30 s (regra do prompt)

        public event Action<EnemyController> Died;

        readonly MeleeBrain _brain = new MeleeBrain();
        Combatant _body;
        EnemyStats _baseStats;
        Renderer _renderer;
        Collider _collider;
        Color _normalColor;
        Color _baseColor;
        Vector3 _home;
        float _respawn;
        float _stun;
        float _flash;
        bool _windup;

        public bool IsAlive { get { return _body != null && !_body.IsDead && !Dormant; } }
        public float HealthFraction { get { return _body == null ? 0f : _body.Health / _body.MaxHealth; } }

        public void Init(PlayerController target, string kind, int level, EnemyStats stats, Color color, bool missionEnemy, bool demonic)
        {
            Target = target;
            Kind = kind;
            Level = level;
            IsMissionEnemy = missionEnemy;
            _baseStats = stats;
            _normalColor = color;
            _renderer = GetComponentInChildren<Renderer>();
            _collider = GetComponentInChildren<Collider>();
            _home = transform.position;
            SetDemonic(demonic);
        }

        /// <summary>Demoníaco (seção 19): mais vida, força e resistência; visual roxo.</summary>
        void SetDemonic(bool demonic)
        {
            Demonic = demonic;
            EnemyStats s = demonic ? DemonicRules.Apply(_baseStats) : _baseStats;
            _body = new Combatant(s.Health, 100f * (demonic ? DemonicRules.StaminaScale : 1f), 0f, s.Attack, s.Defense, new CombatConfig());
            _baseColor = demonic ? new Color(0.45f, 0.12f, 0.55f) : _normalColor;
            if (_renderer != null) _renderer.material.color = _baseColor;
        }

        void Update()
        {
            if (_body == null || Target == null) return;
            float dt = Time.deltaTime;

            if (_body.IsDead)
            {
                _respawn -= dt;
                if (_respawn <= 0f) Respawn();
                return;
            }
            if (Dormant) return;

            _body.Tick(dt);
            _flash -= dt;
            if (_stun > 0f) { _stun -= dt; PaintColor(); return; }

            Vector3 to = Target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            DemonicBehavior behavior = Demonic && Target.State != null
                ? DemonicRules.BehaviorToward(Target.State.Profile.Race) : DemonicBehavior.Attack;
            if (behavior == DemonicBehavior.Ignore) { _windup = false; PaintColor(); return; }   // não ataca Demônios
            if (behavior == DemonicBehavior.Flee && dist < _brain.AggroRange)                      // foge de Anjos
            {
                if (to.sqrMagnitude > 0.01f)
                {
                    Vector3 away = -to.normalized;
                    Vector3 p = transform.position + away * MoveSpeed * 1.1f * dt;
                    p.y = _home.y;
                    transform.position = p;
                    transform.rotation = Quaternion.LookRotation(away, Vector3.up);
                }
                _windup = false;
                PaintColor();
                return;
            }

            AiAction action = _brain.Update(dt, dist, Target.IsAlive);
            if (to.sqrMagnitude > 0.01f && action != AiAction.Idle)
                transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);

            _windup = action == AiAction.Windup;
            if (action == AiAction.Chase)
            {
                Vector3 p = transform.position + to.normalized * MoveSpeed * dt;
                p.y = _home.y;
                transform.position = p;
            }
            else if (action == AiAction.Strike && dist <= _brain.AttackRange + 0.8f)
            {
                HitResult r = Target.ReceiveHit(_body.Attack, transform.position);
                if (r.Outcome == HitOutcome.Parried) _stun = 1.5f;   // parry atordoa o inimigo
            }
            PaintColor();
        }

        void PaintColor()
        {
            if (_renderer == null) return;
            Color c = _baseColor;
            if (_windup) c = Color.yellow;           // telegrafa o golpe
            if (_stun > 0f) c = Color.cyan;
            if (_flash > 0f) c = Color.white;
            _renderer.material.color = c;
        }

        public HitResult ReceiveHit(float rawDamage, Vector3 attackerPosition)
        {
            if (Dormant) { HitResult none = new HitResult(); none.Outcome = HitOutcome.AlreadyDead; return none; }
            HitResult r = _body.ReceiveHit(rawDamage);
            _flash = 0.1f;
            if (r.Outcome == HitOutcome.Killed) Die();
            return r;
        }

        void Die()
        {
            // Protótipo com 1 jogador: o alvo é quem deu o golpe final. No online o servidor registra o último atacante.
            Target.OnEnemyKilled(this);
            if (Died != null) Died(this);
            if (IsMissionEnemy || DespawnOnDeath)
            {
                Destroy(gameObject);
                return;
            }
            _respawn = RespawnSeconds;
            if (_renderer != null) _renderer.enabled = false;
            if (_collider != null) _collider.enabled = false;
        }

        void Respawn()
        {
            if (RerollDemonic) SetDemonic(DemonicRules.RollDemonic(EnemyFactory.Rng));
            else _body.ResetToBase();
            _brain.Reset();
            transform.position = _home;
            _stun = 0f;
            if (_renderer != null) _renderer.enabled = true;
            if (_collider != null) _collider.enabled = true;
        }
    }

    /// <summary>Cria inimigos com primitivas (sem assets). As cores identificam o tipo; demoníacos ficam roxos.</summary>
    public static class EnemyFactory
    {
        public static readonly IRandomSource Rng = new SeededRandomSource(Environment.TickCount);

        static Color ColorOf(string kind)
        {
            switch (kind)
            {
                case "brute": return new Color(0.55f, 0.32f, 0.18f);
                case "raider": return new Color(0.85f, 0.5f, 0.15f);
                case "wolf": return new Color(0.43f, 0.42f, 0.4f);
                case "forest_spider": return new Color(0.17f, 0.16f, 0.2f);
                case "skeleton": return new Color(0.91f, 0.89f, 0.82f);
                case "ghoul": return new Color(0.37f, 0.48f, 0.29f);
                case "wraith": return new Color(0.62f, 0.7f, 0.78f);
                case "thorn_beast": return new Color(0.25f, 0.42f, 0.23f);
                case "sentinel": return new Color(0.84f, 0.9f, 0.89f);
                case "shade": return new Color(0.23f, 0.18f, 0.36f);
            }
            return new Color(0.8f, 0.2f, 0.2f);
        }

        static float ScaleOf(string kind)
        {
            return kind == "brute" || kind == "thorn_beast" ? 1.3f : kind == "forest_spider" || kind == "wolf" ? 0.8f : 1f;
        }

        public static EnemyController Create(string kind, int level, Vector3 groundPosition, PlayerController target, bool missionEnemy, bool demonic)
        {
            float scale = ScaleOf(kind);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = Loc.T("enemy." + kind) + " " + Loc.F("ui.level_short", level);
            go.transform.localScale = new Vector3(scale, scale, scale);
            go.transform.position = new Vector3(groundPosition.x, groundPosition.y + scale, groundPosition.z);

            EnemyStats stats = EnemyScaling.For(level);
            if (kind == "brute") { stats.Health *= 1.6f; stats.Attack *= 1.3f; }

            EnemyController e = go.AddComponent<EnemyController>();
            e.Init(target, kind, level, stats, ColorOf(kind), missionEnemy, demonic);
            return e;
        }
    }
}
