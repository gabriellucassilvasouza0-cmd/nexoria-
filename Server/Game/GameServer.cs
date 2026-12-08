using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using Nexoria.Core;
using Nexoria.Server.Net;

namespace Nexoria.Server.Game
{
    public sealed class ServerConfig
    {
        public int TickRate = 20;              // simulação (Hz)
        public int SnapshotEveryTicks = 2;     // 10 Hz
        public float InterestRadius = 70f;     // só manda o que está perto
        public int MaxPlayersPerSnapshot = 40; // os mais próximos
        public float SaveIntervalSeconds = 60f;
        public float RespawnSeconds = 3f;
        public float EnemyRespawnSeconds = 30f;
        public float EnemySleepRadius = 80f;
        public int InputsPerSecond = 40;       // limite por conexão (entrada envia a 20 Hz)
    }

    sealed class Inbound
    {
        public const int Enter = 1, Message = 2, Closed = 3;
        public int Kind;
        public WsConnection Conn;
        public string AccountId, Name;
        public Dictionary<string, object> Msg;
    }

    public sealed class PlayerEntity
    {
        public int Id;
        public string AccountId, Name;
        public WsConnection Conn;
        public PlayerState State;
        public Combatant Body;
        public DerivedStats Stats;
        public long StatsKey = -1;
        public float X, Z, Facing;
        public float InX, InZ;
        public bool InRun, InBlock, WantDodge;
        public int Seq;
        public float DodgeLeft, DodgeX, DodgeZ, DeadTimer, Swing;
        public float SaveTimer, ExploreTimer, ChatTokens = 3f;
        public bool MeDirty, InfoDirty;
        public long OfflineUsed;   // última base offline já sincronizada (cada base vale uma vez)
        public readonly PowerState Powers = new PowerState();
        public bool IsAdmin;
        public int Rejected; public float RejectWindow;   // anti-cheat: ações impossíveis em sequência
        public readonly List<object> Events = new List<object>();
        public int LastLevel;
        public string LastWeapon;
        // Fase 5B: masmorra online (instância do grupo) e missão online (inimigos só deste jogador)
        public DungeonInstance Inst;
        public float ReturnX, ReturnZ;
        public readonly List<EnemyEntity> MissionEnemies = new List<EnemyEntity>();
        public float MissionCd;
        public int MissionSent = -1;
    }

    public sealed class EnemyEntity
    {
        public int Id, KindIndex, Level;
        public string Kind;
        public bool Demonic, Alive = true;
        public float X, Z, Facing, HomeX, HomeZ, Radius, Speed, Stun, Respawn, Flash;
        public bool IsEvent;
        public Combatant Body;
        public MeleeBrain Brain = new MeleeBrain();
        public AiAction LastAction;
        // Fase 5B
        public DungeonInstance Inst;      // inimigo de uma instância de masmorra
        public int Area = -1;             // área da masmorra (-1 = Boss)
        public bool IsBoss, Removed;
        public PlayerEntity Owner;        // inimigo de missão: só o dono vê, ataca e é atacado
    }

    /// <summary>
    /// Mundo autoritativo: uma thread só mexe no estado (sem duplicação por corrida).
    /// O cliente manda intenção (direção, ataque, ação de menu); posição, dano, XP, ouro e itens são decididos aqui.
    /// </summary>
    public sealed partial class GameServer
    {
        public readonly ServerConfig Config;
        public readonly WorldMap Map;
        readonly RaceCatalog _races;
        readonly ItemCatalog _items;
        readonly LootConfig _loot = new LootConfig();
        readonly CombatConfig _combat = new CombatConfig();
        readonly ICharacterStore _store;
        readonly IRandomSource _rng;
        readonly Random _frand;
        readonly ConcurrentQueue<Inbound> _inbox = new ConcurrentQueue<Inbound>();
        readonly Dictionary<string, PlayerEntity> _byAccount = new Dictionary<string, PlayerEntity>();
        readonly List<PlayerEntity> _players = new List<PlayerEntity>();
        public readonly List<EnemyEntity> Enemies = new List<EnemyEntity>();
        readonly List<string> _kinds = new List<string>();
        int _nextId = 1;
        // Fase 5: grupos, PvP, mercado e evento
        public readonly PartyService Parties = new PartyService();
        public readonly MarketService Market = new MarketService();
        readonly Dictionary<string, PvpState> _pvp = new Dictionary<string, PvpState>();
        public readonly EventBossDefinition EventDef = new EventBossDefinition();
        public EventBossState Event;
        EnemyEntity _eventEntity;
        public double Time;   // segundos desde que o servidor ligou
        public string MarketPath;
        public byte[] OfflineKey;
        // Fase 6
        public readonly GuildService Guilds = new GuildService();
        readonly List<Recipe> _recipes = Crafting.CreateDefault();
        public HashSet<string> Admins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string DataDir;
        public Nexoria.Server.Auth.AccountService Accounts;
        Dictionary<string, List<RankEntry>> _rankCache = new Dictionary<string, List<RankEntry>>();
        double _rankAt = -999;   // segredo do servidor para assinar a base offline (arquivo dados/segredo.key, nunca no código)
        PvpState Pvp(PlayerEntity p) { PvpState v; if (!_pvp.TryGetValue(p.AccountId, out v)) _pvp[p.AccountId] = v = new PvpState(); return v; }
        public long Tick { get; private set; }
        public int PlayerCount { get { return _players.Count; } }
        public IList<PlayerEntity> Players { get { return _players; } }

        // métricas
        readonly List<double> _tickMs = new List<double>();
        /// <summary>Tempo acumulado por fase do passo (entrada, jogadores, inimigos, masmorras, envio), para achar gargalos medindo.</summary>
        readonly double[] _phaseMs = new double[5];
        readonly Stopwatch _phaseClock = Stopwatch.StartNew();
        public Action<string> Log = Console.WriteLine;
        public WebHost Host;

        public const float MinX = -159f, MaxX = 159f, MinZ = -399f, MaxZ = 159f;   // mesmos limites da prévia (coordenadas da cena)

        public GameServer(ServerConfig cfg, ICharacterStore store, int seed)
        {
            Config = cfg;
            Map = WorldMap.CreateDefault();
            _races = RaceCatalog.CreateDefault();
            _items = ItemCatalog.CreateDefault(_races);
            _store = store;
            _rng = new SeededRandomSource(seed);
            _frand = new Random(seed);
            SpawnWorldEnemies();
            SpawnEvent();
            RegisterPhase5bKinds();
        }

        // ------------------------------------------------------------ entrada (outras threads)
        public void EnqueueEnter(WsConnection c, string accountId, string name) { _inbox.Enqueue(new Inbound { Kind = Inbound.Enter, Conn = c, AccountId = accountId, Name = name }); }
        public void EnqueueMessage(WsConnection c, Dictionary<string, object> msg) { _inbox.Enqueue(new Inbound { Kind = Inbound.Message, Conn = c, Msg = msg }); }
        public void EnqueueClosed(WsConnection c) { _inbox.Enqueue(new Inbound { Kind = Inbound.Closed, Conn = c }); }

        // ------------------------------------------------------------ laço
        public void Run(CancellationToken stop)
        {
            double step = 1000.0 / Config.TickRate;
            Stopwatch clock = Stopwatch.StartNew();
            double next = clock.Elapsed.TotalMilliseconds;
            double metricsAt = next + 5000;
            TimeSpan cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
            double wall0 = next;
            long in0 = 0, out0 = 0, mi0 = 0, mo0 = 0;
            while (!stop.IsCancellationRequested)
            {
                double now = clock.Elapsed.TotalMilliseconds;
                if (now < next) { Thread.Sleep(Math.Max(0, (int)(next - now) - 1)); continue; }
                double t0 = clock.Elapsed.TotalMilliseconds;
                WsConnection.BeginDeferred();
                try { Step(1f / Config.TickRate); }
                catch (Exception e) { Log("[erro] passo " + Tick + ": " + e); }   // um bug não derruba o servidor inteiro
                finally { WsConnection.FlushDeferred(); }   // acorda cada conexão uma vez por passo
                _tickMs.Add(clock.Elapsed.TotalMilliseconds - t0);
                next += step;
                if (clock.Elapsed.TotalMilliseconds - next > 1000) next = clock.Elapsed.TotalMilliseconds;   // atrasou muito: não acumula

                if (now >= metricsAt)
                {
                    TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
                    double wall = clock.Elapsed.TotalMilliseconds;
                    double secs = (wall - wall0) / 1000.0;
                    long bin = Host == null ? 0 : Interlocked.Read(ref Host.BytesIn), bout = Host == null ? 0 : Interlocked.Read(ref Host.BytesOut);
                    long min = Host == null ? 0 : Interlocked.Read(ref Host.MessagesIn), mout = Host == null ? 0 : Interlocked.Read(ref Host.MessagesOut);
                    _tickMs.Sort();
                    double avg = 0; foreach (double d in _tickMs) avg += d;
                    avg = _tickMs.Count > 0 ? avg / _tickMs.Count : 0;
                    double p95 = _tickMs.Count > 0 ? _tickMs[(int)(_tickMs.Count * 0.95)] : 0, max = _tickMs.Count > 0 ? _tickMs[_tickMs.Count - 1] : 0;
                    int awake = 0; foreach (EnemyEntity e in Enemies) if (e.Alive) awake++;
                    Dictionary<string, object> m = new Dictionary<string, object>
                    {
                        { "players", _players.Count }, { "enemies", awake }, { "ticks", _tickMs.Count },
                        { "tickAvgMs", Math.Round(avg, 3) }, { "tickP95Ms", Math.Round(p95, 3) }, { "tickMaxMs", Math.Round(max, 3) },
                        { "cpuPctOneCore", Math.Round((cpu - cpu0).TotalMilliseconds / (wall - wall0) * 100.0, 1) },
                        { "kbOutPerSec", Math.Round((bout - out0) / 1024.0 / secs, 1) }, { "kbInPerSec", Math.Round((bin - in0) / 1024.0 / secs, 1) },
                        { "msgOutPerSec", Math.Round((mout - mo0) / secs, 0) }, { "msgInPerSec", Math.Round((min - mi0) / secs, 0) },
                        { "memMB", Math.Round(GC.GetTotalMemory(false) / 1048576.0, 1) },
                        { "phaseMs", PhaseAverages(_tickMs.Count) },
                    };
                    for (int i = 0; i < _phaseMs.Length; i++) _phaseMs[i] = 0;
                    Log("METRICS " + Json.Serialize(m));
                    _tickMs.Clear();
                    cpu0 = cpu; wall0 = wall; in0 = bin; out0 = bout; mi0 = min; mo0 = mout;
                    metricsAt = now + 5000;
                }
            }
            SaveAll();
        }

