using System;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Visual;
using Nexoria.GodotApp.World;

namespace Nexoria.GodotApp.Game
{
    /// <summary>Inimigo comum. Cérebro (MeleeBrain), corpo (Combatant) e regras de demoníaco vêm do Core.</summary>
    public partial class EnemyBody : Node3D, IHittable
    {
        public PlayerBody Target;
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

        public event Action<EnemyBody> Died;

        readonly MeleeBrain _brain = new MeleeBrain();
        Combatant _body;
        EnemyStats _baseStats;
        Rig _rig;
        Color _normalColor, _baseColor;
        Vector3 _home;
        float _scale = 1f, _respawn, _stun, _flash, _animDt;
        bool _windup, _culled;
        float _accDt; int _tick;

        public bool IsAlive { get { return _body != null && !_body.IsDead && !Dormant; } }
        public Vector3 Where { get { return GlobalPosition; } }
        public float Radius { get { return 0.5f * _scale; } }
        public float HealthFraction { get { return _body == null ? 0f : _body.Health / _body.MaxHealth; } }

        public void Init(PlayerBody target, string kind, int level, EnemyStats stats, Color color, float scale, bool missionEnemy, bool demonic)
        {
            Target = target; Kind = kind; Level = level; IsMissionEnemy = missionEnemy;
            _baseStats = stats; _normalColor = color; _scale = scale;
            _rig = Creatures.Enemy(kind) ?? Creatures.Enemy("bandit");
            _rig.Lite();
            AddChild(_rig.Root);
            _home = Position;
            SetDemonic(demonic);
            Targets.Add(this);
            CreatureLod.All.Add(this);
        }

        public override void _ExitTree() { Targets.Remove(this); CreatureLod.All.Remove(this); }

        /// <summary>Chamado pelo CreatureLod: false = oculto e parado (longe ou fora do limite de ativos).</summary>
        public void SetLod(bool active)
        {
            if (_body == null || _body.IsDead) return;
            if (active == !_culled) return;
            _culled = !active;
            Visible = active;
        }

        /// <summary>Demoníaco (seção 19): mais vida, força e resistência; visual roxo.</summary>
        void SetDemonic(bool demonic)
        {
            Demonic = demonic;
            EnemyStats s = demonic ? DemonicRules.Apply(_baseStats) : _baseStats;
            _body = new Combatant(s.Health, 100f * (demonic ? DemonicRules.StaminaScale : 1f), 0f, s.Attack, s.Defense, new CombatConfig());
            _baseColor = demonic ? new Color(0.45f, 0.12f, 0.55f) : _normalColor;
        }

        public override void _Process(double delta)
        {
            if (_body == null || Target == null) return;
            float dt = (float)delta;
            _animDt = dt;

            if (_body.IsDead)
            {
                _respawn -= dt;
                if (_respawn <= 0f) Respawn();
                return;
            }
            if (Dormant) return;
            if (_culled) return;   // fora do grupo ativo (CreatureLod)

            _body.Tick(dt);
            _flash -= dt;
            if (_stun > 0f) { _stun -= dt; Paint(); return; }

            Vector3 to = Target.GlobalPosition - GlobalPosition;
            to.Y = 0f;
            float dist = to.Length();

            DemonicBehavior behavior = Demonic && Target.State != null ? DemonicRules.BehaviorToward(Target.State.Profile.Race) : DemonicBehavior.Attack;
            if (behavior == DemonicBehavior.Ignore) { _windup = false; Paint(); return; }   // não ataca Demônios
            if (behavior == DemonicBehavior.Flee && dist < _brain.AggroRange)                  // foge de Anjos
            {
                if (to.LengthSquared() > 0.01f)
                {
                    Vector3 away = -to.Normalized();
                    Position = new Vector3(Position.X + away.X * MoveSpeed * 1.1f * dt, _home.Y, Position.Z + away.Z * MoveSpeed * 1.1f * dt);
                    Rotation = new Vector3(0f, Mathf.Atan2(away.X, away.Z), 0f);
                }
                _windup = false;
                Paint();
                return;
            }

            // Jogador voando alto: o inimigo não alcança (regra do voo), então só observa.
            bool reachable = Target.IsAlive && !Target.Airborne;
            AiAction action = _brain.Update(dt, dist, reachable);
            if (to.LengthSquared() > 0.01f && action != AiAction.Idle) Rotation = new Vector3(0f, Mathf.Atan2(to.X, to.Z), 0f);

            _windup = action == AiAction.Windup;
            if (action == AiAction.Chase)
            {
                Vector3 step = to.Normalized() * MoveSpeed * dt;
                Position = new Vector3(Position.X + step.X, _home.Y, Position.Z + step.Z);
            }
            else if (action == AiAction.Strike && dist <= _brain.AttackRange + 0.8f && reachable)
            {
                _rig.Swing = 0.25f;
                HitResult r = Target.ReceiveHit(_body.Attack, GlobalPosition, 0f);
                if (r.Outcome == HitOutcome.Parried) _stun = 1.5f;   // aparar atordoa o inimigo
            }
            Paint();
        }

