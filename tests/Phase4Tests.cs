using System;
using System.Collections.Generic;
using System.IO;
using Nexoria.Core;

/// <summary>Testes da Fase 4: mundo contínuo, regiões, vilas, masmorras, PvP por zona, inimigos demoníacos e Elficardia.</summary>
public static class Phase4Tests
{
    static Action<bool, string> check;

    public static void Run(Action<bool, string> c, string ptBrPath)
    {
        check = c;
        WorldMap w = WorldMap.CreateDefault();

        List<string> problems = w.Validate();
        check(problems.Count == 0, "mapa válido" + (problems.Count > 0 ? ": " + problems[0] : ""));

        Kingdoms(w);
        Exploration(w);
        Dungeons(w);
        Pvp(w);
        Demonic();
        Quests(w);
        Localization(w, ptBrPath);
    }

    static void Kingdoms(WorldMap w)
    {
        KingdomDefinition human = w.Kingdom(KingdomId.Human), elf = w.Kingdom(KingdomId.Elficardia);
        check(human.MinLevel == 1 && human.MaxLevel == 250 && elf.MinLevel == 250 && elf.MaxLevel == 500, "Reino Humano 1-250, Elficardia 250-500");
        check(w.RegionAt(w.SpawnX, w.SpawnZ).Kind == RegionKind.Village && w.KingdomAt(w.SpawnX, w.SpawnZ).Id == KingdomId.Human,
            "todos nascem numa vila do Reino Humano");

        // Caminhar em linha reta da vila humana até a vila élfica: sempre dentro do mundo, sem portal.
        RegionDefinition lunaris = w.Region("village_lunaris");
        int kingdomChanges = 0;
        bool alwaysInside = true;
        KingdomId last = KingdomId.Human;
        for (float z = 0f; z <= lunaris.Bounds.CenterZ; z += 0.5f)
        {
            KingdomDefinition k = w.KingdomAt(0f, z);
            if (k == null || w.RegionAt(0f, z) == null) { alwaysInside = false; break; }
            if (k.Id != last) { kingdomChanges++; last = k.Id; }
        }
        check(alwaysInside && kingdomChanges == 1 && last == KingdomId.Elficardia, "dá para ir a pé do Reino Humano a Elficardia (mundo contínuo)");
        check(w.KingdomAt(0f, 1000f) == null && w.RegionAt(0f, 1000f) == null, "fora do mapa não há região");
        check(w.RegionAt(0f, 0f).Id == "village_valtena" && w.RegionAt(0f, -30f).Id == "fields_valtena", "vila tem prioridade sobre a região aberta");
    }

    static void Exploration(WorldMap w)
    {
        ExplorationState e = new ExplorationState();
        List<DungeonDefinition> found = new List<DungeonDefinition>();
        RegionChange first = e.Update(w, 0f, 0f, found);
        check(first != null && first.Region.Id == "village_valtena" && first.KingdomChanged && first.FirstVisit, "ao nascer: mensagem da vila e do reino");
        check(e.Update(w, 1f, 1f, found) == null, "andar dentro da mesma região não repete a mensagem");

        RegionChange out1 = e.Update(w, 0f, -30f, found);
        check(out1 != null && out1.Region.Id == "fields_valtena" && !out1.KingdomChanged, "sair da vila mostra a nova região");
        RegionChange back = e.Update(w, 0f, 0f, found);
        check(back != null && !back.FirstVisit, "voltar à vila mostra a mensagem, mas não é primeira visita");

        check(!e.IsDiscovered("hidden_grotto"), "área secreta começa escondida");
        e.Update(w, 140f, -140f, found);
        check(e.IsDiscovered("hidden_grotto"), "entrar na área secreta a descobre");

        DungeonDefinition d = w.Dungeon("dng_valtena_crypt");
        ExplorationState e2 = new ExplorationState();
        List<DungeonDefinition> f2 = new List<DungeonDefinition>();
        e2.Update(w, d.EntranceX, d.EntranceZ + w.DungeonDiscoverRadius + 5f, f2);
        bool before = e2.IsDiscovered(d.Id);
        e2.Update(w, d.EntranceX, d.EntranceZ + w.DungeonDiscoverRadius - 5f, f2);
        check(!before && e2.IsDiscovered(d.Id) && f2.Contains(d), "masmorra aparece no mapa ao chegar perto da entrada");

        RegionChange elf = e.Update(w, 0f, 200f, found);
        check(elf != null && elf.KingdomChanged && elf.Kingdom.Id == KingdomId.Elficardia, "Elficardia: entrada livre desde o nível 1, com mensagem do reino");
    }

