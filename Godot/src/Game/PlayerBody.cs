using System;
using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Visual;
using Nexoria.GodotApp.App;
using Nexoria.GodotApp.World;

using Nexoria.GodotApp.Ui;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Corpo do jogador. Regras (atributos, inventário, evolução, recompensas, poderes) ficam no Core (PlayerState, PowerState);
    /// aqui só movimento, golpes e apresentação. Mesmas contas de dano do servidor.
    /// </summary>
    public partial class PlayerBody : CharacterBody3D, IHittable
    {
        public InputState Reader;
        public Camera3D Cam;
        /// <summary>Mira automática: vira para o inimigo mais perto ao atacar (opção no menu).</summary>
        public bool AutoAim = true;
        public float BaseMoveSpeed = 6f, DodgeSpeed = 11f, DodgeTime = 0.3f, RespawnSeconds = 3f;

        public PlayerState State { get; private set; }
        public Combatant Combat { get; private set; }
        public DerivedStats Stats { get; private set; }
        public readonly PowerState Powers = new PowerState();
        public bool IsAlive { get { return Combat != null && !Combat.IsDead; } }
        public Vector3 Where { get { return GlobalPosition; } }
        public float Radius { get { return 0.45f; } }
        /// <summary>Voando alto o bastante: golpes corpo a corpo de inimigos não alcançam.</summary>
        public bool Airborne { get { return Powers.Airborne; } }
        /// <summary>Direção para onde o personagem olha (0 = +Z).</summary>
        public float Yaw { get { return _visual.Rotation.Y; } }

        public event Action<RewardReport> Rewarded;

        readonly CombatConfig _cfg = new CombatConfig();
        readonly List<IHittable> _hits = new List<IHittable>();
        Node3D _visual;
        Rig _rig;
        string _builtRace;
        bool _builtFemale;
        int _gearVersion = -1;
        string _weaponId;
        Node3D _weaponNode;
        Vector3 _spawn, _dodgeDir;
        float _dodgeLeft, _vy, _deadTimer, _flash;
        int _statsKey = int.MinValue;

        public void Init(InputState reader, Camera3D cam, PlayerState state, Vector3 spawn)
        {
            Reader = reader; Cam = cam; State = state; _spawn = spawn;
            Name = "Jogador";
            Position = spawn;
            CollisionShape3D cs = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.45f, Height = 2f }, Position = new Vector3(0f, 1f, 0f) };
            AddChild(cs);
            _visual = new Node3D { Name = "Visual" };
            AddChild(_visual);
            BuildModel();
            Combat = new Combatant(1f, 1f, 1f, 1f, 0f, _cfg);
            RefreshStats(true);
            Targets.Add(this);
        }

        public override void _ExitTree() { Targets.Remove(this); }

        /// <summary>Monta (ou remonta, se a raça ou o corpo mudou) o modelo articulado da raça atual.</summary>
        void BuildModel()
        {
            string race = State.Profile.Race.ToString();
            bool female = Settings.GetString("body", "m") == "f";
            if (_rig != null) { _rig.Root.QueueFree(); _rig = null; }
            _rig = Races.Player(race, female);
            _visual.AddChild(_rig.Root);
            _builtRace = race; _builtFemale = female;
            _gearVersion = -1; _weaponId = null; _weaponNode = null;
            RefreshGear();
        }

        /// <summary>Veste armadura/manto e põe a arma na mão quando o equipamento muda.</summary>
        void RefreshGear()
        {
            Equipment eq = State.Equipment;
            _gearVersion = eq.Version;
            ItemStack a = eq.Get(EquipSlot.Armor), c = eq.Get(EquipSlot.Cloak), w = eq.Get(EquipSlot.Weapon);
            Gear.Apply(_rig, a == null ? null : a.ItemId, c == null ? null : c.ItemId);
            string wid = w == null ? null : w.ItemId;
            if (wid == _weaponId && _weaponNode != null) return;
            if (_weaponNode != null) { _weaponNode.QueueFree(); _weaponNode = null; }
            _weaponId = wid;
            string type = wid == null ? null : Gear.TypeOf(wid);
            if (type != null) { _weaponNode = Gear.Weapon(type, wid); _rig.Hand.AddChild(_weaponNode); }
        }

        int StatsKey { get { return State.StatsVersion * 4 + (Powers.FormActive ? 1 : 0) + (Powers.Flying ? 2 : 0); } }

        void RefreshStats(bool refill)
        {
            Stats = Powers.Apply(State.ComputeStats(), State.Profile.Race);
            Combat.Rebase(Stats.MaxHealth, Stats.MaxStamina, Stats.MaxMana, Stats.Attack, Stats.Defense, refill);
            _statsKey = StatsKey;
        }

        public override void _PhysicsProcess(double delta)
        {
            if (Combat == null || Reader == null) return;
            float dt = (float)delta;

            State.TickBuffs(dt);
            bool wasForm = Powers.FormActive;
            Powers.Tick(dt);
            Powers.TickFlight(Combat, dt);
            if (wasForm && !Powers.FormActive) Hud.Toast(Loc.T("pow.form_off"));
            if (StatsKey != _statsKey) RefreshStats(false);

            _flash -= dt;
            if (State.Profile.Race.ToString() != _builtRace || (Settings.GetString("body", "m") == "f") != _builtFemale) BuildModel();
            else if (State.Equipment.Version != _gearVersion) RefreshGear();
            _rig.SetOverlay(_flash > 0f ? Toon.Overlay(Colors.White, 0.7f) : Powers.FormActive ? Toon.Overlay(new Color(0.95f, 0.75f, 0.2f), 0.3f) : null);
            _visual.Position = new Vector3(0f, Powers.Altitude, 0f);
            _rig.Blocking = Combat.IsBlocking;
            Poses.Animate(_rig, GlobalPosition, dt);
            _rig.Root.Rotation = Combat.IsDead ? new Vector3(-1.45f, 0f, 0f) : Vector3.Zero;   // caído quando morto
            _rig.Root.Position = Combat.IsDead ? new Vector3(0f, 0.2f, 0f) : Vector3.Zero;

            if (Combat.IsDead)
            {
                _deadTimer += dt;
                if (_deadTimer >= RespawnSeconds) Respawn();
                return;
            }

            Combat.Tick(dt);
            bool blocked = Reader.Blocked;
            Combat.SetBlocking(!blocked && Reader.BlockHeld && _dodgeLeft <= 0f && !Powers.Airborne);

            Basis cb = Cam.GlobalTransform.Basis;
            Vector3 fwd = -cb.Z; fwd.Y = 0f; fwd = fwd.Normalized();
            Vector3 right = cb.X; right.Y = 0f; right = right.Normalized();
            Vector3 dir = blocked ? Vector3.Zero : fwd * Reader.Move.Y + right * Reader.Move.X;

            Combat.TickSprint(dt, !blocked && Reader.Run, dir.LengthSquared() > 0.01f && _dodgeLeft <= 0f);
            if (!blocked && Reader.DodgePressed && Combat.TryDodge())
            {
                _dodgeDir = dir.LengthSquared() > 0.01f ? dir.Normalized() : Forward;
                _dodgeLeft = DodgeTime;
            }

            Vector3 vel;
            if (_dodgeLeft > 0f)
            {
                _dodgeLeft -= dt;
                vel = _dodgeDir * DodgeSpeed;
            }
            else
            {
                float speed = BaseMoveSpeed * Stats.MoveSpeedMultiplier;
                if (Combat.IsBlocking) speed *= 0.4f;
                if (Combat.IsRunning) speed *= Combat.SprintSpeedMultiplier;
                vel = dir * speed;
                if (dir.LengthSquared() > 0.01f)
                    _visual.Rotation = new Vector3(0f, Mathf.LerpAngle(_visual.Rotation.Y, Mathf.Atan2(dir.X, dir.Z), Mathf.Min(1f, 15f * dt)), 0f);
            }

            _vy = IsOnFloor() ? -1f : _vy - 20f * dt;
            vel.Y = _vy;
            Velocity = vel;
            MoveAndSlide();

            if (blocked) return;
            if (Reader.AttackPressed) Attack();
            if (Reader.SupremePressed) RaceSupreme();
            if (Reader.ArmPressed) ArmSupreme();
            if (Reader.FormPressed) Form();
            if (Reader.FlyPressed) Fly();
        }

        Vector3 Forward { get { float y = Yaw; return new Vector3(Mathf.Sin(y), 0f, Mathf.Cos(y)); } }

        void Face(Vector3 point)
        {
            Vector3 to = point - GlobalPosition;
            to.Y = 0f;
            if (to.LengthSquared() > 0.01f) _visual.Rotation = new Vector3(0f, Mathf.Atan2(to.X, to.Z), 0f);
        }

        void FaceCamera()
        {
            Vector3 look = -Cam.GlobalTransform.Basis.Z;
            look.Y = 0f;
            if (look.LengthSquared() > 0.01f) _visual.Rotation = new Vector3(0f, Mathf.Atan2(look.X, look.Z), 0f);
        }

        // ---------------- Golpe normal ----------------
        void Attack()
        {
            WeaponProfile w = State.CurrentWeaponProfile;
            float mult;
            if (!Combat.TryAttack(w, out mult))
            {
                if (w.Magic && Combat.Mana < w.ManaCost) Hud.Toast(Loc.T("toast.no_mana"));
                return;
            }
            if (State.EquippedWeapon == null) Poses.Strike(_rig, State.Style, w.CooldownScale);   // luta de punho/chute: combo do estilo
            else _rig.Swing = 0.25f;
            if (w.Ranged) Ranged(w, mult);
            else Melee(w, mult);
        }

        void Melee(WeaponProfile w, float mult)
        {
            if (Powers.Airborne) { Hud.Toast(Loc.T("pow.fly_melee")); return; }
            if (AutoAim) { IHittable t = Targets.Nearest(GlobalPosition, 6f, this); if (t != null) Face(t.Where); }
            float reach = Mathf.Max(1.2f, w.Range);
            Vector3 center = GlobalPosition + Forward * (reach * 0.8f + 0.4f);
            Targets.InRadius(center, reach, this, _hits);
            foreach (IHittable h in _hits) h.ReceiveHit(Combat.Attack * mult, GlobalPosition, 0f);
        }

        /// <summary>Arco (físico, acerto por Precisão) e cajado/grimório (mágico, usa mana e Inteligência).</summary>
        void Ranged(WeaponProfile w, float mult)
        {
            if (AutoAim) { IHittable t = Targets.Nearest(GlobalPosition, w.Range, this); if (t != null) Face(t.Where); else FaceCamera(); }
            else FaceCamera();
            Vector3 origin = GlobalPosition + new Vector3(0f, 1.2f + Powers.Altitude, 0f);
            float dist;
            IHittable target = Targets.FirstAlong(GlobalPosition, Forward, w.Range, 0.5f, this, out dist);
            Fx.Tracer(GetParent(), origin, origin + Forward * dist, w.Magic ? new Color(0.5f, 0.6f, 1f) : new Color(0.95f, 0.85f, 0.5f));
            if (target == null) return;
            if (!w.Magic && GD.Randf() > Stats.RangedHitChance) { Hud.Toast(Loc.T("toast.miss")); return; }
            target.ReceiveHit((w.Magic ? Stats.MagicPower : Combat.Attack) * mult, GlobalPosition, 0f);
        }

        // ---------------- Poderes (G, T, H, Y) ----------------
        void RaceSupreme()
        {
            RacePower pw;
            PowerResult r = Powers.TrySupreme(State, Combat, out pw);
            if (r != PowerResult.Ok) { Hud.Toast(PowerMessage(r, Powers.SupremeCooldown, "pow.locked_sup")); return; }
            float raw = Mathf.Max(Combat.Attack, Stats.MagicPower) * pw.SupremeDamage;
            Fx.Ring(GetParent(), GlobalPosition, pw.SupremeRadius, new Color(1f, 0.82f, 0.45f, 0.55f));
            Targets.InRadius(GlobalPosition, pw.SupremeRadius, this, _hits);
            foreach (IHittable h in _hits) h.ReceiveHit(raw, GlobalPosition, 0f);
            Hud.Toast(Loc.T("pow." + pw.SupremeId));
        }

        void ArmSupreme()
        {
            SupremeDef d;
            PowerResult r = Powers.TryArmSupreme(State, Combat, out d);
            if (r != PowerResult.Ok) { Hud.Toast(PowerMessage(r, Powers.ArmCooldown, "pow.locked_arm")); return; }
            if (AutoAim) { IHittable t = Targets.Nearest(GlobalPosition, d.Reach + d.Offset + 2f, this); if (t != null) Face(t.Where); }
            Color c = Prims.Hex(d.Color); c.A = 0.55f;
            float yaw = Yaw;
            Vector3 fwd = Forward;
            if (d.Shape == SupremeShape.Circle) Fx.Ring(GetParent(), GlobalPosition + fwd * d.Offset, d.Reach, c);
            else Fx.Strip(GetParent(), GlobalPosition, yaw, d.Reach, d.Shape == SupremeShape.Line ? SupremeArea.LineHalfWidth * 2f : d.Reach * 1.3f, c);
            float raw = (d.Magic ? Stats.MagicPower : Combat.Attack) * d.Damage;
            Targets.InSupreme(d, GlobalPosition, yaw, this, _hits);
            foreach (IHittable h in _hits) h.ReceiveHit(raw, GlobalPosition, d.Stun);
            Hud.Toast(Loc.T("sup." + d.Id + ".name"));
        }

        void Form()
        {
            PowerResult r = Powers.TryForm(State, Combat);
            if (r != PowerResult.Ok) { Hud.Toast(PowerMessage(r, Powers.FormCooldown, "pow.locked_form")); return; }
            RefreshStats(false);
            Fx.Ring(GetParent(), GlobalPosition, 3f, new Color(1f, 0.9f, 0.5f, 0.6f), 0.8f);
            Hud.Toast(Loc.T("pow.form_on." + State.Profile.Race));
        }

        void Fly()
        {
            bool was = Powers.Flying;
            PowerResult r = Powers.ToggleFlight(State, Combat);
            if (r == PowerResult.Locked) Hud.Toast(Loc.T("pow.fly_locked"));
            else if (r == PowerResult.NoMana) Hud.Toast(Loc.T("toast.no_stamina"));
            else if (r == PowerResult.Ok) Hud.Toast(Loc.T(was ? "pow.fly_off" : "pow.fly_on"));
        }

        static string PowerMessage(PowerResult r, float cooldown, string lockedKey)
        {
            switch (r)
            {
                case PowerResult.Locked: return Loc.T(lockedKey);
                case PowerResult.Cooldown: return Loc.F("pow.cooldown", Mathf.CeilToInt(cooldown));
                case PowerResult.NoMana: return Loc.T("toast.no_mana");
            }
            return Loc.T("pow." + r);
        }

        // ---------------- Receber golpe / recompensas ----------------
        public HitResult ReceiveHit(float rawDamage, Vector3 from, float stunSeconds)
        {
            HitResult r = Combat.ReceiveHit(rawDamage);
            switch (r.Outcome)
            {
                case HitOutcome.Parried: Hud.Toast(Loc.T("toast.parry")); break;
                case HitOutcome.Evaded: break;
                case HitOutcome.Killed:
                    Hud.Toast(Loc.T("toast.player_down"));
                    _deadTimer = 0f;
                    Powers.Flying = false;
                    break;
                case HitOutcome.Blocked: _flash = 0.05f; break;
                default: _flash = 0.12f; break;
            }
            return r;
        }

        /// <summary>Inimigo comum: XP e ouro para quem deu o golpe final (seção 21).</summary>
        public void OnEnemyKilled(EnemyBody enemy) { HandleReward(State.GrantEnemyKill(enemy.Level, enemy.IsMissionEnemy, enemy.Demonic)); }

        public void OnBossKilled(int bossLevel, bool demonic) { HandleReward(State.GrantBossKill(bossLevel, demonic)); }

        public void Teleport(Vector3 position)
        {
            GlobalPosition = position;
            Velocity = Vector3.Zero;
            _vy = 0f;
            _dodgeLeft = 0f;
        }

        public void SetRespawnPoint(Vector3 position) { _spawn = position; }

        void HandleReward(RewardReport rep)
        {
            if (rep.LevelsGained > 0)
            {
                RefreshStats(true);   // subir de nível recupera tudo
                Hud.Toast(Loc.F("toast.level_up", State.Profile.Level, State.Profile.UnspentPoints));
            }
            if (rep.MissionCompleted != null)
                Hud.Toast(Loc.F("toast.mission_done", Loc.T("mission." + rep.MissionCompleted.Id + ".title"),
                    rep.MissionCompleted.RewardGold, rep.MissionCompleted.RewardXp));
            foreach (ItemDrop d in rep.Received) Hud.Toast(Loc.F("toast.got_item", Loc.ItemName(d.ItemId), d.Quantity));
            if (rep.Rubies > 0) Hud.Toast(Loc.F("toast.got_rubies", rep.Rubies));
            if (rep.Lost.Count > 0) Hud.Toast(Loc.T("toast.inventory_full"));
            if (Rewarded != null) Rewarded(rep);
        }

        void Respawn()
        {
            Combat.ResetToBase();
            _deadTimer = 0f;
            Teleport(_spawn);
        }
    }
}
