using System;
using System.Collections.Generic;

namespace Nexoria.Core
{
    /// <summary>
    /// Fase 7 — sincronização do progresso offline com a conta online.
    /// O jogo offline roda no aparelho, então NADA dele é confiável. Regra: "gastos sempre aceitos, ganhos limitados".
    /// Compara o save offline com a base baixada do servidor (assinada) e aplica só a DIFERENÇA, limitada pelo tempo jogado,
    /// sobre o personagem ATUAL do servidor (que pode ter mudado online nesse meio tempo).
    /// </summary>
    public sealed class OfflineSyncLimits
    {
        public float MaxHours = 12f;                 // por sincronização
        public float BossKillsPerHour = 6f;          // teto de XP/ouro = 6 Bosses do seu nível por hora
        public int RubiesPerHour = 5;
        public int GemsPerHour = 40;
        public int MaterialsPerHour = 200;
        public int PotionsPerHour = 20;
        public int CommonGearPerHour = 10;           // Comum/Incomum
        public int RareGearPerHour = 2;              // Rara/Épica
        public int MissionsPerHour = 6;
        // Lendária e Mítica: nunca vêm do offline (só o servidor dá). A loja de teste do offline também não passa por aqui.
    }

    public sealed class SyncReport
    {
        public long XpAccepted, XpClipped, GoldAccepted, GoldClipped;
        public int RubiesAccepted, StagesAccepted, LevelsGained;
        public readonly List<string> Notes = new List<string>();      // chaves de texto + argumentos, para a interface
        public readonly List<ItemDrop> ItemsAccepted = new List<ItemDrop>(), ItemsRejected = new List<ItemDrop>(), ItemsSpent = new List<ItemDrop>();
        public bool AttributesAccepted, RaceIgnored;
        public readonly List<string> StylesAccepted = new List<string>(), StylesRejected = new List<string>();
    }

    public static class OfflineSync
    {
        /// <summary>XP total acumulado até (nível, xp) — para medir quanto se ganhou offline.</summary>
        public static long TotalXp(int level, long xp)
        {
            long t = 0;
            for (int l = 1; l < level; l++) t += XpCurve.ToNext(l);
            return t + xp;
        }

        static Dictionary<string, int> Counts(PlayerState p)
        {
            Dictionary<string, int> c = new Dictionary<string, int>();
            Action<ItemStack> add = s => { if (s == null) return; int v; c.TryGetValue(s.ItemId, out v); c[s.ItemId] = v + s.Quantity; };
            for (int i = 0; i < p.Inventory.Capacity; i++) add(p.Inventory.Get(i));
            for (int i = 0; i < p.Chest.Capacity; i++) add(p.Chest.Get(i));
            for (int i = 0; i < Equipment.SlotCount; i++) add(p.Equipment.Get((EquipSlot)i));
            return c;
        }

        static int CapFor(ItemDefinition d, OfflineSyncLimits L, float h)
        {
            switch (d.Kind)
            {
                case ItemKind.RaceGem: return (int)(L.GemsPerHour * h);
                case ItemKind.Material: return (int)(L.MaterialsPerHour * h);
                case ItemKind.Potion: return (int)(L.PotionsPerHour * h);
            }
            if (d.Rarity >= ItemRarity.Legendary) return 0;
            if (d.Rarity >= ItemRarity.Rare) return (int)(L.RareGearPerHour * h);
            return (int)(L.CommonGearPerHour * h);
        }