        Dictionary<string, object> PhaseAverages(int ticks)
        {
            double n = Math.Max(1, ticks);
            return new Dictionary<string, object> { { "inbox", Math.Round(_phaseMs[0] / n, 3) }, { "players", Math.Round(_phaseMs[1] / n, 3) },
                { "enemies", Math.Round(_phaseMs[2] / n, 3) }, { "dungeons", Math.Round(_phaseMs[3] / n, 3) }, { "send", Math.Round(_phaseMs[4] / n, 3) } };
        }

        /// <summary>Um passo da simulação (público para os testes).</summary>
        public void Step(float dt)
        {
            Tick++;
            Time += dt;
            Inbound ib;
            int budget = 5000;
            double ph = _phaseClock.Elapsed.TotalMilliseconds, ph2;
            while (budget-- > 0 && _inbox.TryDequeue(out ib))
            {
                try { Handle(ib); }
                catch (Exception e)
                {
                    Log("[erro] mensagem de " + (ib.Conn != null ? ib.Conn.Id.ToString() : "?") + ": " + e.Message);
                    if (ib.Conn != null) ib.Conn.Close(1011);
                }
            }
            ph2 = _phaseClock.Elapsed.TotalMilliseconds; _phaseMs[0] += ph2 - ph; ph = ph2;
            foreach (PlayerEntity p in _players) UpdatePlayer(p, dt);
            ph2 = _phaseClock.Elapsed.TotalMilliseconds; _phaseMs[1] += ph2 - ph; ph = ph2;
            foreach (EnemyEntity e in Enemies) UpdateEnemy(e, dt);
            ph2 = _phaseClock.Elapsed.TotalMilliseconds; _phaseMs[2] += ph2 - ph; ph = ph2;
            StepPhase5b(dt);
            ph2 = _phaseClock.Elapsed.TotalMilliseconds; _phaseMs[3] += ph2 - ph; ph = ph2;
            // fotos do mundo escalonadas: metade dos jogadores em cada passo (cada um continua a 10 Hz)
            foreach (PlayerEntity p in _players) FlushPlayer(p, (Tick + p.Id) % Config.SnapshotEveryTicks == 0);
            _phaseMs[4] += _phaseClock.Elapsed.TotalMilliseconds - ph;
        }

        public void SaveAll()
        {
            foreach (PlayerEntity p in _players) Save(p);
            _store.Flush();
        }

        // ------------------------------------------------------------ sessões
        void Handle(Inbound ib)
        {
            if (ib.Kind == Inbound.Enter) { Enter(ib.Conn, ib.AccountId, ib.Name); return; }
            PlayerEntity p = ib.Conn.Tag as PlayerEntity;
            if (ib.Kind == Inbound.Closed) { if (p != null) Leave(p); return; }
            if (p == null) return;
            string t = Json.Str(Json.Get(ib.Msg, "t"), "");
            switch (t)
            {
                case "in": OnInput(p, ib.Msg); break;
                case "atk": OnAttack(p, (float)Json.Num(Json.Get(ib.Msg, "y"), p.Facing)); break;
                case "act": OnAction(p, ib.Msg); break;
                case "chat": OnChat(p, Json.Str(Json.Get(ib.Msg, "m"), "")); break;
                case "party": OnParty(p, ib.Msg); break;
                case "mkt": OnMarket(p, ib.Msg); break;
                case "off_get": OnOfflineGet(p); break;
                case "pow": OnPower(p, Json.Str(Json.Get(ib.Msg, "k"), ""), (float)Json.Num(Json.Get(ib.Msg, "y"), double.NaN)); break;
                case "guild": OnGuild(p, ib.Msg); break;
                case "rank": OnRank(p, Json.Str(Json.Get(ib.Msg, "c"), "level")); break;
                case "adm": OnAdmin(p, ib.Msg); break;
                case "off_sync": OnOfflineSync(p, ib.Msg); break;
                case "dng": OnDungeon(p, Json.Str(Json.Get(ib.Msg, "op"), ""), Json.Str(Json.Get(ib.Msg, "id"), "")); break;
                case "mis": OnMission(p, Json.Str(Json.Get(ib.Msg, "op"), ""), Json.Str(Json.Get(ib.Msg, "id"), "")); break;
                case "ping": Send(p, "{\"t\":\"pong\",\"c\":" + Num(Json.Num(Json.Get(ib.Msg, "c"), 0)) + "}"); break;
            }
        }

        void Enter(WsConnection conn, string accountId, string name)
        {
            if (!conn.IsOpen) return;
            PlayerEntity old;
            if (_byAccount.TryGetValue(accountId, out old))
            {
                // Mesma conta em outro aparelho: o novo assume, o antigo sai (salvo antes). Evita duplicar itens.
                old.Conn.Send("{\"t\":\"kicked\",\"r\":\"other_device\"}");
                old.Conn.Close(4000);
                Leave(old);
            }
            bool created = false;
            long offUsed = 0;
            PlayerState state = null;
            float x = Map.SpawnX, z = -Map.SpawnZ;
            string raw = _store.Load(accountId);
            if (raw != null)
            {
                try
                {
                    Dictionary<string, object> d = Json.Obj(Json.Parse(raw));
                    state = SaveCodec.Restore(Json.Get(d, "save"), _races, _items, _rng, _loot);
                    offUsed = Json.Long(Json.Get(d, "offUsed"), 0);
                    List<object> pos = Json.Arr(Json.Get(d, "pos"));
                    if (pos != null && pos.Count == 2)
                    {
                        float px = (float)Json.Num(pos[0], x), pz = (float)Json.Num(pos[1], z);
                        if (Map.RegionAt(px, -pz) != null) { x = px; z = pz; }
                    }
                }
                catch (FormatException e)
                {
                    Log("[erro] save corrompido de " + accountId + ": " + e.Message);
                    conn.Send("{\"t\":\"err\",\"code\":\"save_corrupt\"}");
                    conn.Close(1011);
                    return;
                }
            }
            if (state == null)
            {
                state = PlayerState.CreateNew(_races, _items, _rng);   // raça sorteada aqui, pelos pesos do criador
                created = true;
            }
            PlayerEntity p = new PlayerEntity
            {
                Id = _nextId++, AccountId = accountId, Name = name, Conn = conn, State = state, X = x, Z = z,
                Facing = (float)Math.PI, SaveTimer = Config.SaveIntervalSeconds * (float)_frand.NextDouble() + 5f,
            };
            DerivedStats s = state.ComputeStats();
            p.Body = new Combatant(s.MaxHealth, s.MaxStamina, s.MaxMana, s.Attack, s.Defense, _combat);
            RefreshStats(p, false);
            state.Exploration.Update(Map, p.X, -p.Z, new List<DungeonDefinition>());
            p.OfflineUsed = offUsed;
            p.IsAdmin = Admins.Contains(name);
            p.LastLevel = state.Profile.Level;
            p.LastWeapon = LookKey(p);
            conn.Tag = p;
            _byAccount[accountId] = p;
            _players.Add(p);
            if (created) Save(p);

            StringBuilder sb = new StringBuilder(2048);
            sb.Append("{\"t\":\"welcome\",\"id\":").Append(p.Id).Append(",\"name\":");
            Json.WriteString(sb, name);
            sb.Append(",\"adm\":").Append(p.IsAdmin ? "true" : "false").Append(",\"created\":").Append(created ? "true" : "false").Append(",\"x\":").AppendFx((p.X)).Append(",\"z\":").AppendFx((p.Z))
              .Append(",\"tick\":").Append(Config.TickRate).Append(",\"kinds\":");
            Json.Write(sb, _kinds);
            sb.Append(",\"save\":");
            Json.Write(sb, SaveCodec.Capture(state));
            sb.Append('}');
            conn.Send(sb.ToString());
            string info = PlayerInfo(p);
            foreach (PlayerEntity o in _players)
            {
                if (o == p) continue;
                Send(o, info);
                Send(p, PlayerInfo(o));
            }
            SendGuild(p);
            long paid = Market.CollectPayout(accountId, state);
            if (paid > 0) { Send(p, "{\"t\":\"mkt_paid\",\"g\":" + paid + "}"); p.MeDirty = true; SaveMarket(); }
            Send(p, EventStatus(Event.Alive ? "alive" : "wait"));
            Log("[entrou] " + name + " (" + _players.Count + " online)");
        }

        void Leave(PlayerEntity p)
        {
            if (!_players.Contains(p)) return;
            LeaveDungeon(p, false);   // volta para a entrada (o save guarda a posição do mundo)
            ClearMission(p);
            _players.Remove(p);
            PlayerEntity cur;
            if (_byAccount.TryGetValue(p.AccountId, out cur) && cur == p) _byAccount.Remove(p.AccountId);
            Save(p);
            p.Conn.Tag = null;
            Party party = Parties.Leave(p.AccountId);
            if (party != null) SendParty(party);
            string msg = "{\"t\":\"pl\",\"id\":" + p.Id + "}";
            foreach (PlayerEntity o in _players) Send(o, msg);
            Log("[saiu] " + p.Name + " (" + _players.Count + " online)");
        }

        void Save(PlayerEntity p)
        {
            Dictionary<string, object> d = new Dictionary<string, object>
            {
                { "save", SaveCodec.Capture(p.State) },
                { "pos", new List<object> { Math.Round(p.Inst != null ? p.ReturnX : p.X, 2), Math.Round(p.Inst != null ? p.ReturnZ : p.Z, 2) } },
                { "offUsed", p.OfflineUsed },
                { "name", p.Name },
            };
            _store.Save(p.AccountId, Json.Serialize(d));
            p.SaveTimer = Config.SaveIntervalSeconds;
        }

        // ------------------------------------------------------------ jogador
        void OnInput(PlayerEntity p, Dictionary<string, object> m)
        {
            float x = (float)Json.Num(Json.Get(m, "x"), 0), z = (float)Json.Num(Json.Get(m, "z"), 0);
            float len = (float)Math.Sqrt(x * x + z * z);
            if (float.IsNaN(len)) { x = z = 0; len = 0; }
            if (len > 1f) { x /= len; z /= len; }
            p.InX = x; p.InZ = z;
            p.InRun = Json.Long(Json.Get(m, "r")) == 1;
            p.InBlock = Json.Long(Json.Get(m, "b")) == 1;
            if (Json.Long(Json.Get(m, "d")) == 1) p.WantDodge = true;
            int seq = Json.Int(Json.Get(m, "s"), p.Seq);
            if (seq > p.Seq) p.Seq = seq;
        }

