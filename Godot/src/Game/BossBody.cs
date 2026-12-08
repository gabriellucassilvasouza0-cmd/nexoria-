using System;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Visual;
using Nexoria.GodotApp.World;

using Nexoria.GodotApp.Ui;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Boss de campo ou de masmorra. Padrões e Fúria vêm do Core (BossBrain, BossEncounter). Bosses não ficam atordoados.
    /// ManagedRespawn = true na masmorra: quem cuida da volta é o DungeonRun (3 min, todos ao início).
    /// </summary>
    public partial class BossBody : Node3D, IHittable
    {
        bool _culled;
        public PlayerBody Target;
        public string NameKey = "boss.stone_guardian";
        public int Level = 5;
        public bool Demonic;
        public float MoveSpeed = 3f;
        public float RespawnSeconds = 180f;
        public bool Dormant;
        public bool ManagedRespawn;
        public string BossName { get { return Loc.T(NameKey); } }

        public event Action<BossBody> Died;

        public BossEncounter Encounter { get; private set; }
        public bool IsAlive { get { return Encounter != null && !Encounter.Body.IsDead && !Dormant; } }
        public bool IsDefeated { get { return Encounter != null && Encounter.Body.IsDead; } }
        public bool InFury { get { return Encounter != null && Encounter.FuriesUsed > 0; } }
        public Vector3 Where { get { return GlobalPosition; } }
        public float Radius { get { return 1.2f * _size * Scale.X; } }

        Rig _rig;
        float _size = 2.4f, _animDt;
        Color _baseColor;
        Vector3 _home, _baseScale;
        float _respawn, _flash;
        BossAction _lastAction;

        public void Init(PlayerBody target, string nameKey, int level, EnemyStats stats, Color color, float size)
        {
            Target = target; NameKey = nameKey; Level = level;
            Combatant body = new Combatant(stats.Health, 100f, 0f, stats.Attack, stats.Defense, new CombatConfig());
            Encounter = new BossEncounter(body, new BossBrain(), 1, FuryProfile.Normal());
            _baseColor = color;
            _size = size;
            _rig = Bosses.ForName(nameKey, color);   // o modelo já traz o tamanho próprio; o nó fica em escala 1 (a fúria cresce 15%)
            _rig.Lite();
            AddChild(_rig.Root);
            _home = Position;
            _baseScale = Scale;
            Paint();
            Targets.Add(this);
        }

        public override void _ExitTree() { Targets.Remove(this); }

        public override void _Process(double delta)
        {
            if (Encounter == null || Target == null) return;
            float dt = (float)delta;
            _animDt = dt;
            Combatant body = Encounter.Body;

            if (body.IsDead)
            {
                if (ManagedRespawn) return;
                _respawn -= dt;
                if (_respawn <= 0f) Respawn();
                return;
            }
            if (Dormant) return;
            if (Culling.IsFar(this, Target.GlobalPosition, ref _culled)) return;

            body.Tick(dt);
            _flash -= dt;

            Vector3 to = Target.GlobalPosition - GlobalPosition;
            to.Y = 0f;
            float dist = to.Length();
            bool reachable = Target.IsAlive && !Target.Airborne;
            BossAction action = Encounter.Brain.Update(dt, dist, reachable);
            _lastAction = action;
            if (to.LengthSquared() > 0.01f && action != BossAction.Idle) Rotation = new Vector3(0f, Mathf.Atan2(to.X, to.Z), 0f);

            switch (action)
            {
                case BossAction.Chase:
                    Vector3 step = to.Normalized() * MoveSpeed * dt;
                    Position = new Vector3(Position.X + step.X, _home.Y, Position.Z + step.Z);
                    break;
                case BossAction.StrikeSlash:
                case BossAction.StrikeSlam:
                    if (dist <= Encounter.Brain.CurrentStrikeRadius && reachable)
                        Target.ReceiveHit(body.Attack * Encounter.Brain.CurrentMultiplier, GlobalPosition, 0f);
                    break;
            }
            Paint();
        }

        void Paint()
        {
            Material o = null;
            if (InFury) o = Toon.Overlay(new Color(0.6f, 0.1f, 0.8f), 0.24f);
            if (_lastAction == BossAction.TelegraphSlash) o = Toon.Overlay(new Color(1f, 0.85f, 0.1f), 0.26f);
            if (_lastAction == BossAction.TelegraphSlam) o = Toon.Overlay(new Color(1f, 0.45f, 0f), 0.3f);
            if (_flash > 0f) o = Toon.Overlay(Colors.White, 0.7f);
            _rig.SetOverlay(o);
            if (_lastAction == BossAction.StrikeSlash || _lastAction == BossAction.StrikeSlam) _rig.Swing = 0.25f;
            Poses.Animate(_rig, GlobalPosition, _animDt, Scale.X);
        }

        public HitResult ReceiveHit(float rawDamage, Vector3 from, float stunSeconds)
        {
            HitResult r = Encounter.ReceiveHit(rawDamage);
            _flash = 0.08f;
            if (r.Outcome == HitOutcome.FuryTriggered)
            {
                Hud.Toast(Loc.F("toast.fury", BossName));
                Scale = _baseScale * 1.15f;
            }
            else if (r.Outcome == HitOutcome.Killed) Die();
            return r;
        }

        void Die()
        {
            // Ouro, XP e baú (1 rubi, 30% poção, 1% lendária, 2% pergaminho de estilo; demoníaco soma rubis): LootRules.ForBoss (Core).
            Hud.Toast(Loc.F("toast.boss_down", BossName));
            Target.OnBossKilled(Level, Demonic);
            _respawn = RespawnSeconds;
            Visible = false;
            if (Died != null) Died(this);
        }

        public void Respawn()
        {
            Encounter.Reset();
            Position = _home;
            Scale = _baseScale;
            _culled = false; Visible = true;
        }
    }
}