        /// <summary>
        /// current: personagem do servidor agora. baseline: o que foi baixado para jogar offline. offline: o que voltou do aparelho.
        /// playedSeconds: já limitado pelo servidor (mínimo entre o informado e o tempo real desde a baixa).
        /// Altera 'current' e devolve o relatório.
        /// </summary>
        public static SyncReport Merge(PlayerState current, PlayerState baseline, PlayerState offline, double playedSeconds, ItemCatalog items, OfflineSyncLimits L = null)
        {
            L = L ?? new OfflineSyncLimits();
            SyncReport rep = new SyncReport();
            float h = (float)Math.Max(0, Math.Min(L.MaxHours, playedSeconds / 3600.0));
            int lvl = Math.Max(current.Profile.Level, baseline.Profile.Level);

            // 1) Itens: gastos (negativos) sempre aceitos; ganhos limitados por categoria e por hora.
            Dictionary<string, int> b = Counts(baseline), o = Counts(offline);
            // joias gastas em evolução offline contam como "ganhas e gastas": somam ao ganho para refazer a evolução aqui
            if (offline.Profile.Race == baseline.Profile.Race)
                for (int st = baseline.Profile.Evolution.Stage + 1; st <= offline.Profile.Evolution.Stage; st++)
                {
                    int v; o.TryGetValue(offline.Race.GemItemId, out v);
                    o[offline.Race.GemItemId] = v + RacialEvolution.CostForStage(st);
                }
            HashSet<string> ids = new HashSet<string>(b.Keys); ids.UnionWith(o.Keys);
            Dictionary<string, int> used = new Dictionary<string, int>();
            foreach (string id in ids)
            {
                if (!items.Has(id)) continue;
                int bv, ov; b.TryGetValue(id, out bv); o.TryGetValue(id, out ov);
                int delta = ov - bv;
                if (delta < 0)
                {
                    int removed = 0;
                    for (int i = 0; i < current.Inventory.Capacity && removed < -delta; i++)
                    {
                        ItemStack s = current.Inventory.Get(i);
                        if (s == null || s.ItemId != id) continue;
                        int take = Math.Min(s.Quantity, -delta - removed);
                        current.Inventory.Discard(i, take); removed += take;
                    }
                    if (removed > 0) rep.ItemsSpent.Add(new ItemDrop(id, removed));
                    continue;
                }
                if (delta == 0) continue;
                ItemDefinition d = items.Get(id);
                if (!d.Tradeable && d.Kind != ItemKind.RaceGem) { rep.ItemsRejected.Add(new ItemDrop(id, delta)); continue; }   // itens de evento vinculados: só online
                string bucket = d.Kind == ItemKind.RaceGem || d.Kind == ItemKind.Material || d.Kind == ItemKind.Potion ? d.Kind.ToString() : d.Rarity >= ItemRarity.Rare ? "rare" : "common";
                int u; used.TryGetValue(bucket, out u);
                int allow = Math.Max(0, Math.Min(delta, CapFor(d, L, h) - u));
                if (allow > 0)
                {
                    int got = current.Inventory.Add(id, allow);
                    used[bucket] = u + got;
                    if (got > 0) rep.ItemsAccepted.Add(new ItemDrop(id, got));
                    if (got < delta) rep.ItemsRejected.Add(new ItemDrop(id, delta - got));
                }
                else rep.ItemsRejected.Add(new ItemDrop(id, delta));
            }

            // 2) XP e ouro: diferença limitada a "6 Bosses do seu nível por hora".
            long xpDelta = Math.Max(0, TotalXp(offline.Profile.Level, offline.Profile.Xp) - TotalXp(baseline.Profile.Level, baseline.Profile.Xp));
            long goldDelta = offline.Profile.Wallet.Gold - baseline.Profile.Wallet.Gold;
            // estilos comprados de mestre offline: o ouro pago volta ao cálculo e é cobrado de novo aqui (passo 7)
            List<FightingStyle> bought = new List<FightingStyle>();
            foreach (string id in offline.LearnedStyles)
            {
                FightingStyle fs = FightingStyles.Get(id);
                if (fs == null || current.KnowsStyle(id) || baseline.KnowsStyle(id) || fs.Learn != LearnMethod.Master) continue;
                bought.Add(fs); goldDelta += fs.Gold;
            }
            long xpCap = (long)(KillRewards.BossXp(lvl + 5) * L.BossKillsPerHour * h);
            long goldCap = (long)(KillRewards.BossGold(lvl + 5) * L.BossKillsPerHour * h);
            rep.XpAccepted = Math.Min(xpDelta, xpCap); rep.XpClipped = xpDelta - rep.XpAccepted;
            if (goldDelta < 0) { rep.GoldAccepted = goldDelta; current.Profile.Wallet.Gold = Math.Max(0, current.Profile.Wallet.Gold + goldDelta); }
            else { rep.GoldAccepted = Math.Min(goldDelta, goldCap); rep.GoldClipped = goldDelta - rep.GoldAccepted; }
            int before = current.Profile.Level;
            current.GrantXpAndGold(rep.XpAccepted, Math.Max(0, rep.GoldAccepted));
            rep.LevelsGained = current.Profile.Level - before;

            // 3) Rubis: gastos aceitos, ganhos até 5/h.
            int rubyDelta = offline.Profile.Wallet.Rubies - baseline.Profile.Wallet.Rubies;
            rep.RubiesAccepted = rubyDelta < 0 ? rubyDelta : Math.Min(rubyDelta, (int)(L.RubiesPerHour * h));
            current.Profile.Wallet.Rubies = Math.Max(0, current.Profile.Wallet.Rubies + rep.RubiesAccepted);

            // 4) Evolução racial: refeita aqui com as regras reais (gasta joias do inventário do servidor).
            if (offline.Profile.Race == current.Profile.Race)
                while (current.Profile.Evolution.Stage < offline.Profile.Evolution.Stage && current.TryEvolve() == EvolveResult.Ok) rep.StagesAccepted++;
            if (offline.Profile.Race != baseline.Profile.Race) { rep.RaceIgnored = true; rep.Notes.Add("sync.race_ignored"); }   // troca de raça só online (rubis e sorteio no servidor)

            // 5) Atributos: aceita a distribuição offline se for válida e não tirar pontos (resetar custa rubis, só online).
            bool ok = true; int total = 0;
            for (int i = 0; i < AttributeSet.Count; i++)
            {
                int ov = offline.Profile.Attributes.Get((AttributeType)i), cv = current.Profile.Attributes.Get((AttributeType)i);
                if (ov < cv) ok = false;
                total += ov;
            }
            if (ok && total <= current.Profile.TotalAttributePoints)
                for (int i = 0; i < AttributeSet.Count; i++)
                {
                    int add = offline.Profile.Attributes.Get((AttributeType)i) - current.Profile.Attributes.Get((AttributeType)i);
                    if (add > 0) current.TryAllocate((AttributeType)i, add);
                }
            rep.AttributesAccepted = ok;

            // 6) Missões concluídas e mapa descoberto.
            int missionBudget = (int)(L.MissionsPerHour * h);
            foreach (KeyValuePair<string, int> kv in offline.Missions.CompletedCounts)
            {
                int add = Math.Max(0, kv.Value - baseline.Missions.TimesCompleted(kv.Key));
                add = Math.Min(add, missionBudget); missionBudget -= add;
                if (add > 0) current.Missions.RestoreCompleted(kv.Key, current.Missions.TimesCompleted(kv.Key) + add);
            }
            foreach (string id in offline.Exploration.DiscoveredIds) current.Exploration.RestoreDiscovered(id);
            current.Female = offline.Female;

            // 7) Estilos de luta: mestre = refaz a compra com as regras reais; pergaminho = só se o pergaminho
            //    sincronizado (que estava na base) foi gasto. Pergaminho achado e usado offline não conta.
            foreach (FightingStyle fs in bought)
            {
                if (current.Profile.Level >= fs.MinLevel && current.Profile.Wallet.Gold >= fs.Gold)
                { current.Profile.Wallet.Gold -= fs.Gold; current.AddStyleRaw(fs.Id); rep.StylesAccepted.Add(fs.Id); }
                else rep.StylesRejected.Add(fs.Id);
            }
            foreach (string id in offline.LearnedStyles)
            {
                FightingStyle fs = FightingStyles.Get(id);
                if (fs == null || fs.Learn != LearnMethod.Scroll || current.KnowsStyle(id) || baseline.KnowsStyle(id)) continue;
                int bs, os; b.TryGetValue(fs.ScrollId, out bs); o.TryGetValue(fs.ScrollId, out os);
                if (bs > os) { current.AddStyleRaw(id); rep.StylesAccepted.Add(id); } else rep.StylesRejected.Add(id);
            }
            if (current.KnowsStyle(offline.Style)) current.SetStyle(offline.Style);
            return rep;
        }
    }
}