        void UpdatePlayer(PlayerEntity p, float dt)
        {
            if (p.State.TickBuffs(dt)) p.MeDirty = true;
            bool wasForm = p.Powers.FormActive;
            p.Powers.Tick(dt);
            bool wasFlying = p.Powers.Flying;
            p.Powers.TickFlight(p.Body, dt);
            if (wasFlying != p.Powers.Flying) p.StatsKey = -1;   // bônus de velocidade do voo
            if (wasForm && !p.Powers.FormActive) { p.StatsKey = -1; p.InfoDirty = true; }
            p.RejectWindow -= dt; if (p.RejectWindow <= 0) { p.RejectWindow = 10f; p.Rejected = 0; }
            RefreshStats(p, false);
            p.Swing = Math.Max(0, p.Swing - dt);
            p.ChatTokens = Math.Min(3f, p.ChatTokens + dt);   // 1 mensagem/s, até 3 seguidas
            p.SaveTimer -= dt;
            if (p.SaveTimer <= 0) Save(p);

            if (p.Body.IsDead)
            {
                p.DeadTimer -= dt;
                if (p.DeadTimer <= 0)
                {
                    p.Body.ResetToBase();
                    p.DodgeLeft = 0;
                    if (p.Inst != null) { p.X = p.Inst.X0; p.Z = -8f; }   // masmorra: renasce no início da instância
                    else { p.X = Map.SpawnX; p.Z = -Map.SpawnZ; }
                }
                return;
            }
            p.Body.Tick(dt);
            p.Body.SetBlocking(p.InBlock && p.DodgeLeft <= 0);
            bool moving = p.InX * p.InX + p.InZ * p.InZ > 0.0001f;
            p.Body.TickSprint(dt, p.InRun, moving && p.DodgeLeft <= 0);
            if (p.WantDodge)
            {
                p.WantDodge = false;
                if (p.Body.TryDodge())
                {
                    p.DodgeLeft = 0.3f;
                    if (moving) { float l = (float)Math.Sqrt(p.InX * p.InX + p.InZ * p.InZ); p.DodgeX = p.InX / l; p.DodgeZ = p.InZ / l; }
                    else { p.DodgeX = (float)Math.Sin(p.Facing); p.DodgeZ = (float)Math.Cos(p.Facing); }
                }
            }
            float nx = p.X, nz = p.Z;
            if (p.DodgeLeft > 0) { p.DodgeLeft -= dt; nx += p.DodgeX * 11f * dt; nz += p.DodgeZ * 11f * dt; }
            else if (moving)
            {
                float speed = 6f * p.Stats.MoveSpeedMultiplier;
                if (p.Body.IsBlocking) speed *= 0.4f;
                if (p.Body.IsRunning) speed *= p.Body.SprintSpeedMultiplier;
                nx += p.InX * speed * dt; nz += p.InZ * speed * dt;
                float want = (float)Math.Atan2(p.InX, p.InZ), d = want - p.Facing;
                d = (float)Math.Atan2(Math.Sin(d), Math.Cos(d));
                p.Facing += d * Math.Min(1f, dt * 14f);
            }
            if (p.Inst != null)
            {
                p.X = Clamp(nx, p.Inst.X0 - 9.4f, p.Inst.X0 + 9.4f);
                p.Z = Clamp(nz, -(p.Inst.OpenedUntil - 0.8f), -0.6f);
                return;   // dentro da masmorra não há regiões nem descobertas
            }
            p.X = Clamp(nx, MinX, MaxX);
            p.Z = Clamp(nz, MinZ, MaxZ);

            p.ExploreTimer -= dt;
            if (p.ExploreTimer <= 0)
            {
                p.ExploreTimer = 0.5f;
                int before = p.State.Exploration.Version;
                p.State.Exploration.Update(Map, p.X, -p.Z, new List<DungeonDefinition>());
                if (p.State.Exploration.Version != before) p.MeDirty = true;
            }
        }

        void RefreshStats(PlayerEntity p, bool refill)
        {
            PlayerState s = p.State;
            long key = (p.Powers.FormActive ? 7919L : 0L) + (p.Powers.Flying ? 15485863L : 0L) + s.StatsVersion * 1000003L + s.Equipment.Version * 10007L + s.Buffs.Version * 101L + s.Profile.Level * 7L + s.Profile.Evolution.Stage;
            if (key == p.StatsKey && !refill) return;
            p.StatsKey = key;
            p.Stats = p.Powers.Apply(s.ComputeStats(), s.Profile.Race);
            p.Body.Rebase(p.Stats.MaxHealth, p.Stats.MaxStamina, p.Stats.MaxMana, p.Stats.Attack, p.Stats.Defense, refill);
        }

        void OnAttack(PlayerEntity p, float yaw)
        {
            if (p.Body.IsDead || float.IsNaN(yaw) || float.IsInfinity(yaw)) return;
            WeaponProfile w = p.State.CurrentWeaponProfile;
            float mult;
            if (!p.Body.TryAttack(w, out mult)) { Suspicious(p, "ataque acima da velocidade possível"); return; }   // recarga, stamina e mana conferidas aqui
            p.Facing = yaw;
            p.Swing = 0.25f;
            float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
            if (!w.Ranged)
            {
                float reach = Math.Max(1.2f, w.Range);
                float cx = p.X + fx * (reach * 0.8f + 0.4f), cz = p.Z + fz * (reach * 0.8f + 0.4f);
                if (p.Powers.Airborne) return;   // no ar, golpe corpo a corpo não alcança o chão (use supremes ou armas à distância)
                foreach (EnemyEntity e in Enemies.ToArray())
                {
                    if (!e.Alive || !CanTouch(p, e)) continue;
                    float dx = e.X - cx, dz = e.Z - cz;
                    if (dx * dx + dz * dz <= (reach + e.Radius) * (reach + e.Radius)) HitEnemy(p, e, p.Body.Attack * mult);
                }
                foreach (PlayerEntity o in _players.ToArray())
                {
                    if (o == p || o.Powers.Airborne) continue;
                    float dx = o.X - cx, dz = o.Z - cz;
                    if (dx * dx + dz * dz <= (reach + 0.45f) * (reach + 0.45f)) HitPlayerPvp(p, o, p.Body.Attack * mult);
                }
                return;
            }
            EnemyEntity target = null;
            float best = w.Range;
            foreach (EnemyEntity e in Enemies)
            {
                if (!e.Alive || !CanTouch(p, e)) continue;
                float dx = e.X - p.X, dz = e.Z - p.Z;
                float along = dx * fx + dz * fz, lateral = Math.Abs(dx * fz - dz * fx);
                if (along > 0 && along < best + e.Radius && lateral < 0.6f + e.Radius) { best = along; target = e; }
            }
            PlayerEntity pTarget = null;
            foreach (PlayerEntity o in _players)
            {
                if (o == p || o.Body.IsDead) continue;
                float dx = o.X - p.X, dz = o.Z - p.Z;
                float along = dx * fx + dz * fz, lateral = Math.Abs(dx * fz - dz * fx);
                if (along > 0 && along < best + 0.45f && lateral < 1.05f && CanPvp(p, o) == PvpCheck.Allowed) { best = along; pTarget = o; target = null; }
            }
            if (pTarget != null)
            {
                Broadcast(p.X, p.Z, new List<object> { "tr", Round(p.X), Round(p.Z), Round(pTarget.X), Round(pTarget.Z), w.Magic ? 1 : 0 });
                if (!w.Magic && _frand.NextDouble() > p.Stats.RangedHitChance) { p.Events.Add(new List<object> { "miss" }); return; }
                HitPlayerPvp(p, pTarget, (w.Magic ? p.Stats.MagicPower : p.Body.Attack) * mult);
                return;
            }
            float ex = target != null ? target.X : p.X + fx * w.Range, ez = target != null ? target.Z : p.Z + fz * w.Range;
            Broadcast(p.X, p.Z, new List<object> { "tr", Round(p.X), Round(p.Z), Round(ex), Round(ez), w.Magic ? 1 : 0 });
            if (target == null) return;
            if (!w.Magic && _frand.NextDouble() > p.Stats.RangedHitChance) { p.Events.Add(new List<object> { "miss" }); return; }
            HitEnemy(p, target, (w.Magic ? p.Stats.MagicPower : p.Body.Attack) * mult);
        }

        void HitEnemy(PlayerEntity p, EnemyEntity e, float raw)
        {
            if (e.IsEvent) { HitEvent(p, e, raw); return; }
            HitResult r = e.Body.ReceiveHit(raw);
            e.Flash = 0.1f;
            if (r.DamageTaken > 0) Broadcast(e.X, e.Z, new List<object> { "d", 0, e.Id, (int)Math.Round(r.DamageTaken), (int)r.Outcome });
            if (r.Outcome != HitOutcome.Killed) return;
            e.Alive = false;
            e.Respawn = Config.EnemyRespawnSeconds;
            if (e.Inst != null || e.Owner != null) { KilledSpecial(p, e); return; }
            RewardReport rep = p.State.GrantEnemyKill(e.Level, false, e.Demonic);
            SendReward(p, rep);
        }

        void SendReward(PlayerEntity p, RewardReport rep)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append("{\"t\":\"rew\",\"xp\":").Append(rep.Xp).Append(",\"gold\":").Append(rep.Gold).Append(",\"rub\":").Append(rep.Rubies)
              .Append(",\"lv\":").Append(rep.LevelsGained).Append(",\"items\":[");
            for (int i = 0; i < rep.Received.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('['); Json.WriteString(sb, rep.Received[i].ItemId); sb.Append(',').Append(rep.Received[i].Quantity).Append(']');
            }
            sb.Append("],\"lost\":").Append(rep.Lost.Count);
            if (rep.MissionCompleted != null)
            {
                sb.Append(",\"mis\":["); Json.WriteString(sb, rep.MissionCompleted.Id);
                sb.Append(',').Append(rep.MissionCompleted.RewardGold).Append(',').Append(rep.MissionCompleted.RewardXp).Append(']');
                p.MissionSent = -1;
            }
            sb.Append('}');
            Send(p, sb.ToString());
            if (rep.LevelsGained > 0) RefreshStats(p, true);
            p.MeDirty = true;
        }