        void Paint()
        {
            // camada de cor por cima do modelo: roxo = demoníaco, amarelo = golpe vindo, ciano = atordoado, branco = acertado
            Material o = null;
            if (Demonic) o = Toon.Overlay(new Color(0.55f, 0.1f, 0.7f), 0.22f);
            if (_windup) o = Toon.Overlay(new Color(1f, 0.85f, 0.1f), 0.26f);
            if (_stun > 0f) o = Toon.Overlay(new Color(0.2f, 0.8f, 0.95f), 0.28f);
            if (_flash > 0f) o = Toon.Overlay(Colors.White, 0.7f);
            _rig.SetOverlay(o);
            // a partir de 25 m a animação roda em quadros alternados (o tempo acumulado é aplicado de uma vez)
            bool mid = Target != null && (Target.GlobalPosition - GlobalPosition).LengthSquared() > 625f;
            if (mid && (++_tick & 1) == 1) { _accDt += _animDt; return; }
            Poses.Animate(_rig, GlobalPosition, _animDt + _accDt);
            _accDt = 0f;
        }

        public HitResult ReceiveHit(float rawDamage, Vector3 from, float stunSeconds)
        {
            if (Dormant) { HitResult none = new HitResult(); none.Outcome = HitOutcome.AlreadyDead; return none; }
            HitResult r = _body.ReceiveHit(rawDamage);
            _flash = 0.1f;
            if (stunSeconds > 0f) _stun = Mathf.Max(_stun, stunSeconds);
            if (r.Outcome == HitOutcome.Killed) Die();
            return r;
        }

        void Die()
        {
            Target.OnEnemyKilled(this);
            if (Died != null) Died(this);
            if (IsMissionEnemy || DespawnOnDeath) { QueueFree(); return; }
            _respawn = RespawnSeconds;
            Visible = false;
        }

        void Respawn()
        {
            if (RerollDemonic) SetDemonic(DemonicRules.RollDemonic(EnemyFactory.Rng));
            else _body.ResetToBase();
            _brain.Reset();
            Position = _home;
            _stun = 0f;
            _culled = false; Visible = true;
        }
    }

    /// <summary>Cria inimigos com formas simples. As cores identificam o tipo; demoníacos ficam roxos.</summary>
    public static class EnemyFactory
    {
        public static readonly IRandomSource Rng = new SeededRandomSource(System.Environment.TickCount);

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

        public static EnemyBody Create(Node parent, string kind, int level, Vector3 groundPosition, PlayerBody target, bool missionEnemy, bool demonic)
        {
            EnemyStats stats = EnemyScaling.For(level);
            if (kind == "brute") { stats.Health *= 1.6f; stats.Attack *= 1.3f; }
            EnemyBody e = new EnemyBody { Name = kind, Position = new Vector3(groundPosition.X, groundPosition.Y, groundPosition.Z) };
            parent.AddChild(e);
            e.Init(target, kind, level, stats, ColorOf(kind), ScaleOf(kind), missionEnemy, demonic);
            return e;
        }
    }
}
