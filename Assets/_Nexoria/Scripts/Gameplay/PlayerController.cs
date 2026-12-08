using System;
using System.Collections.Generic;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Corpo do jogador na cena. Regras (atributos, inventário, evolução, recompensas) ficam em PlayerState (Core);
    /// aqui só movimento, ataques e apresentação.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour, IDamageable
    {
        public InputReader Reader;
        public Transform CameraTransform;
        /// <summary>Mira automática (prompt: escolha nas configurações, que chegam na Fase 8).</summary>
        public bool AutoAim = true;
        public float BaseMoveSpeed = 6f;
        public float DodgeSpeed = 11f;
        public float DodgeTime = 0.3f;
        public float RespawnSeconds = 3f;

        public PlayerState State { get; private set; }
        public Combatant Combat { get; private set; }
        public DerivedStats Stats { get; private set; }
        public bool IsAlive { get { return Combat != null && !Combat.IsDead; } }

        /// <summary>Disparado a cada recompensa (abate, Boss, missão). A UI usa para avisos.</summary>
        public event Action<RewardReport> Rewarded;

        CharacterController _cc;
        Renderer _renderer;
        Color _baseColor = Color.white;
        readonly CombatConfig _cfg = new CombatConfig();
        readonly HashSet<IDamageable> _hitBuffer = new HashSet<IDamageable>();
        Vector3 _spawn;
        Vector3 _dodgeDir;
        float _dodgeLeft;
        float _vy;
        float _deadTimer;
        float _flash;
        int _statsVersion = -1;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _renderer = GetComponentInChildren<Renderer>();
        }

        public void Init(InputReader reader, Transform cameraTransform, PlayerState state)
        {
            Reader = reader;
            CameraTransform = cameraTransform;
            State = state;
            _spawn = transform.position;
            if (_renderer != null) _baseColor = _renderer.material.color;
            Combat = new Combatant(1f, 1f, 1f, 1f, 0f, _cfg);
            RefreshStats(true);
        }

        void RefreshStats(bool refill)
        {
            Stats = State.ComputeStats();
            Combat.Rebase(Stats.MaxHealth, Stats.MaxStamina, Stats.MaxMana, Stats.Attack, Stats.Defense, refill);
            _statsVersion = State.StatsVersion;
        }

        void Update()
        {
            if (Combat == null || Reader == null) return;
            float dt = Time.deltaTime;

            State.TickBuffs(dt);
            if (State.StatsVersion != _statsVersion) RefreshStats(false);

            _flash -= dt;
            if (_renderer != null) _renderer.material.color = _flash > 0f ? Color.white : _baseColor;

            if (Combat.IsDead)
            {
                _deadTimer += dt;
                if (_deadTimer >= RespawnSeconds) Respawn();
                return;
            }

            Combat.Tick(dt);
            bool blocked = Reader.Blocked;
            Combat.SetBlocking(!blocked && Reader.BlockHeld && _dodgeLeft <= 0f);

            Vector3 fwd = Vector3.ProjectOnPlane(CameraTransform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(CameraTransform.right, Vector3.up).normalized;
            Vector3 dir = blocked ? Vector3.zero : fwd * Reader.Move.y + right * Reader.Move.x;

            // Correr gasta stamina (Core). Para sozinho sem stamina, ao bloquear ou ao parar.
            Combat.TickSprint(dt, !blocked && Reader.Run, dir.sqrMagnitude > 0.01f && _dodgeLeft <= 0f);
            if (!blocked && Reader.DodgePressed && Combat.TryDodge())
            {
                _dodgeDir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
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
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, want, 15f * dt);
                }
            }

            _vy = _cc.isGrounded ? -1f : _vy - 20f * dt;
            vel.y = _vy;
            _cc.Move(vel * dt);

            if (!blocked && Reader.AttackPressed)
            {
                WeaponProfile w = State.CurrentWeaponProfile;
                float mult;
                if (Combat.TryAttack(w, out mult))
                {
                    if (w.Ranged) DoRanged(w, mult);
                    else DoMelee(w, mult);
                }
                else if (w.Magic && Combat.Mana < w.ManaCost) HudController.Toast(Loc.T("toast.no_mana"));
            }
        }

        IDamageable FindTarget(float range)
        {
            IDamageable nearest = null;
            float best = range;
            Collider[] near = Physics.OverlapSphere(transform.position, range);
            for (int i = 0; i < near.Length; i++)
            {
                IDamageable d = near[i].GetComponentInParent<IDamageable>();
                if (d == null || ReferenceEquals(d, this) || !d.IsAlive) continue;
                MonoBehaviour mb = d as MonoBehaviour;
                if (mb == null) continue;
                float dist = Vector3.Distance(transform.position, mb.transform.position);
                if (dist < best) { best = dist; nearest = d; }
            }
            return nearest;
        }

        void FaceTarget(IDamageable target)
        {
            if (target == null) return;
            Vector3 to = ((MonoBehaviour)target).transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        void DoMelee(WeaponProfile w, float multiplier)
        {
            if (AutoAim) FaceTarget(FindTarget(6f));
            float reach = Mathf.Max(1.2f, w.Range);
            Vector3 center = transform.position + transform.forward * (reach * 0.8f + 0.4f) + Vector3.up * 0.5f;
            Collider[] hits = Physics.OverlapSphere(center, reach);
            _hitBuffer.Clear();
            for (int i = 0; i < hits.Length; i++)
            {
                IDamageable d = hits[i].GetComponentInParent<IDamageable>();
                if (d == null || ReferenceEquals(d, this) || !d.IsAlive || !_hitBuffer.Add(d)) continue;
                d.ReceiveHit(Combat.Attack * multiplier, transform.position);
            }
        }

        /// <summary>Arco (físico, acerto por Precisão) e cajado/grimório (mágico, usa mana e Inteligência).</summary>
        void DoRanged(WeaponProfile w, float multiplier)
        {
            if (AutoAim) FaceTarget(FindTarget(w.Range));
            else
            {
                // Mira manual: atira para onde a câmera aponta.
                Vector3 look = Vector3.ProjectOnPlane(CameraTransform.forward, Vector3.up);
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }
            Vector3 origin = transform.position + Vector3.up * 0.6f;
            Vector3 end = origin + transform.forward * w.Range;

            IDamageable target = null;
            float best = float.MaxValue;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.5f, transform.forward, w.Range);
            for (int i = 0; i < hits.Length; i++)
            {
                IDamageable d = hits[i].collider.GetComponentInParent<IDamageable>();
                if (d == null || ReferenceEquals(d, this) || !d.IsAlive) continue;
                if (hits[i].distance >= best) continue;
                best = hits[i].distance;
                target = d;
                // Alvo já encostado no início do lançamento: a Unity devolve ponto zero, então usa a posição do alvo.
                end = hits[i].distance > 0f ? hits[i].point : ((MonoBehaviour)d).transform.position;
            }

            Tracer(origin, end, w.Magic ? new Color(0.5f, 0.6f, 1f) : new Color(0.95f, 0.85f, 0.5f));
            if (target == null) return;
            if (!w.Magic && UnityEngine.Random.value > Stats.RangedHitChance)
            {
                HudController.Toast(Loc.T("toast.miss"));
                return;
            }
            float power = w.Magic ? Stats.MagicPower : Combat.Attack;
            target.ReceiveHit(power * multiplier, transform.position);
        }

        static void Tracer(Vector3 from, Vector3 to, Color color)
        {
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < 0.01f) return;
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.position = (from + to) * 0.5f;
            g.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            g.transform.localScale = new Vector3(0.07f, 0.07f, delta.magnitude);
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
            UnityEngine.Object.Destroy(g, 0.08f);
        }

        public HitResult ReceiveHit(float rawDamage, Vector3 attackerPosition)
        {
            HitResult r = Combat.ReceiveHit(rawDamage);
            switch (r.Outcome)
            {
                case HitOutcome.Parried: HudController.Toast(Loc.T("toast.parry")); break;
                case HitOutcome.Evaded: break;
                case HitOutcome.Killed:
                    HudController.Toast(Loc.T("toast.player_down"));
                    _deadTimer = 0f;
                    break;
                case HitOutcome.Blocked: _flash = 0.05f; break;
                default: _flash = 0.12f; break;
            }
            return r;
        }

        /// <summary>Inimigo comum: XP e ouro só para quem deu o golpe final (seção 21).</summary>
        public void OnEnemyKilled(EnemyController enemy)
        {
            HandleReward(State.GrantEnemyKill(enemy.Level, enemy.IsMissionEnemy, enemy.Demonic));
        }

        public void OnBossKilled(int bossLevel, bool demonic)
        {
            HandleReward(State.GrantBossKill(bossLevel, demonic));
        }

        /// <summary>Move o jogador na hora (entrar/sair de masmorra). O CharacterController precisa ser desligado para isso.</summary>
        public void Teleport(Vector3 position)
        {
            _cc.enabled = false;
            transform.position = position;
            _cc.enabled = true;
            _vy = 0f;
            _dodgeLeft = 0f;
        }

        /// <summary>Onde reaparecer ao cair (vila; na masmorra, o início dela).</summary>
        public void SetRespawnPoint(Vector3 position) { _spawn = position; }

        void HandleReward(RewardReport rep)
        {
            if (rep.LevelsGained > 0)
            {
                RefreshStats(true);   // subir de nível recupera tudo
                HudController.Toast(Loc.F("toast.level_up", State.Profile.Level, State.Profile.UnspentPoints));
            }
            if (rep.MissionCompleted != null)
                HudController.Toast(Loc.F("toast.mission_done", Loc.T("mission." + rep.MissionCompleted.Id + ".title"),
                    rep.MissionCompleted.RewardGold, rep.MissionCompleted.RewardXp));
            foreach (ItemDrop d in rep.Received) HudController.Toast(Loc.F("toast.got_item", Loc.ItemName(d.ItemId), d.Quantity));
            if (rep.Rubies > 0) HudController.Toast(Loc.F("toast.got_rubies", rep.Rubies));
            if (rep.Lost.Count > 0) HudController.Toast(Loc.T("toast.inventory_full"));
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