    static void Dungeons(WorldMap w)
    {
        foreach (RegionDefinition r in w.Regions)
            if (r.Kind == RegionKind.Village) check(w.DungeonsOf(r.Id).Count == 3, "3 masmorras na vila " + r.Id);
        bool ranksOk = true;
        foreach (DungeonDefinition d in w.Dungeons) ranksOk &= d.Rank >= DungeonRank.E && d.Rank <= DungeonRank.B;
        check(ranksOk && Enum.GetNames(typeof(DungeonRank)).Length == 4, "ranks iniciais E, D, C e B");

        check(!DungeonRun.CanEnter(0) && DungeonRun.CanEnter(1) && DungeonRun.CanEnter(8) && !DungeonRun.CanEnter(9), "grupo de 1 a 8 jogadores");
        bool threw = false;
        try { new DungeonRun(w.Dungeons[0], 9, DungeonLootMode.Shared, false); } catch (ArgumentOutOfRangeException) { threw = true; }
        check(threw, "não entra com 9 jogadores");

        DungeonDefinition def = w.Dungeon("dng_valtena_catacombs");   // áreas 10 e 12
        DungeonRun run = new DungeonRun(def, 1, DungeonLootMode.Shared, false);
        check(run.AreaIndex == 0 && run.RemainingInArea == 10 && run.BossAlive && !run.OnBossKilled(), "Boss só depois de limpar as áreas");
        for (int i = 0; i < 5; i++) run.OnEnemyKilled();
        run.Tick(100f);
        check(run.RemainingInArea == 5, "inimigos da masmorra não reaparecem sozinhos");
        bool cleared = false;
        for (int i = 0; i < 5; i++) cleared = run.OnEnemyKilled();
        check(cleared && run.AreaIndex == 1 && run.RemainingInArea == 12, "limpar a área abre a próxima");
        for (int i = 0; i < 12; i++) run.OnEnemyKilled();
        check(run.AllAreasCleared && run.OnBossKilled() && !run.BossAlive && run.BossRespawnIn == 180f, "Boss derrotado: volta em 3 minutos");
        check(!run.Tick(179f) && run.Tick(2f), "aos 3 minutos o Boss reaparece");
        check(run.AreaIndex == 0 && run.RemainingInArea == 10 && run.BossAlive && run.ResetCount == 1,
            "quando o Boss volta, todos vão ao início e os inimigos reaparecem");
    }

    static void Pvp(WorldMap w)
    {
        check(!PvpRules.Allowed(w.Region("village_valtena"), false, true), "sem PvP dentro da vila");
        check(PvpRules.Allowed(w.Region("fields_valtena"), false, false), "PvP livre na área de monstros");
        check(!PvpRules.Allowed(null, true, false) && PvpRules.Allowed(null, true, true), "PvP opcional na masmorra");
        check(PvpRules.ProtectionSecondsAfterDefeat == 900f, "proteção de 15 minutos após derrota em PvP (regra pronta para a Fase 5)");
    }

