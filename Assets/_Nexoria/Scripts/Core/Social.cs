using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    // =====================================================================
    // GRUPOS (1 a 8 jogadores, formados antes da masmorra)
    // =====================================================================
    public enum LootMode { Shared, Compete }
    public enum PartyResult { Ok, AlreadyInParty, NotInParty, NotLeader, Full, NoInvite, SamePlayer, NotFound }

    public sealed class Party
    {
        public const int MaxMembers = 8;
        public readonly int Id;
        public string Leader;
        public readonly List<string> Members = new List<string>();
        public LootMode Loot = LootMode.Shared;
        public bool DungeonPvp;   // PvP opcional dentro da masmorra (o líder escolhe)
        public int Version;
        internal Party(int id, string leader) { Id = id; Leader = leader; Members.Add(leader); }
    }

    /// <summary>Grupos por id de jogador (o servidor usa o id da conta). Sem threads: quem chama garante uma thread só.</summary>
    public sealed class PartyService
    {
        readonly Dictionary<string, Party> _of = new Dictionary<string, Party>();
        readonly Dictionary<string, int> _invites = new Dictionary<string, int>();   // convidado -> id do grupo
        readonly Dictionary<int, Party> _byId = new Dictionary<int, Party>();
        int _next = 1;

        public Party Of(string player) { Party p; return player != null && _of.TryGetValue(player, out p) ? p : null; }
        public bool SameParty(string a, string b) { Party p = Of(a); return p != null && a != b && p == Of(b); }
        public int PendingInvite(string player) { int id; return _invites.TryGetValue(player, out id) ? id : 0; }

        public PartyResult Invite(string from, string to)
        {
            if (from == to) return PartyResult.SamePlayer;
            if (Of(to) != null) return PartyResult.AlreadyInParty;
            Party p = Of(from);
            if (p == null) { p = new Party(_next++, from); _of[from] = p; _byId[p.Id] = p; }
            if (p.Leader != from) return PartyResult.NotLeader;
            if (p.Members.Count >= Party.MaxMembers) return PartyResult.Full;
            _invites[to] = p.Id;
            return PartyResult.Ok;
        }

        public PartyResult Accept(string player)
        {
            int id;
            if (!_invites.TryGetValue(player, out id)) return PartyResult.NoInvite;
            _invites.Remove(player);
            Party p;
            if (!_byId.TryGetValue(id, out p) || p.Members.Count == 0) return PartyResult.NotFound;
            if (Of(player) != null) return PartyResult.AlreadyInParty;
            if (p.Members.Count >= Party.MaxMembers) return PartyResult.Full;
            p.Members.Add(player); _of[player] = p; p.Version++;
            return PartyResult.Ok;
        }

        public void Decline(string player) { _invites.Remove(player); }

        /// <summary>Sair (também ao desconectar). Se o líder sai, o próximo vira líder; grupo de 1 se desfaz.</summary>
        public Party Leave(string player)
        {
            Party p = Of(player);
            if (p == null) return null;
            p.Members.Remove(player); _of.Remove(player); p.Version++;
            if (p.Leader == player && p.Members.Count > 0) p.Leader = p.Members[0];
            if (p.Members.Count <= 1)
            {
                foreach (string m in p.Members) _of.Remove(m);
                p.Members.Clear();
                _byId.Remove(p.Id);
            }
            return p;
        }

        public PartyResult Kick(string leader, string target)
        {
            Party p = Of(leader);
            if (p == null) return PartyResult.NotInParty;
            if (p.Leader != leader) return PartyResult.NotLeader;
            if (leader == target || Of(target) != p) return PartyResult.NotFound;
            Leave(target);
            return PartyResult.Ok;
        }

        public PartyResult Configure(string leader, LootMode loot, bool dungeonPvp)
        {
            Party p = Of(leader);
            if (p == null) return PartyResult.NotInParty;
            if (p.Leader != leader) return PartyResult.NotLeader;
            p.Loot = loot; p.DungeonPvp = dungeonPvp; p.Version++;
            return PartyResult.Ok;
        }
    }

    // =====================================================================
    // PvP (seção 27 do prompt)
    // =====================================================================
    public enum PvpCheck { Allowed, SafeZone, VictimProtected, Ally, Dead, Self }

    public static class PvpConfig
    {
        public const float ProtectionSeconds = PvpRules.ProtectionSecondsAfterDefeat;   // 15 min
        public const float SameVictimCooldown = 600f;   // mesma vítima não dá ouro de novo por 10 min (anti-farm com conta secundária)
        public static long WinnerGold(int victimLevel) { return 20L + 4L * Math.Max(1, victimLevel); }   // ouro criado pelo sistema: nada sai da vítima
    }

    /// <summary>Estado de PvP de um jogador (proteção e últimas vítimas). Tempo em segundos do servidor.</summary>
    public sealed class PvpState
    {
        public double ProtectedUntil;
        readonly Dictionary<string, double> _lastRewardFor = new Dictionary<string, double>();

        public bool IsProtected(double now) { return now < ProtectedUntil; }

        public static PvpCheck CanAttack(string attacker, string victim, PvpState a, PvpState v, double now,
                                         RegionDefinition region, bool inDungeon, bool dungeonPvp, bool allies, bool victimDead)
        {
            if (attacker == victim) return PvpCheck.Self;
            if (victimDead) return PvpCheck.Dead;
            if (!PvpRules.Allowed(region, inDungeon, dungeonPvp)) return PvpCheck.SafeZone;
            if (allies) return PvpCheck.Ally;   // grupo = aliado (também nos eventos)
            if (v.IsProtected(now)) return PvpCheck.VictimProtected;
            return PvpCheck.Allowed;
        }

        /// <summary>Atacar outro jogador cancela a própria proteção.</summary>
        public void OnAttacked(double now) { if (ProtectedUntil > now) ProtectedUntil = now; }

        /// <summary>Vítima ganha 15 min de proteção; o vencedor ganha ouro do sistema (0 se repetiu a vítima há pouco).</summary>
        public static long OnKill(string winner, string victim, PvpState w, PvpState v, int victimLevel, double now)
        {
            v.ProtectedUntil = now + PvpConfig.ProtectionSeconds;
            double last;
            if (w._lastRewardFor.TryGetValue(victim, out last) && now - last < PvpConfig.SameVictimCooldown) return 0;
            w._lastRewardFor[victim] = now;
            return PvpConfig.WinnerGold(victimLevel);
        }
    }

    // =====================================================================
    // MERCADO (taxa em ouro para anunciar, item fica guardado, sem duplicação)
    // =====================================================================
    public enum MarketResult { Ok, NoItem, Bound, BadPrice, BadQuantity, NoGoldForFee, TooManyListings, NotFound, OwnListing, NoGold, InventoryFull, NotOwner }

    public sealed class Listing
    {
        public int Id;
        public string Seller, SellerName, ItemId;
        public int Quantity, Upgrade;
        public long Price;
        public double CreatedAt;
    }

    public sealed class MarketService
    {
        public const int MaxListingsPerSeller = 20;
        public const long MaxPrice = 1000000000L;
        public const int FeeBasisPoints = 200;   // 2% do preço, mínimo 1 ouro, não devolvida
        public readonly List<Listing> Listings = new List<Listing>();
        readonly Dictionary<string, long> _payouts = new Dictionary<string, long>();   // vendas feitas com o vendedor offline
        public int NextId = 1;
        public int Version;

        public static long Fee(long price) { return Math.Max(1L, price * FeeBasisPoints / 10000L); }

        public MarketResult List(string seller, string sellerName, PlayerState s, int slot, int qty, long price, ItemCatalog items, double now, out Listing listing)
        {
            listing = null;
            ItemStack st = slot >= 0 && slot < s.Inventory.Capacity ? s.Inventory.Get(slot) : null;
            if (st == null) return MarketResult.NoItem;
            if (!items.Get(st.ItemId).Tradeable) return MarketResult.Bound;
            if (qty < 1 || qty > st.Quantity) return MarketResult.BadQuantity;
            if (price < 1 || price > MaxPrice) return MarketResult.BadPrice;
            int mine = 0; foreach (Listing l in Listings) if (l.Seller == seller) mine++;
            if (mine >= MaxListingsPerSeller) return MarketResult.TooManyListings;
            long fee = Fee(price);
            if (s.Profile.Wallet.Gold < fee) return MarketResult.NoGoldForFee;
            s.Profile.Wallet.Gold -= fee;
            listing = new Listing { Id = NextId++, Seller = seller, SellerName = sellerName, ItemId = st.ItemId, Quantity = qty, Upgrade = st.Upgrade, Price = price, CreatedAt = now };
            s.Inventory.Discard(slot, qty);   // sai do inventário e fica guardado no anúncio
            Listings.Add(listing); Version++;
            return MarketResult.Ok;
        }

        public MarketResult Buy(string buyer, PlayerState b, int listingId, ItemCatalog items, out Listing sold)
        {
            sold = Listings.Find(l => l.Id == listingId);
            if (sold == null) return MarketResult.NotFound;
            if (sold.Seller == buyer) return MarketResult.OwnListing;
            if (b.Profile.Wallet.Gold < sold.Price) return MarketResult.NoGold;
            if (!b.Inventory.CanFit(sold.ItemId, sold.Quantity, items)) return MarketResult.InventoryFull;
            b.Profile.Wallet.Gold -= sold.Price;
            b.Inventory.Add(sold.ItemId, sold.Quantity, sold.Upgrade);
            Listings.Remove(sold); Version++;
            long cur; _payouts.TryGetValue(sold.Seller, out cur);
            _payouts[sold.Seller] = cur + sold.Price;
            return MarketResult.Ok;
        }

        public MarketResult Cancel(string seller, PlayerState s, int listingId, ItemCatalog items)
        {
            Listing l = Listings.Find(x => x.Id == listingId);
            if (l == null) return MarketResult.NotFound;
            if (l.Seller != seller) return MarketResult.NotOwner;
            if (!s.Inventory.CanFit(l.ItemId, l.Quantity, items)) return MarketResult.InventoryFull;
            s.Inventory.Add(l.ItemId, l.Quantity, l.Upgrade);
            Listings.Remove(l); Version++;
            return MarketResult.Ok;
        }

        /// <summary>Entrega o ouro das vendas ao vendedor (quando ele está online).</summary>
        public long CollectPayout(string seller, PlayerState s)
        {
            long v;
            if (!_payouts.TryGetValue(seller, out v) || v <= 0) return 0;
            _payouts.Remove(seller);
            s.Profile.Wallet.Gold += v;
            return v;
        }

        public IEnumerable<KeyValuePair<string, long>> Payouts { get { return _payouts; } }
        public void RestorePayout(string seller, long v) { if (v > 0) _payouts[seller] = v; }
    }

    // =====================================================================
    // EVENTO: Orc Gigante (seções 24 e 25)
    // =====================================================================
    public sealed class EventBossDefinition
    {
        public string Id = "event_giant_orc", Kind = "giant_orc";
        public int Level = 6;                    // força do primeiro Boss de masmorra (iniciantes participam)
        public int Furies = 2;                   // normal + 1ª e 2ª Fúria
        public float FuryHealthScale = 1.35f, FuryAttackScale = 1.15f;
        public float RespawnSeconds = 3600f;     // configurável 10 min a 1 h
        public int RewardRewardLevel = 300;      // ouro/XP equivalentes a um Boss nível 300 (acima dos Bosses comuns de Elficardia)
        public int GemCount = 2;
        public int RareChanceBp = 3000;          // 30%
        public float WorldX = 25f, WorldZ = 45f;  // Campos de Valtena (Core: x, z)

        public void SetRespawn(float seconds) { RespawnSeconds = Math.Max(600f, Math.Min(3600f, seconds)); }
        public long RewardXp { get { return KillRewards.BossXp(RewardRewardLevel); } }
        public long RewardGold { get { return KillRewards.BossGold(RewardRewardLevel); } }
    }

    public sealed class EventBossState
    {
        public readonly EventBossDefinition Def;
        public readonly Combatant Body;
        public int FuriesUsed;
        public bool Alive = true;
        public float RespawnIn;
        readonly HashSet<string> _participants = new HashSet<string>();
        public int ParticipantCount { get { return _participants.Count; } }

        public EventBossState(EventBossDefinition def, CombatConfig cfg)
        {
            Def = def;
            EnemyStats s = BossScaling.For(def.Level);
            Body = new Combatant(s.Health * 3f, 100f, 0f, s.Attack, s.Defense, cfg);   // 3x o tamanho, vida para muita gente bater
        }

        /// <summary>Dano de um jogador. Devolve true quando o Boss morreu de vez (depois das 2 Fúrias).</summary>
        public bool Hit(string player, float raw, out HitResult r)
        {
            r = Body.ReceiveHit(raw);
            if (r.DamageTaken > 0) _participants.Add(player);   // só quem causa dano recebe recompensa
            if (!Body.IsDead) return false;
            if (FuriesUsed < Def.Furies)
            {
                FuriesUsed++;
                Body.Rebase(Body.MaxHealth * Def.FuryHealthScale, Body.MaxStamina, 0f, Body.Attack * Def.FuryAttackScale, Body.Defense, false);
                Body.ResetToBase();   // vida cheia de novo
                r.Outcome = HitOutcome.FuryTriggered;
                return false;
            }
            Alive = false;
            RespawnIn = Def.RespawnSeconds;
            return true;
        }

        public IEnumerable<string> Participants { get { return _participants; } }

        /// <summary>Recompensa igual para todos que causaram dano, independente de quanto.</summary>
        public RewardReport Reward(PlayerState p, IRandomSource rng)
        {
            RewardReport rep = p.GrantXpAndGold(Def.RewardXp, Def.RewardGold);
            int got = p.Inventory.Add(p.Race.GemItemId, Def.GemCount);
            if (got > 0) rep.Received.Add(new ItemDrop(p.Race.GemItemId, got));
            if (got < Def.GemCount) rep.Lost.Add(new ItemDrop(p.Race.GemItemId, Def.GemCount - got));
            if (rng.NextInt(10000) < Def.RareChanceBp)
            {
                string[] rares = { ItemIds.MoonKatana, ItemIds.KnightArmor, ItemIds.MageCloak, "wpn_rune_staff" };
                string id = rares[rng.NextInt(rares.Length)];
                if (p.Inventory.Add(id, 1) == 1) rep.Received.Add(new ItemDrop(id, 1)); else rep.Lost.Add(new ItemDrop(id, 1));
            }
            return rep;
        }

        public void Respawn(CombatConfig cfg)
        {
            EnemyStats s = BossScaling.For(Def.Level);
            Body.Rebase(s.Health * 3f, 100f, 0f, s.Attack, s.Defense, true);
            Body.ResetToBase();
            FuriesUsed = 0; Alive = true; _participants.Clear();
        }
    }
}