        void OnChat(PlayerEntity p, string text)
        {
            if (p.ChatTokens < 1f) return;
            StringBuilder clean = new StringBuilder();
            foreach (char c in text) if (!char.IsControl(c)) clean.Append(c);
            string m = clean.ToString().Trim();
            if (m.Length == 0) return;
            if (m.Length > 120) m = m.Substring(0, 120);
            p.ChatTokens -= 1f;
            StringBuilder sb = new StringBuilder(200);
            sb.Append("{\"t\":\"chat\",\"n\":"); Json.WriteString(sb, p.Name); sb.Append(",\"m\":"); Json.WriteString(sb, m); sb.Append('}');
            string msg = sb.ToString();
            foreach (PlayerEntity o in _players) Send(o, msg);
        }

        // ------------------------------------------------------------ ações de menu (todas pelo servidor)
        void OnAction(PlayerEntity p, Dictionary<string, object> m)
        {
            string a = Json.Str(Json.Get(m, "a"), "");
            int i = Json.Int(Json.Get(m, "i"), -1), e = Json.Int(Json.Get(m, "e"), -1), n = Json.Int(Json.Get(m, "n"), 1);
            PlayerState s = p.State;
            bool invOk = i >= 0 && i < s.Inventory.Capacity, eqOk = e >= 0 && e < Equipment.SlotCount;
            string r = "bad";
            switch (a)
            {
                case "add":
                    if (i >= 0 && i < AttributeSet.Count && n >= 1 && n <= 1000) r = s.TryAllocate((AttributeType)i, Math.Min(n, s.Profile.UnspentPoints)) ? "ok" : "no";
                    break;
                case "reset": r = s.TryResetAttributes() ? "ok" : "rubies"; break;
                case "race":
                {
                    RaceId before = s.Profile.Race;
                    RaceChangeResult rr = s.TryChangeRace();
                    r = rr == RaceChangeResult.Ok ? (s.Profile.Race == before ? "same" : "ok") : rr == RaceChangeResult.LevelTooLow ? "level" : "rubies";
                    if (rr == RaceChangeResult.Ok) p.InfoDirty = true;
                    break;
                }
                case "sort": s.Inventory.Sort(); r = "ok"; break;
                case "body": s.Female = n == 1; r = "ok"; p.InfoDirty = true; break;
                case "style":   // estilos de luta: aprender com o mestre (na vila do reino dele) ou trocar o ativo
                {
                    string sid = Json.Str(Json.Get(m, "s"), "");
                    if (Json.Str(Json.Get(m, "op"), "") == "learn")
                    {
                        FightingStyle fs = FightingStyles.Get(sid);
                        RegionDefinition reg = p.Inst == null ? Map.RegionAt(p.X, -p.Z) : null;
                        r = fs != null && fs.Learn == LearnMethod.Master && (reg == null || reg.Kind != RegionKind.Village || reg.Kingdom != fs.MasterKingdom)
                            ? StyleResult.WrongPlace.ToString() : s.LearnFromMaster(sid).ToString();
                    }
                    else { r = s.SetStyle(sid).ToString(); if (r == "Ok") p.InfoDirty = true; }
                    break;
                }
                case "craft":
                {
                    Recipe rc = _recipes.Find(x => x.Id == Json.Str(Json.Get(m, "r"), ""));
                    CraftResult cr = Crafting.TryCraft(s, rc, _items);
                    if (cr == CraftResult.Ok) s.Counters.Crafted++;
                    r = cr.ToString();
                    break;
                }
                case "use":
                    if (eqOk)
                    {
                        EquipResult er = s.Unequip((EquipSlot)e);
                        r = er == EquipResult.Ok ? "ok" : er == EquipResult.InventoryFull ? "full" : "empty";
                    }
                    else if (invOk)
                    {
                        UseItemResult ur = s.UseItem(i);
                        r = ur == UseItemResult.Equipped ? "equipped" : ur == UseItemResult.PotionApplied ? "potion"
                          : ur == UseItemResult.PotionWeakerThanActive ? "weaker" : ur == UseItemResult.Empty ? "empty"
                          : ur == UseItemResult.StyleLearned ? "style_learned" : ur == UseItemResult.StyleAlreadyKnown ? "style_known" : "unusable";
                    }
                    break;
                case "up":
                {
                    UpgradeResult ur = eqOk ? s.UpgradeEquipped((EquipSlot)e) : invOk ? s.UpgradeInInventory(i) : UpgradeResult.NotEquipment;
                    r = ur == UpgradeResult.Ok ? "ok" : ur == UpgradeResult.MaxLevel ? "max" : ur == UpgradeResult.NotEnoughGold ? "gold"
                      : ur == UpgradeResult.NotEnoughMaterials ? "materials" : "notEquipment";
                    break;
                }
                case "drop":
                    if (invOk && s.Inventory.Get(i) != null && n >= 1) { s.Inventory.Discard(i, Math.Min(n, s.Inventory.Get(i).Quantity)); r = "ok"; }
                    break;
                case "evolve":
                {
                    EvolveResult ev = s.TryEvolve();
                    r = ev == EvolveResult.Ok ? "ok" : ev == EvolveResult.MaxStage ? "max" : "gems";
                    break;
                }
                default: return;
            }
            RefreshStats(p, false);
            StringBuilder me = new StringBuilder(2048);
            me.Append("{\"t\":\"me\",\"save\":"); Json.Write(me, SaveCodec.Capture(s)); me.Append('}');
            Send(p, me.ToString());
            p.MeDirty = false;
            StringBuilder sb = new StringBuilder(64);
            sb.Append("{\"t\":\"actr\",\"a\":"); Json.WriteString(sb, a); sb.Append(",\"r\":"); Json.WriteString(sb, r); sb.Append('}');
            Send(p, sb.ToString());
        }

        // ------------------------------------------------------------ inimigos
        void SpawnWorldEnemies()
        {
            foreach (SpawnGroup g in Map.Spawns)
            {
                if (!_kinds.Contains(g.EnemyKind)) _kinds.Add(g.EnemyKind);
                for (int i = 0; i < g.Count; i++)
                {
                    double ang = _frand.NextDouble() * Math.PI * 2, rad = Math.Sqrt(_frand.NextDouble()) * g.Radius;
                    float x = g.CenterX + (float)(Math.Cos(ang) * rad), wz = g.CenterZ + (float)(Math.Sin(ang) * rad);
                    int lvl = g.MinLevel + _rng.NextInt(g.MaxLevel - g.MinLevel + 1);
                    EnemyEntity e = new EnemyEntity { Id = _nextId++, Kind = g.EnemyKind, KindIndex = _kinds.IndexOf(g.EnemyKind), Level = lvl, HomeX = x, HomeZ = -wz };
                    ResetEnemy(e);
                    Enemies.Add(e);
                }
            }
        }

        void ResetEnemy(EnemyEntity e)
        {
            if (e.IsEvent)
            {
                Event.Respawn(_combat);
                e.Body = Event.Body; e.Brain.Reset(); e.X = e.HomeX; e.Z = e.HomeZ; e.Stun = 0; e.Alive = true;
                foreach (PlayerEntity o in _players) Send(o, EventStatus("spawn"));
                Log("[evento] Orc Gigante apareceu");
                return;
            }
            if (e.IsBoss)
            {
                EnemyStats bs = BossScaling.For(e.Level);
                e.Demonic = false;
                e.Body = new Combatant(bs.Health, 100f, 0f, bs.Attack, bs.Defense, _combat);
                e.Brain.Reset(); e.Radius = 1.4f; e.Speed = 3f;
                e.X = e.HomeX; e.Z = e.HomeZ; e.Stun = 0; e.Alive = true; e.Facing = (float)Math.PI;
                return;
            }
            e.Demonic = e.Owner == null && DemonicRules.RollDemonic(_rng);   // inimigo de missão nunca é demoníaco (igual à prévia)
            EnemyStats s = EnemyScaling.For(e.Level);
            if (e.Kind == "brute") { s.Health *= 1.6f; s.Attack *= 1.3f; }
            if (e.Demonic) s = DemonicRules.Apply(s);
            e.Body = new Combatant(s.Health, 100f, 0f, s.Attack, s.Defense, _combat);
            e.Brain.Reset();
            e.Radius = e.Kind == "brute" || e.Kind == "thorn_beast" ? 0.8f : 0.55f;
            e.Speed = e.Kind == "wolf" ? 4.6f : 3.4f;
            e.X = e.HomeX; e.Z = e.HomeZ; e.Stun = 0; e.Alive = true; e.Facing = 0;
        }

        void UpdateEnemy(EnemyEntity e, float dt)
        {
            if (!e.Alive)
            {
                e.Respawn -= dt;
                if (e.Respawn <= 0) ResetEnemy(e);
                return;
            }
            PlayerEntity target = null;
            float best = Config.EnemySleepRadius * Config.EnemySleepRadius;
            foreach (PlayerEntity p in _players)
            {
                if (e.Owner != null && e.Owner != p) continue;
                if (e.Inst != p.Inst) continue;   // masmorra e mundo não se misturam
                float dx = p.X - e.X, dz = p.Z - e.Z, d2 = dx * dx + dz * dz;
                if (d2 < best && (!p.Body.IsDead || target == null)) { best = d2; target = p; }
            }
            if (target == null) return;   // ninguém perto: dorme (economiza CPU)
            if (e.IsEvent)   // o Orc Gigante fica na arena dele (não invade a vila)
            {
                float hx = target.X - e.HomeX, hz = target.Z - e.HomeZ;
                if (hx * hx + hz * hz > 24f * 24f)
                {
                    float bx = e.HomeX - e.X, bz = e.HomeZ - e.Z, bd = (float)Math.Sqrt(bx * bx + bz * bz);
                    if (bd > 0.5f) { e.X += bx / bd * e.Speed * dt; e.Z += bz / bd * e.Speed * dt; e.Facing = (float)Math.Atan2(bx, bz); e.LastAction = AiAction.Chase; }
                    else e.LastAction = AiAction.Idle;
                    e.Body.Tick(dt);
                    return;
                }
            }
            e.Body.Tick(dt);
            e.Flash -= dt;
            float tx = target.X - e.X, tz = target.Z - e.Z, dist = (float)Math.Sqrt(tx * tx + tz * tz);
            if (e.Stun > 0) { e.Stun -= dt; e.LastAction = AiAction.Idle; return; }
            bool alive = !target.Body.IsDead;
            DemonicBehavior beh = e.Demonic ? DemonicRules.BehaviorToward(target.State.Profile.Race) : DemonicBehavior.Attack;
            if (beh == DemonicBehavior.Ignore) { e.LastAction = AiAction.Idle; return; }
            if (beh == DemonicBehavior.Flee && dist < e.Brain.AggroRange && dist > 0.01f)
            {
                e.X -= tx / dist * e.Speed * 1.1f * dt; e.Z -= tz / dist * e.Speed * 1.1f * dt;
                e.Facing = (float)Math.Atan2(-tx, -tz);
                e.LastAction = AiAction.Chase;
                ClampEnemy(e);
                return;
            }
            AiAction a = e.Brain.Update(dt, Math.Max(0, dist - (e.Radius - 0.5f)), alive);
            e.LastAction = a;
            if (a != AiAction.Idle && dist > 0.01f) e.Facing = (float)Math.Atan2(tx, tz);
            if (a == AiAction.Chase && dist > 0.01f) { e.X += tx / dist * e.Speed * dt; e.Z += tz / dist * e.Speed * dt; }
            if (a == AiAction.Strike && dist <= e.Brain.AttackRange + 0.8f + e.Radius && !target.Powers.Airborne) HitPlayer(e, target);   // voando fica fora do alcance corpo a corpo
            // não atravessa o jogador
            float min = e.Radius + 0.45f;
            tx = target.X - e.X; tz = target.Z - e.Z; dist = (float)Math.Sqrt(tx * tx + tz * tz);
            if (dist > 0.001f && dist < min) { e.X -= tx / dist * (min - dist); e.Z -= tz / dist * (min - dist); }
            ClampEnemy(e);
        }