    static void Demonic()
    {
        SeededRandomSource rng = new SeededRandomSource(42);
        int n = 200000, demons = 0;
        for (int i = 0; i < n; i++) if (DemonicRules.RollDemonic(rng)) demons++;
        check(Math.Abs(demons / (double)n - 0.10) < 0.005, "cerca de 1 em 10 inimigos nasce demoníaco (" + (demons / (double)n).ToString("P1") + ")");

        EnemyStats s = EnemyScaling.For(10);
        EnemyStats d = DemonicRules.Apply(s);
        check(d.Health > s.Health && d.Attack > s.Attack && d.Defense > s.Defense, "demoníaco: mais vida, força e resistência");
        check(DemonicRules.BehaviorToward(RaceId.Demon) == DemonicBehavior.Ignore, "demoníacos não atacam Demônios");
        check(DemonicRules.BehaviorToward(RaceId.Angel) == DemonicBehavior.Flee, "demoníacos fogem de Anjos");
        check(DemonicRules.BehaviorToward(RaceId.Human) == DemonicBehavior.Attack && DemonicRules.BehaviorToward(RaceId.Vampire) == DemonicBehavior.Attack,
            "demoníacos atacam as outras raças");

        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        LootConfig cfg = new LootConfig();
        int rubies = 0, normalRubies = 0, m = 100000;
        for (int i = 0; i < m; i++)
        {
            rubies += LootRules.ForEnemy(10, true, RaceId.Human, rng, items, races, cfg).Rubies;
            normalRubies += LootRules.ForEnemy(10, false, RaceId.Human, rng, items, races, cfg).Rubies;
        }
        check(normalRubies == 0 && Math.Abs(rubies / (double)m - 0.20) < 0.01, "só demoníacos dropam rubis (" + (rubies / (double)m).ToString("P1") + ")");
        check(DemonicRules.BossRubies(8) == 1 && DemonicRules.BossRubies(360) == 4 && DemonicRules.BossRubies(500) == 5, "Boss demoníaco: 1 a 5 rubis conforme a força");
        check(LootRules.ForBoss(360, true, RaceId.Human, rng, items, races, cfg).Rubies == 1 + 4, "Boss demoníaco soma os rubis ao do baú");
    }

    static void Quests(WorldMap w)
    {
        List<int> levels = new List<int>();
        foreach (ProgressionQuestDefinition q in w.ProgressionQuests) if (q.Kingdom == KingdomId.Elficardia) levels.Add(q.RequiredLevel);
        check(levels.Count == 3 && levels.Contains(250) && levels.Contains(350) && levels.Contains(425), "Elficardia: missões principais nos níveis 250, 350 e 425");
        check(!w.ProgressionQuests[0].CanStart(249) && w.ProgressionQuests[0].CanStart(250), "missão de progressão exige o nível");
    }

    static void Localization(WorldMap w, string path)
    {
        if (!File.Exists(path)) { check(false, "pt-BR existe"); return; }
        LocalizationTable t = LocalizationTable.Parse("pt-BR", File.ReadAllText(path), null);
        List<string> req = new List<string>();
        foreach (KingdomDefinition k in w.Kingdoms) req.Add("kingdom." + k.Id + ".name");
        foreach (RegionDefinition r in w.Regions) req.Add("region." + r.Id + ".name");
        foreach (DungeonDefinition d in w.Dungeons)
        {
            req.Add("dungeon." + d.Id + ".name");
            req.Add("boss." + d.Id);
            req.Add("enemy." + d.EnemyKind);
            req.Add("enemy." + d.EnemyKind + ".plural");
        }
        foreach (SpawnGroup s in w.Spawns) { req.Add("enemy." + s.EnemyKind); req.Add("enemy." + s.EnemyKind + ".plural"); }
        foreach (FieldBossDefinition b in w.FieldBosses) req.Add(b.Id);
        foreach (ProgressionQuestDefinition q in w.ProgressionQuests) req.Add(q.Id + ".name");
        foreach (string n in Enum.GetNames(typeof(DungeonRank))) req.Add("rank." + n);
        List<string> missing = new List<string>();
        foreach (string k in req) if (!t.Has(k) && !missing.Contains(k)) missing.Add(k);
        check(missing.Count == 0, "pt-BR cobre reinos, regiões, masmorras, inimigos e missões de Elficardia"
              + (missing.Count > 0 ? " (faltam " + missing.Count + ", ex.: " + missing[0] + ")" : ""));
    }
}