        static void ClampEnemy(EnemyEntity e)
        {
            if (e.Inst != null) { e.X = Clamp(e.X, e.Inst.X0 - 9.4f, e.Inst.X0 + 9.4f); e.Z = Clamp(e.Z, -(e.Inst.Total - 0.8f), -0.6f); return; }
            e.X = Clamp(e.X, MinX, MaxX); e.Z = Clamp(e.Z, MinZ, MaxZ);
        }

        void HitPlayer(EnemyEntity e, PlayerEntity p)
        {
            HitResult r = p.Body.ReceiveHit(e.Body.Attack);
            if (r.Outcome == HitOutcome.Parried) e.Stun = 1.5f;
            if (r.DamageTaken > 0 || r.Outcome == HitOutcome.Parried || r.Outcome == HitOutcome.Evaded)
                Broadcast(p.X, p.Z, new List<object> { "d", 1, p.Id, (int)Math.Round(r.DamageTaken), (int)r.Outcome });
            if (r.Outcome == HitOutcome.Killed) p.DeadTimer = Config.RespawnSeconds;
        }

        // ------------------------------------------------------------ PvP
        PvpCheck CanPvp(PlayerEntity a, PlayerEntity v)
        {
            if (a.Inst != v.Inst) return PvpCheck.SafeZone;   // mundos separados (masmorra x mundo, instâncias diferentes)
            if (a.Inst != null)   // masmorra: só com o PvP do grupo ligado pelo líder; aí o grupo pode lutar entre si
                return PvpState.CanAttack(a.AccountId, v.AccountId, Pvp(a), Pvp(v), Time, null, true, a.Inst.Pvp, false, v.Body.IsDead);
            RegionDefinition reg = Map.RegionAt(v.X, -v.Z), regA = Map.RegionAt(a.X, -a.Z);
            // os dois precisam estar fora da vila
            if (regA == null || !PvpRules.Allowed(regA, false, false)) return PvpCheck.SafeZone;
            return PvpState.CanAttack(a.AccountId, v.AccountId, Pvp(a), Pvp(v), Time, reg, false, false, Parties.SameParty(a.AccountId, v.AccountId), v.Body.IsDead);
        }

        void HitPlayerPvp(PlayerEntity a, PlayerEntity v, float raw)
        {
            if (CanPvp(a, v) != PvpCheck.Allowed) return;
            Pvp(a).OnAttacked(Time);
            HitResult r = v.Body.ReceiveHit(raw);
            Broadcast(v.X, v.Z, new List<object> { "d", 1, v.Id, (int)Math.Round(r.DamageTaken), (int)r.Outcome });
            if (r.Outcome != HitOutcome.Killed) return;
            v.DeadTimer = Config.RespawnSeconds;
            long gold = PvpState.OnKill(a.AccountId, v.AccountId, Pvp(a), Pvp(v), v.State.Profile.Level, Time);
            a.State.Profile.Wallet.Gold += gold;
            a.State.Counters.PvpWins++;
            a.MeDirty = true;
            StringBuilder sb = new StringBuilder(96);
            sb.Append("{\"t\":\"pvp\",\"k\":\"win\",\"n\":"); Json.WriteString(sb, v.Name); sb.Append(",\"g\":").Append(gold).Append('}');
            Send(a, sb.ToString());
            sb.Length = 0;
            sb.Append("{\"t\":\"pvp\",\"k\":\"lost\",\"n\":"); Json.WriteString(sb, a.Name); sb.Append(",\"s\":").Append((int)PvpConfig.ProtectionSeconds).Append('}');
            Send(v, sb.ToString());
        }

        // ------------------------------------------------------------ evento: Orc Gigante
        void SpawnEvent()
        {
            Event = new EventBossState(EventDef, _combat);
            if (!_kinds.Contains(EventDef.Kind)) _kinds.Add(EventDef.Kind);
            _eventEntity = new EnemyEntity { Id = _nextId++, Kind = EventDef.Kind, KindIndex = _kinds.IndexOf(EventDef.Kind), Level = EventDef.Level, IsEvent = true,
                HomeX = EventDef.WorldX, HomeZ = -EventDef.WorldZ, X = EventDef.WorldX, Z = -EventDef.WorldZ, Radius = 1.6f, Speed = 2.8f, Body = Event.Body };
            Enemies.Add(_eventEntity);
        }

        void HitEvent(PlayerEntity p, EnemyEntity e, float raw)
        {
            HitResult r;
            bool dead = Event.Hit(p.AccountId, raw, out r);
            e.Flash = 0.1f;
            if (r.DamageTaken > 0) Broadcast(e.X, e.Z, new List<object> { "d", 0, e.Id, (int)Math.Round(r.DamageTaken), (int)r.Outcome });
            if (r.Outcome == HitOutcome.FuryTriggered) foreach (PlayerEntity o in _players) Send(o, EventStatus("fury"));
            if (!dead) return;
            e.Alive = false;
            e.Respawn = EventDef.RespawnSeconds;
            int rewarded = 0;
            foreach (string acc in Event.Participants)
            {
                PlayerEntity w;
                if (!_byAccount.TryGetValue(acc, out w)) continue;   // recompensa só para quem ainda está online
                SendReward(w, Event.Reward(w.State, _rng));
                rewarded++;
            }
            foreach (PlayerEntity o in _players) Send(o, EventStatus("down"));
            Log("[evento] Orc Gigante derrotado; " + rewarded + " jogadores recompensados");
        }

        string EventStatus(string k)
        {
            return "{\"t\":\"evt\",\"k\":\"" + k + "\",\"f\":" + Event.FuriesUsed + ",\"r\":" + (int)Math.Ceiling(_eventEntity == null || _eventEntity.Alive ? 0 : _eventEntity.Respawn)
                 + ",\"x\":" + EventDef.WorldX.ToString(CultureInfo.InvariantCulture) + ",\"z\":" + EventDef.WorldZ.ToString(CultureInfo.InvariantCulture) + "}";
        }

        // ------------------------------------------------------------ grupos
        PlayerEntity ByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (PlayerEntity o in _players) if (string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) return o;
            return null;
        }

        void OnParty(PlayerEntity p, Dictionary<string, object> m)
        {
            string op = Json.Str(Json.Get(m, "op"), "");
            PartyResult r = PartyResult.NotFound;
            PlayerEntity target = ByName(Json.Str(Json.Get(m, "n")));
            Party before = Parties.Of(p.AccountId);
            switch (op)
            {
                case "invite":
                    if (target == null) break;
                    r = Parties.Invite(p.AccountId, target.AccountId);
                    if (r == PartyResult.Ok)
                    {
                        StringBuilder sb = new StringBuilder(64); sb.Append("{\"t\":\"pinv\",\"n\":"); Json.WriteString(sb, p.Name); sb.Append('}');
                        Send(target, sb.ToString());
                        SendParty(Parties.Of(p.AccountId));
                    }
                    break;
                case "accept": r = Parties.Accept(p.AccountId); if (r == PartyResult.Ok) SendParty(Parties.Of(p.AccountId)); break;
                case "decline": Parties.Decline(p.AccountId); r = PartyResult.Ok; break;
                case "leave": { Party left = Parties.Leave(p.AccountId); r = left != null ? PartyResult.Ok : PartyResult.NotInParty; if (left != null) SendParty(left); SendNoParty(p); break; }
                case "kick":
                    if (target == null) break;
                    r = Parties.Kick(p.AccountId, target.AccountId);
                    if (r == PartyResult.Ok) { SendParty(before); SendNoParty(target); }
                    break;
                case "config":
                    r = Parties.Configure(p.AccountId, Json.Str(Json.Get(m, "loot"), "") == "Compete" ? LootMode.Compete : LootMode.Shared, Json.Bool(Json.Get(m, "pvp")));
                    if (r == PartyResult.Ok) SendParty(Parties.Of(p.AccountId));
                    break;
                default: return;
            }
            Send(p, "{\"t\":\"partyr\",\"op\":\"" + op + "\",\"r\":\"" + r + "\"}");
        }

        void SendNoParty(PlayerEntity p) { Send(p, "{\"t\":\"party\",\"none\":true}"); }

        void SendParty(Party party)
        {
            if (party == null) return;
            StringBuilder sb = new StringBuilder(256);
            sb.Append("{\"t\":\"party\",\"leader\":");
            PlayerEntity leader;
            Json.WriteString(sb, _byAccount.TryGetValue(party.Leader ?? "", out leader) ? leader.Name : "?");
            sb.Append(",\"loot\":\"").Append(party.Loot).Append("\",\"pvp\":").Append(party.DungeonPvp ? "true" : "false").Append(",\"m\":[");
            bool first = true;
            foreach (string acc in party.Members)
            {
                PlayerEntity o;
                if (!_byAccount.TryGetValue(acc, out o)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('['); Json.WriteString(sb, o.Name); sb.Append(',').Append(o.Id).Append(',').Append(o.State.Profile.Level).Append(']');
            }
            sb.Append("]}");
            string msg = sb.ToString();
            foreach (string acc in party.Members) { PlayerEntity o; if (_byAccount.TryGetValue(acc, out o)) Send(o, msg); }
        }

        // ------------------------------------------------------------ mercado
        void OnMarket(PlayerEntity p, Dictionary<string, object> m)
        {
            string op = Json.Str(Json.Get(m, "op"), "");
            MarketResult r = MarketResult.NotFound;
            long extra = 0;
            switch (op)
            {
                case "browse": SendMarket(p); return;
                case "list":
                {
                    Listing l;
                    long price = Json.Long(Json.Get(m, "p"), 0);
                    r = Market.List(p.AccountId, p.Name, p.State, Json.Int(Json.Get(m, "i"), -1), Json.Int(Json.Get(m, "q"), 1), price, _items, Time, out l);
                    if (r == MarketResult.Ok) extra = MarketService.Fee(price);
                    break;
                }
                case "buy":
                {
                    Listing sold;
                    r = Market.Buy(p.AccountId, p.State, Json.Int(Json.Get(m, "id"), -1), _items, out sold);
                    if (r == MarketResult.Ok)
                    {
                        PlayerEntity seller;
                        if (_byAccount.TryGetValue(sold.Seller, out seller))
                        {
                            long got = Market.CollectPayout(sold.Seller, seller.State);
                            StringBuilder sb = new StringBuilder(96); sb.Append("{\"t\":\"mkt_sold\",\"i\":"); Json.WriteString(sb, sold.ItemId); sb.Append(",\"g\":").Append(got).Append('}');
                            Send(seller, sb.ToString());
                            seller.MeDirty = true;
                        }
                    }
                    break;
                }
                case "cancel": r = Market.Cancel(p.AccountId, p.State, Json.Int(Json.Get(m, "id"), -1), _items); break;
                default: return;
            }
            if (r == MarketResult.Ok) { SaveMarket(); Save(p); }
            StringBuilder me = new StringBuilder(2048);
            me.Append("{\"t\":\"me\",\"save\":"); Json.Write(me, SaveCodec.Capture(p.State)); me.Append('}');
            Send(p, me.ToString());
            p.MeDirty = false;
            Send(p, "{\"t\":\"mktr\",\"op\":\"" + op + "\",\"r\":\"" + r + "\",\"fee\":" + extra + "}");
            SendMarket(p);
        }

        void SendMarket(PlayerEntity p)
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.Append("{\"t\":\"mkt\",\"l\":[");
            int n = 0;
            for (int i = Market.Listings.Count - 1; i >= 0 && n < 200; i--, n++)
            {
                Listing l = Market.Listings[i];
                if (n > 0) sb.Append(',');
                sb.Append('[').Append(l.Id).Append(','); Json.WriteString(sb, l.SellerName); sb.Append(','); Json.WriteString(sb, l.ItemId);
                sb.Append(',').Append(l.Quantity).Append(',').Append(l.Upgrade).Append(',').Append(l.Price).Append(',').Append(l.Seller == p.AccountId ? 1 : 0).Append(']');
            }
            sb.Append("]}");
            Send(p, sb.ToString());
        }

        void SaveMarket()
        {
            if (MarketPath == null) return;
            List<object> ls = new List<object>();
            foreach (Listing l in Market.Listings) ls.Add(new List<object> { l.Id, l.Seller, l.SellerName, l.ItemId, l.Quantity, l.Upgrade, l.Price });
            Dictionary<string, object> pay = new Dictionary<string, object>();
            foreach (KeyValuePair<string, long> kv in Market.Payouts) pay[kv.Key] = kv.Value;
            Nexoria.Server.Auth.AtomicFile.Write(MarketPath, Json.Serialize(new Dictionary<string, object> { { "next", Market.NextId }, { "listings", ls }, { "payouts", pay } }));
        }

        public void LoadMarket(string path)
        {
            MarketPath = path;
            if (!System.IO.File.Exists(path)) return;
            Dictionary<string, object> d = Json.Obj(Json.Parse(System.IO.File.ReadAllText(path)));
            Market.NextId = Math.Max(1, Json.Int(Json.Get(d, "next"), 1));
            foreach (object o in Json.Arr(Json.Get(d, "listings")) ?? new List<object>())
            {
                List<object> a = Json.Arr(o);
                if (a == null || a.Count < 7 || !_items.Has(Json.Str(a[3]))) continue;
                Market.Listings.Add(new Listing { Id = Json.Int(a[0]), Seller = Json.Str(a[1]), SellerName = Json.Str(a[2]), ItemId = Json.Str(a[3]), Quantity = Json.Int(a[4]), Upgrade = Json.Int(a[5]), Price = Json.Long(a[6]) });
            }
            Dictionary<string, object> pay = Json.Obj(Json.Get(d, "payouts"));
            if (pay != null) foreach (KeyValuePair<string, object> kv in pay) Market.RestorePayout(kv.Key, Json.Long(kv.Value));
        }

        // ------------------------------------------------------------ Fase 6: poderes
        void OnPower(PlayerEntity p, string k, float yaw)
        {
            PowerResult r;
            if (k == "fly")
            {
                r = p.Powers.ToggleFlight(p.State, p.Body);
                Send(p, "{\"t\":\"powr\",\"k\":\"fly\",\"r\":\"" + r + "\",\"on\":" + (p.Powers.Flying ? "true" : "false") + ",\"cd\":0}");
                p.StatsKey = -1;
                return;
            }
            if (k == "arm")
            {
                SupremeDef d;
                r = p.Powers.TryArmSupreme(p.State, p.Body, out d);
                if (r == PowerResult.Ok)
                {
                    if (!float.IsNaN(yaw) && !float.IsInfinity(yaw)) p.Facing = yaw;
                    Broadcast(p.X, p.Z, new List<object> { "fx", "arm", p.Id, Round(p.X), Round(p.Z), d.Id, d.Shape.ToString(), d.Reach, d.Offset, Round(p.Facing), d.Color });
                    float raw = (d.Magic ? p.Stats.MagicPower : p.Body.Attack) * d.Damage;
                    foreach (EnemyEntity e in Enemies.ToArray())
                    {
                        if (!e.Alive || !CanTouch(p, e) || !SupremeArea.Hits(d, p.X, p.Z, p.Facing, e.X, e.Z, e.Radius)) continue;
                        if (d.Stun > 0 && !e.IsEvent && !e.IsBoss) e.Stun = Math.Max(e.Stun, d.Stun);   // Bosses não ficam atordoados
                        HitEnemy(p, e, raw);
                    }
                    foreach (PlayerEntity o in _players.ToArray())
                        if (o != p && SupremeArea.Hits(d, p.X, p.Z, p.Facing, o.X, o.Z, 0.45f)) HitPlayerPvp(p, o, raw);
                }
                Send(p, "{\"t\":\"powr\",\"k\":\"arm\",\"r\":\"" + r + "\",\"cd\":" + (int)Math.Ceiling(p.Powers.ArmCooldown) + (r == PowerResult.Ok ? ",\"id\":\"" + d.Id + "\"" : "") + "}");
                return;
            }
            if (k == "form")
            {
                r = p.Powers.TryForm(p.State, p.Body);
                if (r == PowerResult.Ok) { p.StatsKey = -1; RefreshStats(p, false); p.InfoDirty = true; Broadcast(p.X, p.Z, new List<object> { "fx", "form", p.Id, Round(p.X), Round(p.Z) }); }
            }
            else
            {
                RacePower pw;
                r = p.Powers.TrySupreme(p.State, p.Body, out pw);
                if (r == PowerResult.Ok)
                {
                    Broadcast(p.X, p.Z, new List<object> { "fx", "sup", p.Id, Round(p.X), Round(p.Z), pw.SupremeRadius, p.State.Profile.Race.ToString() });
                    float raw = Math.Max(p.Body.Attack, p.Stats.MagicPower) * pw.SupremeDamage, r2 = pw.SupremeRadius * pw.SupremeRadius;
                    foreach (EnemyEntity e in Enemies.ToArray())
                    {
                        if (!e.Alive || !CanTouch(p, e)) continue;
                        float dx = e.X - p.X, dz = e.Z - p.Z;
                        if (dx * dx + dz * dz <= r2 + e.Radius) HitEnemy(p, e, raw);
                    }
                    foreach (PlayerEntity o in _players.ToArray())
                    {
                        if (o == p) continue;
                        float dx = o.X - p.X, dz = o.Z - p.Z;
                        if (dx * dx + dz * dz <= r2) HitPlayerPvp(p, o, raw);
                    }
                }
            }
            Send(p, "{\"t\":\"powr\",\"k\":\"" + (k == "form" ? "form" : "sup") + "\",\"r\":\"" + r + "\",\"cd\":" + (int)Math.Ceiling(k == "form" ? p.Powers.FormCooldown : p.Powers.SupremeCooldown) + "}");
        }

        // ------------------------------------------------------------ anti-cheat
        void Suspicious(PlayerEntity p, string why)
        {
            if (++p.Rejected < 100) return;   // >100 ações impossíveis em 10 s: macro/bot, não dedo humano
            AppendLog("anticheat.log", p.Name + " (" + p.AccountId + "): " + why + " — desconectado");
            p.Conn.Send("{\"t\":\"kicked\",\"r\":\"anticheat\"}");
            p.Conn.Close(4001);
            p.Rejected = 0;
        }

        void AppendLog(string file, string line)
        {
            Log("[" + file + "] " + line);
            if (DataDir == null) return;
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(DataDir, file), DateTime.UtcNow.ToString("u") + " " + line + Environment.NewLine); } catch { }
        }

        // ------------------------------------------------------------ guildas
        void OnGuild(PlayerEntity p, Dictionary<string, object> m)
        {
            string op = Json.Str(Json.Get(m, "op"), "");
            GuildResult r = GuildResult.NotFound;
            PlayerEntity t = ByName(Json.Str(Json.Get(m, "n")));
            Guild before = Guilds.Of(p.AccountId);
            switch (op)
            {
                case "create": r = Guilds.Create(p.AccountId, Json.Str(Json.Get(m, "n")), Json.Str(Json.Get(m, "sym")), Json.Str(Json.Get(m, "col"))); break;
                case "invite":
                    if (t == null) break;
                    r = Guilds.Invite(p.AccountId, t.AccountId);
                    if (r == GuildResult.Ok) { StringBuilder sb = new StringBuilder(96); sb.Append("{\"t\":\"ginv\",\"g\":"); Json.WriteString(sb, before.Name); sb.Append('}'); Send(t, sb.ToString()); }
                    break;
                case "accept": r = Guilds.Accept(p.AccountId); break;
                case "leave": r = Guilds.Leave(p.AccountId); break;
                case "kick": if (t != null) { r = Guilds.Kick(p.AccountId, t.AccountId); if (r == GuildResult.Ok) SendGuild(t); } break;
                default: return;
            }
            if (r == GuildResult.Ok) SaveGuilds();
            Guild now = Guilds.Of(p.AccountId) ?? before;
            if (now != null) foreach (string acc in now.Members) { PlayerEntity o; if (_byAccount.TryGetValue(acc, out o)) SendGuild(o); }
            SendGuild(p);
            Send(p, "{\"t\":\"guildr\",\"op\":\"" + op + "\",\"r\":\"" + r + "\"}");
        }

        void SendGuild(PlayerEntity p)
        {
            Guild g = Guilds.Of(p.AccountId);
            StringBuilder sb = new StringBuilder(256);
            if (g == null) { sb.Append("{\"t\":\"guild\",\"none\":true"); string inv = Guilds.PendingInvite(p.AccountId); if (inv != null) { sb.Append(",\"inv\":"); Json.WriteString(sb, inv); } sb.Append('}'); Send(p, sb.ToString()); return; }
            sb.Append("{\"t\":\"guild\",\"name\":"); Json.WriteString(sb, g.Name); sb.Append(",\"sym\":"); Json.WriteString(sb, g.Symbol);
            sb.Append(",\"col\":"); Json.WriteString(sb, g.Color); sb.Append(",\"leader\":"); Json.WriteString(sb, NameOf(g.Leader)); sb.Append(",\"m\":[");
            for (int i = 0; i < g.Members.Count; i++) { if (i > 0) sb.Append(','); Json.WriteString(sb, NameOf(g.Members[i])); }
            sb.Append("]}");
            Send(p, sb.ToString());
        }

        string NameOf(string acc)
        {
            PlayerEntity o;
            if (_byAccount.TryGetValue(acc, out o)) return o.Name;
            Nexoria.Server.Auth.Account a = Accounts != null ? Accounts.Get(acc) : null;
            return a != null ? a.Name : "?";
        }

        void SaveGuilds()
        {
            if (DataDir == null) return;
            List<object> l = new List<object>();
            foreach (Guild g in Guilds.ByName.Values) l.Add(new Dictionary<string, object> { { "name", g.Name }, { "sym", g.Symbol }, { "col", g.Color }, { "leader", g.Leader }, { "m", new List<object>(g.Members) } });
            Nexoria.Server.Auth.AtomicFile.Write(System.IO.Path.Combine(DataDir, "guildas.json"), Json.Serialize(l));
        }

        public void LoadGuilds()
        {
            string path = DataDir == null ? null : System.IO.Path.Combine(DataDir, "guildas.json");
            if (path == null || !System.IO.File.Exists(path)) return;
            foreach (object o in Json.Arr(Json.Parse(System.IO.File.ReadAllText(path))) ?? new List<object>())
            {
                Dictionary<string, object> d = Json.Obj(o);
                Guild g = new Guild { Name = Json.Str(Json.Get(d, "name")), Symbol = Json.Str(Json.Get(d, "sym")), Color = Json.Str(Json.Get(d, "col")), Leader = Json.Str(Json.Get(d, "leader")) };
                foreach (object m in Json.Arr(Json.Get(d, "m")) ?? new List<object>()) g.Members.Add(Json.Str(m));
                if (g.Name != null && g.Members.Count > 0) Guilds.Restore(g);
            }
        }

        // ------------------------------------------------------------ rankings (todas as contas salvas; online ao vivo)
        void OnRank(PlayerEntity p, string cat)
        {
            if (Array.IndexOf(Rankings.Categories, cat) < 0) cat = "level";
            if (Time - _rankAt > 60) RebuildRanks();
            List<RankEntry> l;
            _rankCache.TryGetValue(cat, out l);
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("{\"t\":\"rank\",\"c\":\"").Append(cat).Append("\",\"l\":[");
            for (int i = 0; l != null && i < l.Count; i++)
            {
                if (i > 0) sb.Append(',');
                long v = cat == "level" ? l[i].Value / 1000000000L : l[i].Value;
                sb.Append('['); Json.WriteString(sb, l[i].Name); sb.Append(',').Append(v).Append(']');
            }
            sb.Append("]}");
            Send(p, sb.ToString());
        }

        void RebuildRanks()
        {
            _rankAt = Time;
            Dictionary<string, KeyValuePair<string, PlayerState>> all = new Dictionary<string, KeyValuePair<string, PlayerState>>();
            if (DataDir != null)
                foreach (string f in System.IO.Directory.GetFiles(System.IO.Path.Combine(DataDir, "characters"), "*.json"))
                {
                    try
                    {
                        string acc = System.IO.Path.GetFileNameWithoutExtension(f);
                        Dictionary<string, object> d = Json.Obj(Json.Parse(_store.Load(acc)));
                        all[acc] = new KeyValuePair<string, PlayerState>(Json.Str(Json.Get(d, "name"), NameOf(acc)), SaveCodec.Restore(Json.Get(d, "save"), _races, _items, _rng, _loot));
                    }
                    catch { }
                }
            foreach (PlayerEntity o in _players) all[o.AccountId] = new KeyValuePair<string, PlayerState>(o.Name, o.State);
            foreach (string c in Rankings.Categories) _rankCache[c] = Rankings.Top(c, all.Values, 20);
        }

        // ------------------------------------------------------------ painel do criador (só contas em dados/admins.txt)
        void OnAdmin(PlayerEntity p, Dictionary<string, object> m)
        {
            if (!p.IsAdmin) { AppendLog("admin.log", "NEGADO: " + p.Name + " tentou usar o painel"); Suspicious(p, "painel sem permissão"); return; }
            string cmd = Json.Str(Json.Get(m, "cmd"), ""), n = Json.Str(Json.Get(m, "n"), "");
            PlayerEntity t = ByName(n);
            string res = "ok";
            switch (cmd)
            {
                case "give":
                {
                    string id = Json.Str(Json.Get(m, "item"), ""); int q = Math.Max(1, Math.Min(999, Json.Int(Json.Get(m, "q"), 1)));
                    if (t == null || !_items.Has(id)) { res = "not_found"; break; }
                    int got = t.State.Inventory.Add(id, q); t.MeDirty = true; res = "given:" + got; break;
                }
                case "gold": if (t == null) { res = "not_found"; break; } t.State.Profile.Wallet.Gold += Math.Max(0, Json.Long(Json.Get(m, "q"), 0)); t.MeDirty = true; break;
                case "kick": if (t == null) { res = "not_found"; break; } t.Conn.Send("{\"t\":\"kicked\",\"r\":\"admin\"}"); t.Conn.Close(4002); break;
                case "ban":
                    if (Accounts == null || !Accounts.SetBanned(n, true)) { res = "not_found"; break; }
                    if (t != null) { t.Conn.Send("{\"t\":\"kicked\",\"r\":\"banned\"}"); t.Conn.Close(4003); }
                    break;
                case "unban": if (Accounts == null || !Accounts.SetBanned(n, false)) res = "not_found"; break;
                case "say":
                {
                    string text = Json.Str(Json.Get(m, "m"), "").Trim(); if (text.Length > 160) text = text.Substring(0, 160);
                    StringBuilder sb = new StringBuilder(200); sb.Append("{\"t\":\"chat\",\"n\":\"[Criador]\",\"m\":"); Json.WriteString(sb, text); sb.Append('}');
                    foreach (PlayerEntity o in _players) Send(o, sb.ToString());
                    break;
                }
                case "event_now": if (!_eventEntity.Alive) { _eventEntity.Respawn = 0.01f; } else res = "already_alive"; break;
                case "event_respawn": EventDef.SetRespawn(Json.Int(Json.Get(m, "q"), 60) * 60f); res = "respawn_min:" + (int)(EventDef.RespawnSeconds / 60); break;
                case "xp":   // painel: dar XP (ex.: preparar teste ou recompensa manual)
                {
                    if (t == null) { res = "not_found"; break; }
                    long q = Math.Max(0, Math.Min(OfflineSync.TotalXp(GameRules.MaxLevel, 0), Json.Long(Json.Get(m, "q"), 0)));
                    int before = t.State.Profile.Level; t.State.GrantXpAndGold(q, 0); t.MeDirty = true;
                    if (t.State.Profile.Level != before) RefreshStats(t, true);
                    res = "level:" + t.State.Profile.Level; break;
                }
                case "race":   // painel: transformar em qualquer raça (seção do painel do criador); evolução recomeça
                {
                    RaceId rid;
                    if (t == null || !Enum.TryParse(Json.Str(Json.Get(m, "r"), ""), out rid) || !Enum.IsDefined(typeof(RaceId), rid)) { res = "not_found"; break; }
                    t.State.Profile.Race = rid; t.State.Profile.Evolution.RestoreStageForTests(0);
                    t.StatsKey = -1; t.InfoDirty = true; t.MeDirty = true; res = "race:" + rid; break;
                }
                case "teleport": if (t == null) { res = "not_found"; break; } if (t.Inst != null || p.Inst != null) { res = "in_dungeon"; break; } p.X = t.X + 1; p.Z = t.Z; break;
                default: res = "unknown"; break;
            }
            AppendLog("admin.log", p.Name + " " + cmd + " " + n + " -> " + res);
            Send(p, "{\"t\":\"admr\",\"cmd\":\"" + cmd + "\",\"r\":\"" + res + "\"}");
        }

        // ------------------------------------------------------------ Fase 7: offline
        string Sign(string account, long issued, string save)
        {
            using (System.Security.Cryptography.HMACSHA256 h = new System.Security.Cryptography.HMACSHA256(OfflineKey))
                return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(account + "|" + issued + "|" + save)));
        }

        static long NowMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        void OnOfflineGet(PlayerEntity p)
        {
            if (OfflineKey == null) return;
            string save = Json.Serialize(SaveCodec.Capture(p.State));
            long issued = NowMs();
            StringBuilder sb = new StringBuilder(save.Length + 200);
            sb.Append("{\"t\":\"off_base\",\"issued\":").Append(issued).Append(",\"s\":"); Json.WriteString(sb, save);
            sb.Append(",\"sig\":"); Json.WriteString(sb, Sign(p.AccountId, issued, save)); sb.Append('}');
            Send(p, sb.ToString());
        }

        void OnOfflineSync(PlayerEntity p, Dictionary<string, object> m)
        {
            string err = null;
            long issued = Json.Long(Json.Get(m, "issued"), 0);
            string s = Json.Str(Json.Get(m, "s"), ""), sig = Json.Str(Json.Get(m, "sig"), "");
            if (OfflineKey == null) err = "disabled";
            else
            {
                string want = Sign(p.AccountId, issued, s);
                int diff = want.Length ^ sig.Length;
                for (int i = 0; i < Math.Min(want.Length, sig.Length); i++) diff |= want[i] ^ sig[i];
                if (diff != 0) err = "bad_signature";              // base falsificada ou de outra conta
                else if (issued <= p.OfflineUsed) err = "already_used";   // a mesma base não vale duas vezes
                else if (issued > NowMs() + 60000) err = "bad_time";
            }
            SyncReport rep = null;
            if (err == null)
            {
                try
                {
                    PlayerState baseline = SaveCodec.Restore(Json.Parse(s), _races, _items, _rng, _loot);
                    PlayerState offline = SaveCodec.Restore(Json.Get(m, "off"), _races, _items, _rng, _loot);
                    double played = Math.Min(Math.Max(0, Json.Num(Json.Get(m, "played"), 0)), (NowMs() - issued) / 1000.0);
                    rep = OfflineSync.Merge(p.State, baseline, offline, played, _items);
                    p.OfflineUsed = issued;
                    RefreshStats(p, rep.LevelsGained > 0);
                    Save(p);
                    Log("[offline] " + p.Name + ": +" + rep.XpAccepted + " XP (cortado " + rep.XpClipped + "), +" + rep.GoldAccepted + " ouro (cortado " + rep.GoldClipped + ")");
                }
                catch (FormatException) { err = "bad_save"; }
            }
            StringBuilder me = new StringBuilder(2048);
            me.Append("{\"t\":\"me\",\"save\":"); Json.Write(me, SaveCodec.Capture(p.State)); me.Append('}');
            Send(p, me.ToString());
            StringBuilder sb = new StringBuilder(256);
            sb.Append("{\"t\":\"off_r\"");
            if (err != null) sb.Append(",\"err\":\"").Append(err).Append('"');
            else sb.Append(",\"xp\":").Append(rep.XpAccepted).Append(",\"xpCut\":").Append(rep.XpClipped).Append(",\"gold\":").Append(rep.GoldAccepted)
                   .Append(",\"goldCut\":").Append(rep.GoldClipped).Append(",\"lv\":").Append(rep.LevelsGained).Append(",\"items\":").Append(rep.ItemsAccepted.Count)
                   .Append(",\"rejected\":").Append(rep.ItemsRejected.Count).Append(",\"stages\":").Append(rep.StagesAccepted).Append(",\"race\":").Append(rep.RaceIgnored ? "true" : "false");
            sb.Append('}');
            Send(p, sb.ToString());
        }

        // ------------------------------------------------------------ envio
        void Broadcast(float x, float z, List<object> ev)
        {
            float r2 = Config.InterestRadius * Config.InterestRadius;
            foreach (PlayerEntity p in _players)
            {
                float dx = p.X - x, dz = p.Z - z;
                if (dx * dx + dz * dz <= r2) p.Events.Add(ev);
            }
        }

        static void Send(PlayerEntity p, string msg) { p.Conn.Send(msg); }

        readonly List<KeyValuePair<float, PlayerEntity>> _near = new List<KeyValuePair<float, PlayerEntity>>();
        readonly StringBuilder _sb = new StringBuilder(8192);

        void FlushPlayer(PlayerEntity p, bool snapshot)
        {
            if (p.State.Profile.Level != p.LastLevel || LookKey(p) != p.LastWeapon || p.InfoDirty)
            {
                p.LastLevel = p.State.Profile.Level; p.LastWeapon = LookKey(p); p.InfoDirty = false;
                string info = PlayerInfo(p);
                foreach (PlayerEntity o in _players) Send(o, info);
            }
            if (p.MeDirty)
            {
                p.MeDirty = false;
                StringBuilder me = new StringBuilder(2048);
                me.Append("{\"t\":\"me\",\"save\":"); Json.Write(me, SaveCodec.Capture(p.State)); me.Append('}');
                Send(p, me.ToString());
            }
            if (p.Events.Count > 0)
            {
                StringBuilder ev = new StringBuilder(256);
                ev.Append("{\"t\":\"ev\",\"l\":");
                Json.Write(ev, p.Events);
                ev.Append('}');
                Send(p, ev.ToString());
                p.Events.Clear();
            }
            if (!snapshot) return;

            StringBuilder sb = _sb;
            sb.Length = 0;
            Combatant b = p.Body;
            sb.Append("{\"t\":\"s\",\"k\":").Append(Tick).Append(",\"a\":").Append(p.Seq).Append(",\"y\":[")
              .AppendFx((p.X)).Append(',').AppendFx((p.Z)).Append(',').AppendFx((p.Facing)).Append(',')
              .AppendFx((b.Health)).Append(',').AppendFx((b.MaxHealth)).Append(',').AppendFx((b.Stamina)).Append(',').AppendFx((b.MaxStamina)).Append(',')
              .AppendFx((b.Mana)).Append(',').AppendFx((b.MaxMana)).Append(',').Append(Flags(p)).Append("],\"p\":[");
            float r2 = Config.InterestRadius * Config.InterestRadius;
            _near.Clear();
            foreach (PlayerEntity o in _players)
            {
                if (o == p) continue;
                float dx = o.X - p.X, dz = o.Z - p.Z, d2 = dx * dx + dz * dz;
                if (d2 <= r2) _near.Add(new KeyValuePair<float, PlayerEntity>(d2, o));
            }
            if (_near.Count > Config.MaxPlayersPerSnapshot) _near.Sort((u, v) => u.Key.CompareTo(v.Key));
            int count = Math.Min(_near.Count, Config.MaxPlayersPerSnapshot);
            for (int i = 0; i < count; i++)
            {
                PlayerEntity o = _near[i].Value;
                if (i > 0) sb.Append(',');
                sb.Append('[').Append(o.Id).Append(',').AppendFx((o.X)).Append(',').AppendFx((o.Z)).Append(',').AppendFx((o.Facing)).Append(',')
                  .Append((int)Math.Ceiling(o.Body.Health / Math.Max(1f, o.Body.MaxHealth) * 100f)).Append(',').Append(Flags(o)).Append(']');
            }
            sb.Append("],\"e\":[");
            bool first = true;
            foreach (EnemyEntity e in Enemies)
            {
                if (!e.Alive || (e.Owner != null && e.Owner != p) || e.Inst != p.Inst) continue;
                float dx = e.X - p.X, dz = e.Z - p.Z;
                if (dx * dx + dz * dz > r2) continue;
                if (!first) sb.Append(',');
                first = false;
                int flags = (e.Demonic ? 8 : 0) | (e.LastAction == AiAction.Windup ? 16 : 0) | (e.Stun > 0 ? 128 : 0) | (e.Flash > 0 ? 256 : 0)
                          | (e.IsEvent ? (Event.FuriesUsed << 9) : 0) | (e.Owner != null ? 8192 : 0);
                sb.Append('[').Append(e.Id).Append(',').Append(e.KindIndex).Append(',').AppendFx((e.X)).Append(',').AppendFx((e.Z)).Append(',')
                  .AppendFx((e.Facing)).Append(',').Append((int)Math.Ceiling(e.Body.Health / Math.Max(1f, e.Body.MaxHealth) * 100f)).Append(',')
                  .Append(e.Level).Append(',').Append(flags).Append(']');
            }
            sb.Append("]}");
            Send(p, sb.ToString());
        }

        int Flags(PlayerEntity p)
        {
            return (p.Powers.Airborne ? 16384 : 0) | (p.Powers.FormActive ? 4096 : 0) | (Pvp(p).IsProtected(Time) ? 2048 : 0) | (p.Body.IsDead ? 1 : 0) | (p.Body.IsBlocking ? 2 : 0) | (p.Body.IsRunning ? 4 : 0) | (p.DodgeLeft > 0 ? 32 : 0) | (p.Swing > 0 ? 64 : 0);
        }

        string PlayerInfo(PlayerEntity p)
        {
            StringBuilder sb = new StringBuilder(128);
            sb.Append("{\"t\":\"pj\",\"id\":").Append(p.Id).Append(",\"n\":"); Json.WriteString(sb, p.Name);
            sb.Append(",\"r\":"); Json.WriteString(sb, p.State.Profile.Race.ToString());
            sb.Append(",\"l\":").Append(p.State.Profile.Level).Append(",\"w\":");
            string w = WeaponId(p);
            if (w == null) sb.Append("null"); else Json.WriteString(sb, w);
            ItemStack ar = p.State.Equipment.Get(EquipSlot.Armor), cl = p.State.Equipment.Get(EquipSlot.Cloak);
            sb.Append(",\"a\":"); if (ar == null) sb.Append("null"); else Json.WriteString(sb, ar.ItemId);
            sb.Append(",\"c\":"); if (cl == null) sb.Append("null"); else Json.WriteString(sb, cl.ItemId);
            sb.Append(",\"f\":").Append(p.State.Female ? "true" : "false");
            sb.Append(",\"s\":"); Json.WriteString(sb, p.State.Style);   // estilo de luta (animação dos golpes sem arma)
            sb.Append('}');
            return sb.ToString();
        }

        static string WeaponId(PlayerEntity p) { ItemStack s = p.State.Equipment.Get(EquipSlot.Weapon); return s == null ? null : s.ItemId; }
        /// <summary>Muda quando arma, armadura ou manto mudam (os outros jogadores redesenham o visual).</summary>
        static string LookKey(PlayerEntity p)
        {
            ItemStack a = p.State.Equipment.Get(EquipSlot.Armor), c = p.State.Equipment.Get(EquipSlot.Cloak);
            return WeaponId(p) + "|" + (a == null ? "" : a.ItemId) + "|" + (c == null ? "" : c.ItemId);
        }
        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        static double Round(float v) { return Math.Round(v, 2); }
        static string Num(double v) { return Math.Round(v, 2).ToString(CultureInfo.InvariantCulture); }

    }

    static class SbExt
    {
        /// <summary>Escreve com até 2 casas sem passar pela formatação do .NET (cara a 10 Hz × centenas de jogadores).</summary>
        public static StringBuilder AppendFx(this StringBuilder sb, double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return sb.Append('0');
            long c = (long)Math.Round(v * 100.0);
            if (c < 0) { sb.Append('-'); c = -c; }
            sb.Append(c / 100);
            long frac = c % 100;
            if (frac != 0) { sb.Append('.'); if (frac < 10) sb.Append('0'); sb.Append(frac % 10 == 0 ? frac / 10 : frac); }
            return sb;
        }
    }
}
