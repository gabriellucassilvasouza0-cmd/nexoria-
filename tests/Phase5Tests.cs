using System;
using System.Collections.Generic;
using Nexoria.Core;

/// <summary>Testes da Fase 5 (parte do Core): JSON e save do personagem (usados pelo servidor).</summary>
public static class Phase5Tests
{
    static Action<bool, string> check;

    public static void Run(Action<bool, string> c)
    {
        check = c;
        JsonBasics();
        JsonHostile();
        SaveRoundTrip();
        SaveTampered();
        Parties();
        Pvp();
        Market();
        EventBoss();
        OfflineSyncTests();
        Phase6();
        StylesAndSupremes();
        Graphics();
    }

    // ---------------- Fase 8: níveis gráficos ----------------
    static void Graphics()
    {
        GraphicsPreset lo = GraphicsPresets.Get(GraphicsTier.Low), md = GraphicsPresets.Get(GraphicsTier.Medium), hi = GraphicsPresets.Get(GraphicsTier.High);
        check(lo.DrawDistance < md.DrawDistance && md.DrawDistance < hi.DrawDistance, "gráfico: distância de desenho cresce Baixo < Médio < Alto");
        check(!lo.Shadows && md.Shadows && hi.ShadowDistance > md.ShadowDistance, "gráfico: Baixo sem sombra; Alto com sombra mais longe");
        check(lo.TargetFps == 30 && hi.TargetFps == 60, "gráfico: Baixo trava em 30 fps (bateria), Alto 60");
        check(GraphicsPresets.Default(true) == GraphicsTier.Low && GraphicsPresets.Default(false) == GraphicsTier.Medium, "gráfico: celular começa no Baixo, PC no Médio");
        check(GraphicsPresets.Parse("2", true) == GraphicsTier.High && GraphicsPresets.Parse("9", false) == GraphicsTier.Medium && GraphicsPresets.Parse("x", true) == GraphicsTier.Low, "gráfico: valor salvo inválido cai no padrão");
        check(GraphicsPresets.Next(GraphicsTier.High) == GraphicsTier.Low, "gráfico: ciclo Alto → Baixo");
    }

    // ---------------- Fase 6B: estilos de luta, supremes de arma/estilo e voo ----------------
    static void StylesAndSupremes()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        foreach (string id in new[] { "boxe", "karate", "taekwondo", "muay_thai", "kung_fu", "demonic", "angelic" })
            check(FightingStyles.Get(id) != null, "estilo do prompt existe: " + id);
        check(FightingStyles.All.Count >= 8, "há estilo original além dos do prompt (Punho Rúnico)");
        HashSet<string> sups = new HashSet<string>();
        foreach (FightingStyle fs in FightingStyles.All) sups.Add(fs.Supreme.Id);
        foreach (KeyValuePair<WeaponType, SupremeDef> kv in WeaponSupremes.AllTypes) sups.Add(kv.Value.Id);
        check(sups.Count == FightingStyles.All.Count + 10, "cada estilo e cada tipo de arma tem suprema própria (" + sups.Count + " diferentes)");
        FightingStyle dem = FightingStyles.Get("demonic"), ang = FightingStyles.Get("angelic"), box = FightingStyles.Get("boxe");
        check(dem.Profile.DamageScale > box.Profile.DamageScale && dem.Profile.CooldownScale > box.Profile.CooldownScale, "Demoníaco: mais dano por golpe e mais lento");
        check(ang.Profile.DamageScale < box.Profile.DamageScale && ang.Profile.CooldownScale < box.Profile.CooldownScale, "Angelical: menos dano por golpe e mais rápido");

        PlayerState p = PlayerState.CreateNew(races, items, new SeededRandomSource(77));
        p.Unequip(EquipSlot.Weapon);   // personagem novo começa com arma: tira para lutar com o estilo
        check(p.Style == "boxe" && p.KnowsStyle("boxe") && p.CurrentWeaponProfile == box.Profile, "começa com Boxe; sem arma o estilo decide o golpe");
        check(p.LearnFromMaster("karate") == StyleResult.LevelTooLow, "mestre exige nível");
        p.GrantXpAndGold(OfflineSync.TotalXp(20, 0), 100);
        check(p.LearnFromMaster("karate") == StyleResult.NotEnoughGold, "mestre cobra ouro");
        p.GrantXpAndGold(0, 1000);
        long g0 = p.Profile.Wallet.Gold;
        check(p.LearnFromMaster("karate") == StyleResult.Ok && p.Profile.Wallet.Gold == g0 - 800, "aprende Karatê pagando 800 de ouro");
        check(p.LearnFromMaster("demonic") == StyleResult.NeedScroll, "Demoníaco não se compra: só pergaminho de Boss");
        check(p.SetStyle("angelic") == StyleResult.NotLearned && p.SetStyle("karate") == StyleResult.Ok, "só troca para estilo aprendido");
        p.Inventory.Add(FightingStyles.ScrollDemonic, 1);
        int si = -1; for (int i = 0; i < p.Inventory.Capacity; i++) { ItemStack st = p.Inventory.Get(i); if (st != null && st.ItemId == FightingStyles.ScrollDemonic) si = i; }
        check(p.UseItem(si) == UseItemResult.StyleLearned && p.KnowsStyle("demonic") && p.Inventory.CountOf(FightingStyles.ScrollDemonic) == 0, "usar pergaminho ensina o estilo e o consome");
        PlayerState back = Clone(p, races, items);
        check(back.Style == "karate" && back.KnowsStyle("demonic") && back.LearnedStyles.Count == 3, "save guarda estilo ativo e aprendidos");
        Dictionary<string, object> raw = SaveCodec.Capture(p);
        raw["stys"] = new List<object> { "hack_style", "boxe" }; raw["sty"] = "hack_style";
        PlayerState bad = SaveCodec.Restore(Json.Parse(Json.Serialize(raw)), races, items, new SeededRandomSource(1));
        check(bad.Style == "boxe" && !bad.KnowsStyle("hack_style"), "save com estilo inventado é limpo");

        // supremes de arma/estilo
        Combatant body = new Combatant(100, 100, 200, 10, 5, new CombatConfig());
        PowerState pw = new PowerState();
        SupremeDef def;
        check(pw.TryArmSupreme(p, body, out def) == PowerResult.Locked, "suprema de estilo bloqueada antes da evolução 5");
        p.Profile.Evolution.RestoreStageForTests(5);
        check(pw.TryArmSupreme(p, body, out def) == PowerResult.Ok && def.Id == "sty_karate_thunder", "sem arma: suprema do estilo ativo (Karatê)");
        check(pw.TryArmSupreme(p, body, out def) == PowerResult.Cooldown, "suprema de estilo tem recarga");
        p.Inventory.Add(ItemIds.IronHammer, 1);
        for (int i = 0; i < p.Inventory.Capacity; i++) { ItemStack st = p.Inventory.Get(i); if (st != null && st.ItemId == ItemIds.IronHammer) { p.UseItem(i); break; } }
        pw.ArmCooldown = 0;
        check(pw.TryArmSupreme(p, body, out def) == PowerResult.Ok && def.Id == "wsup_hammer_quake" && def.Stun > 0, "com martelo: suprema do martelo (atordoa)");
        // geometria
        SupremeDef cone = WeaponSupremes.For(WeaponType.Sword), line = WeaponSupremes.For(WeaponType.Katana), circ = WeaponSupremes.For(WeaponType.Staff);
        check(SupremeArea.Hits(cone, 0, 0, 0, 0, 3, 0.5f) && !SupremeArea.Hits(cone, 0, 0, 0, 0, -2, 0.5f), "cone acerta à frente, não atrás");
        check(SupremeArea.Hits(line, 0, 0, 0, 0.5f, 6.5f, 0.5f) && !SupremeArea.Hits(line, 0, 0, 0, 3f, 4f, 0.5f), "linha da katana: 7 m à frente, estreita");
        check(SupremeArea.Hits(circ, 0, 0, 0, 0, 6, 0.5f) && !SupremeArea.Hits(circ, 0, 0, 0, 0, 0, 0.5f), "explosão do cajado acontece 6 m à frente");
        // pergaminho no Boss
        int scrolls = 0;
        LootConfig lc = new LootConfig();
        SeededRandomSource rng = new SeededRandomSource(4242);
        for (int i = 0; i < 5000; i++) foreach (ItemDrop d in LootRules.ForBoss(10, false, RaceId.Human, rng, items, races, lc).Items) if (FightingStyles.ByScroll(d.ItemId) != null) scrolls++;
        check(scrolls > 50 && scrolls < 160, "Boss dá pergaminho de estilo em ~2% (" + scrolls + " em 5000)");

        // voo do Dragão
        PlayerState dr = PlayerState.CreateNew(races, items, new SeededRandomSource(3));
        dr.Profile.Race = RaceId.Dragon;
        Combatant db = new Combatant(100, 100, 200, 10, 5, new CombatConfig());
        PowerState dp = new PowerState();
        check(dp.ToggleFlight(dr, db) == PowerResult.Locked, "voo só com a super evolução ativa");
        dr.Profile.Evolution.RestoreStageForTests(10);
        check(dp.TryForm(dr, db) == PowerResult.Ok && dp.ToggleFlight(dr, db) == PowerResult.Ok, "Dragão na forma: levanta voo");
        for (int i = 0; i < 20; i++) dp.TickFlight(db, 0.05f);
        check(dp.Airborne && db.Stamina < 100, "no ar (" + dp.Altitude + " m) e gastando stamina");
        for (int i = 0; i < 400 && dp.Flying; i++) dp.TickFlight(db, 0.05f);
        for (int i = 0; i < 40; i++) dp.TickFlight(db, 0.05f);
        check(!dp.Flying && dp.Altitude == 0, "stamina acabou: pousa sozinho");
        PlayerState hu = PlayerState.CreateNew(races, items, new SeededRandomSource(4)); hu.Profile.Race = RaceId.Human; hu.Profile.Evolution.RestoreStageForTests(10);
        PowerState hp = new PowerState(); Combatant hb = new Combatant(100, 100, 200, 10, 5, new CombatConfig());
        hp.TryForm(hu, hb);
        check(hp.ToggleFlight(hu, hb) == PowerResult.Locked, "outras raças não voam");

        // sync offline de estilos
        PlayerState srv = PlayerState.CreateNew(races, items, new SeededRandomSource(55));
        srv.GrantXpAndGold(OfflineSync.TotalXp(20, 0), 2000);
        srv.Inventory.Add(FightingStyles.ScrollAngelic, 1);
        PlayerState bl = Clone(srv, races, items), off = Clone(bl, races, items);
        off.LearnFromMaster("karate");
        for (int i = 0; i < off.Inventory.Capacity; i++) { ItemStack st = off.Inventory.Get(i); if (st != null && st.ItemId == FightingStyles.ScrollAngelic) { off.UseItem(i); break; } }
        off.Inventory.Add(FightingStyles.ScrollDemonic, 1);
        for (int i = 0; i < off.Inventory.Capacity; i++) { ItemStack st = off.Inventory.Get(i); if (st != null && st.ItemId == FightingStyles.ScrollDemonic) { off.UseItem(i); break; } }
        off.SetStyle("karate");
        PlayerState cur = Clone(srv, races, items);
        long gBefore = cur.Profile.Wallet.Gold;
        SyncReport sr = OfflineSync.Merge(cur, bl, off, 1800, items);
        check(cur.KnowsStyle("karate") && cur.Profile.Wallet.Gold == gBefore - 800 && cur.Style == "karate", "sync: estilo comprado offline entra e o ouro é cobrado de novo pelas regras reais");
        check(cur.KnowsStyle("angelic") && cur.Inventory.CountOf(FightingStyles.ScrollAngelic) == 0, "sync: pergaminho sincronizado e usado offline vale");
        check(!cur.KnowsStyle("demonic") && sr.StylesRejected.Contains("demonic"), "sync: pergaminho 'achado' offline não ensina online");
    }

    static void JsonBasics()
    {
        object o = Json.Parse("{\"a\":1,\"b\":-2.5,\"c\":\"x\\\"y\\u00e7\",\"d\":[true,false,null],\"e\":{}}");
        Dictionary<string, object> d = Json.Obj(o);
        check(d != null && Json.Long(d["a"]) == 1 && d["a"] is long, "json: inteiro vira long");
        check(Math.Abs(Json.Num(d["b"]) + 2.5) < 1e-9, "json: decimal");
        check(Json.Str(d["c"]) == "x\"yç", "json: escapes e \\u");
        List<object> l = Json.Arr(d["d"]);
        check(l.Count == 3 && (bool)l[0] && !(bool)l[1] && l[2] == null, "json: true/false/null");
        string again = Json.Serialize(o);
        check(Json.Serialize(Json.Parse(again)) == again, "json: ida e volta estável");
        check(Json.Serialize("a\nb<" + (char)0x2028) == "\"a\\nb<\\u2028\"", "json: escreve controles escapados");
        check(Json.Long(Json.Parse("9007199254740993")) == 9007199254740993L, "json: long grande sem perder precisão");
    }

    static void JsonHostile()
    {
        string[] bad = { "", "{", "{\"a\":}", "[1,]", "{\"a\" 1}", "\"abc", "tru", "[1] x", "{'a':1}", "\"\\x\"", "1e999" };
        int rejected = 0;
        foreach (string b in bad) { try { Json.Parse(b); } catch (FormatException) { rejected++; } }
        check(rejected == bad.Length, "json: rejeita " + rejected + "/" + bad.Length + " entradas malformadas");
        string deep = new string('[', 200) + new string(']', 200);
        bool threw = false;
        try { Json.Parse(deep); } catch (FormatException) { threw = true; }
        check(threw, "json: recusa aninhamento profundo (sem estourar a pilha)");
    }

    static PlayerState Scripted(SeededRandomSource rng, RaceCatalog races, ItemCatalog items)
    {
        PlayerState p = PlayerState.CreateNew(races, items, rng);
        p.GrantXpAndGold(XpCurve.ToNext(1) + XpCurve.ToNext(2) + 40, 12345);
        p.TryAllocate(AttributeType.Strength, 6);
        p.TryAllocate((AttributeType)3, 4);
        p.Profile.Wallet.Rubies = 77;
        p.Inventory.Add(ItemIds.IronOre, 30);
        p.Inventory.Add(p.Race.GemItemId, 12);
        p.TryEvolve();
        p.UpgradeEquipped(EquipSlot.Weapon);
        for (int i = 0; i < p.Inventory.Capacity; i++)
        {
            ItemStack s = p.Inventory.Get(i);
            if (s != null && items.Get(s.ItemId).Kind == ItemKind.Potion) { p.UseItem(i); break; }
        }
        p.Missions.RestoreCompletedForTests("mis_raiders", 3);
        return p;
    }

    static void SaveRoundTrip()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        SeededRandomSource rng = new SeededRandomSource(4242);
        PlayerState p = Scripted(rng, races, items);
        WorldMap map = WorldMap.CreateDefault();
        p.Exploration.Update(map, map.SpawnX, map.SpawnZ, new List<DungeonDefinition>());

        string json = Json.Serialize(SaveCodec.Capture(p));
        PlayerState q = SaveCodec.Restore(Json.Parse(json), races, items, new SeededRandomSource(1));
        check(Json.Serialize(SaveCodec.Capture(q)) == json, "save: ida e volta idêntica");
        DerivedStats a = p.ComputeStats(), b = q.ComputeStats();
        check(Math.Abs(a.MaxHealth - b.MaxHealth) < 1e-4 && Math.Abs(a.Attack - b.Attack) < 1e-4
              && Math.Abs(a.Defense - b.Defense) < 1e-4 && Math.Abs(a.MoveSpeedMultiplier - b.MoveSpeedMultiplier) < 1e-6, "save: atributos derivados iguais");
        check(q.Profile.Level == p.Profile.Level && q.Profile.Xp == p.Profile.Xp && q.Profile.Wallet.Gold == p.Profile.Wallet.Gold, "save: nível, XP e ouro");
        check(q.Profile.Evolution.Stage == 1 && q.Equipment.Get(EquipSlot.Weapon).Upgrade == p.Equipment.Get(EquipSlot.Weapon).Upgrade, "save: evolução e +N da arma");
        check(q.Missions.TimesCompleted("mis_raiders") == 3 && q.Exploration.DiscoveredCount == p.Exploration.DiscoveredCount, "save: missões concluídas e regiões descobertas");
        check(q.Buffs.RemainingOf(PotionEffect.Strength) > 0f || p.Buffs.RemainingOf(PotionEffect.Strength) == 0f, "save: poção ativa mantida");
    }

    static void SaveTampered()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        string t = "{\"v\":1,\"race\":\"Angel\",\"level\":999999,\"xp\":-5,\"attrs\":[9999,0,0,0,0,0,0],\"stage\":99,\"gold\":-10,\"rubies\":-1,"
                 + "\"inv\":[[0,\"item_que_nao_existe\",1,0],[1,\"" + ItemIds.IronOre + "\",999999,7],[1,\"" + ItemIds.IronOre + "\",5,0],[500,\"" + ItemIds.IronOre + "\",1,0]],"
                 + "\"eq\":[[\"arm_leather\",3],null,null],\"found\":[],\"done\":{},\"buffs\":[[0,50,99999]]}";
        PlayerState q = SaveCodec.Restore(Json.Parse(t), races, items, new SeededRandomSource(1));
        check(q.Profile.Level == GameRules.MaxLevel && q.Profile.Xp == 0, "save adulterado: nível limitado ao máximo");
        check(q.Profile.Attributes.Total == 0 || q.Profile.Attributes.Total <= q.Profile.TotalAttributePoints, "save adulterado: atributos impossíveis descartados");
        check(q.Profile.Evolution.Stage == RacialEvolution.MaxStage && q.Profile.Wallet.Gold == 0 && q.Profile.Wallet.Rubies == 0, "save adulterado: etapa e moedas limitadas");
        check(q.Inventory.Get(0) == null, "save adulterado: item desconhecido descartado");
        ItemStack ore = q.Inventory.Get(1);
        check(ore != null && ore.Quantity == items.Get(ItemIds.IronOre).MaxStack && ore.Upgrade == 0, "save adulterado: pilha limitada, sem +N em material, slot duplicado ignorado");
        check(q.Equipment.Get(EquipSlot.Weapon) == null, "save adulterado: armadura no slot de arma recusada");
        check(q.Buffs.MagnitudeOf(PotionEffect.Strength) <= 1f && q.Buffs.RemainingOf(PotionEffect.Strength) <= 3600f, "save adulterado: poção limitada");
        bool threw = false;
        try { SaveCodec.Restore(Json.Parse("{\"v\":1,\"race\":\"Rei\"}"), races, items, new SeededRandomSource(1)); } catch (FormatException) { threw = true; }
        check(threw, "save adulterado: raça inexistente recusada");
    }

    static void Parties()
    {
        PartyService ps = new PartyService();
        check(ps.Invite("a", "a") == PartyResult.SamePlayer, "grupo: não convida a si mesmo");
        check(ps.Invite("a", "b") == PartyResult.Ok && ps.Accept("b") == PartyResult.Ok && ps.SameParty("a", "b"), "grupo: convite aceito vira aliado");
        check(ps.Invite("b", "c") == PartyResult.NotLeader, "grupo: só o líder convida");
        for (int i = 0; i < 6; i++) { ps.Invite("a", "p" + i); ps.Accept("p" + i); }
        check(ps.Of("a").Members.Count == 8 && ps.Invite("a", "x") == PartyResult.Full, "grupo: máximo de 8");
        check(ps.Accept("x") == PartyResult.NoInvite, "grupo: sem convite não entra");
        ps.Leave("a");
        check(ps.Of("b").Leader == "b" && ps.Of("a") == null, "grupo: líder sai, o próximo assume");
        check(ps.Kick("b", "p0") == PartyResult.Ok && ps.Of("p0") == null, "grupo: líder expulsa");
        check(ps.Configure("p1", LootMode.Compete, true) == PartyResult.NotLeader && ps.Configure("b", LootMode.Compete, true) == PartyResult.Ok && ps.Of("b").DungeonPvp, "grupo: só o líder escolhe saque e PvP da masmorra");
        PartyService two = new PartyService(); two.Invite("x", "y"); two.Accept("y"); two.Leave("x");
        check(two.Of("y") == null, "grupo: com 1 pessoa o grupo acaba");
    }

    static void Pvp()
    {
        WorldMap w = WorldMap.CreateDefault();
        RegionDefinition village = w.RegionAt(w.SpawnX, w.SpawnZ), field = null;
        foreach (RegionDefinition r in w.Regions) if (r.Kind == RegionKind.Wild) { field = r; break; }
        PvpState a = new PvpState(), v = new PvpState();
        check(PvpState.CanAttack("a", "v", a, v, 0, village, false, false, false, false) == PvpCheck.SafeZone, "PvP: desligado na vila");
        check(PvpState.CanAttack("a", "v", a, v, 0, field, false, false, false, false) == PvpCheck.Allowed, "PvP: livre na área de monstros");
        check(PvpState.CanAttack("a", "v", a, v, 0, field, false, false, true, false) == PvpCheck.Ally, "PvP: não ataca aliado do grupo");
        check(PvpState.CanAttack("a", "v", a, v, 0, field, true, false, false, false) == PvpCheck.SafeZone && PvpState.CanAttack("a", "v", a, v, 0, field, true, true, false, false) == PvpCheck.Allowed, "PvP: masmorra só se o grupo ativar");
        long gold = PvpState.OnKill("a", "v", a, v, 10, 100);
        check(gold == PvpConfig.WinnerGold(10) && gold > 0, "PvP: vencedor ganha ouro do sistema (" + gold + ")");
        check(PvpState.CanAttack("a", "v", a, v, 100 + 899, field, false, false, false, false) == PvpCheck.VictimProtected
              && PvpState.CanAttack("a", "v", a, v, 100 + 901, field, false, false, false, false) == PvpCheck.Allowed, "PvP: 15 min de proteção depois de cair");
        check(PvpState.OnKill("a", "v", a, v, 10, 200) == 0, "PvP: mesma vítima em menos de 10 min não dá ouro (anti-farm)");
        v.ProtectedUntil = 5000; v.OnAttacked(1000);
        check(!v.IsProtected(1001), "PvP: atacar alguém cancela a própria proteção");
    }

    static void Market()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        PlayerState s = PlayerState.CreateNew(races, items, new SeededRandomSource(5)), b = PlayerState.CreateNew(races, items, new SeededRandomSource(6));
        s.Profile.Wallet.Gold = 100; b.Profile.Wallet.Gold = 1000;
        int slot = -1; for (int i = 0; i < s.Inventory.Capacity; i++) if (s.Inventory.Get(i) != null && s.Inventory.Get(i).ItemId == "arm_leather") slot = i;
        MarketService m = new MarketService(); Listing l;
        check(m.List("s", "S", s, slot, 1, 0, items, 0, out l) == MarketResult.BadPrice, "mercado: preço 0 recusado");
        check(m.List("s", "S", s, slot, 1, 500, items, 0, out l) == MarketResult.Ok && s.Inventory.Get(slot) == null && s.Profile.Wallet.Gold == 100 - MarketService.Fee(500),
              "mercado: anunciar cobra taxa (" + MarketService.Fee(500) + ") e guarda o item");
        check(m.Buy("s", s, l.Id, items, out l) == MarketResult.OwnListing, "mercado: não compra o próprio anúncio");
        Listing sold;
        check(m.Buy("b", b, l.Id, items, out sold) == MarketResult.Ok && b.Profile.Wallet.Gold == 500 && b.Inventory.CountOf("arm_leather") == 2, "mercado: compra paga e entrega o item");
        check(m.Buy("b", b, l.Id, items, out sold) == MarketResult.NotFound, "mercado: o mesmo anúncio não vende duas vezes (sem duplicar)");
        long before = s.Profile.Wallet.Gold;
        check(m.CollectPayout("s", s) == 500 && s.Profile.Wallet.Gold == before + 500 && m.CollectPayout("s", s) == 0, "mercado: vendedor recebe uma vez só");
        s.Inventory.Add(s.Race.GemItemId, 3);
        int g = -1; for (int i = 0; i < s.Inventory.Capacity; i++) if (s.Inventory.Get(i) != null && s.Inventory.Get(i).ItemId == "potion_strength_small") g = i;
        check(m.List("s", "S", s, g, 99, 10, items, 0, out l) == MarketResult.BadQuantity, "mercado: não anuncia mais do que tem");
        check(m.List("s", "S", s, g, 1, 10, items, 0, out l) == MarketResult.Ok && m.Cancel("b", b, l.Id, items) == MarketResult.NotOwner && m.Cancel("s", s, l.Id, items) == MarketResult.Ok, "mercado: só o dono cancela e o item volta");
    }

    static void EventBoss()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        EventBossDefinition d = new EventBossDefinition();
        d.SetRespawn(60); check(d.RespawnSeconds == 600, "evento: respawn mínimo 10 min");
        d.SetRespawn(99999); check(d.RespawnSeconds == 3600, "evento: respawn máximo 1 h");
        EventBossState e = new EventBossState(d, new CombatConfig());
        float first = e.Body.MaxHealth; HitResult r; int furies = 0; bool dead = false;
        for (int i = 0; i < 100000 && !dead; i++) { dead = e.Hit(i % 3 == 0 ? "a" : "b", 5000f, out r); if (r.Outcome == HitOutcome.FuryTriggered) furies++; }
        check(dead && furies == 2 && e.ParticipantCount == 2, "evento: normal + 1ª Fúria + 2ª Fúria, depois cai");
        check(e.Body.MaxHealth > first * 1.8f, "evento: cada Fúria regenera e ganha mais vida");
        check(d.RewardXp > KillRewards.BossXp(250) && d.RewardGold > KillRewards.BossGold(250), "evento: recompensa acima dos Bosses comuns de Elficardia");
        PlayerState p = PlayerState.CreateNew(races, items, new SeededRandomSource(9));
        int gems = p.Inventory.CountOf(p.Race.GemItemId);
        e.Reward(p, new SeededRandomSource(1));
        check(p.Inventory.CountOf(p.Race.GemItemId) == gems + 2, "evento: 2 joias da raça para cada participante");
        int rares = 0;
        for (int i = 0; i < 400; i++) { PlayerState q = PlayerState.CreateNew(races, items, new SeededRandomSource(100 + i)); int before = q.Inventory.CountOf(ItemIds.MoonKatana) + q.Inventory.CountOf(ItemIds.KnightArmor) + q.Inventory.CountOf(ItemIds.MageCloak) + q.Inventory.CountOf("wpn_rune_staff");
            e.Reward(q, new SeededRandomSource(1000 + i)); if (q.Inventory.CountOf(ItemIds.MoonKatana) + q.Inventory.CountOf(ItemIds.KnightArmor) + q.Inventory.CountOf(ItemIds.MageCloak) + q.Inventory.CountOf("wpn_rune_staff") > before) rares++; }
        check(rares > 80 && rares < 160, "evento: ~30% de chance de item Raro (" + rares + "/400)");
    }

    // ---------------- Fase 7: sincronização offline ----------------
    static PlayerState Clone(PlayerState p, RaceCatalog r, ItemCatalog i) { return SaveCodec.Restore(Json.Parse(Json.Serialize(SaveCodec.Capture(p))), r, i, new SeededRandomSource(1)); }

    static void OfflineSyncTests()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        PlayerState server = PlayerState.CreateNew(races, items, new SeededRandomSource(31));
        server.GrantXpAndGold(0, 100);
        PlayerState baseline = Clone(server, races, items);

        // offline honesto: 1 hora, um pouco de XP, ouro, joias e uma poção usada
        PlayerState off = Clone(baseline, races, items);
        off.GrantXpAndGold(XpCurve.ToNext(1) + 50, 300);
        off.Inventory.Add(off.Race.GemItemId, 6);
        for (int i = 0; i < off.Inventory.Capacity; i++) { ItemStack s = off.Inventory.Get(i); if (s != null && items.Get(s.ItemId).Kind == ItemKind.Potion) { off.UseItem(i); break; } }
        off.TryAllocate(AttributeType.Strength, 3);
        off.TryEvolve();
        PlayerState cur = Clone(server, races, items);
        SyncReport r = OfflineSync.Merge(cur, baseline, off, 3600, items);
        check(cur.Profile.Level == off.Profile.Level && cur.Profile.Wallet.Gold == off.Profile.Wallet.Gold, "sync: progresso honesto de 1 h entra inteiro (nível e ouro)");
        check(cur.Profile.Evolution.Stage == 1 && cur.Profile.Attributes.Get(AttributeType.Strength) == 3, "sync: evolução refeita com as regras reais e atributos aceitos");
        check(r.ItemsSpent.Count == 1, "sync: poção gasta offline também sai da conta");

        // trapaça: arquivo editado com nível 400, 1 bilhão de ouro, lendárias e 999 joias, em 5 minutos
        PlayerState cheat = Clone(baseline, races, items);
        cheat.GrantXpAndGold(OfflineSync.TotalXp(400, 0), 1000000000L);
        cheat.Profile.Wallet.Rubies = 9999;
        cheat.Inventory.Add("lgd_super_fire_sword", 1); cheat.Inventory.Add(cheat.Race.GemItemId, 999);
        PlayerState cur2 = Clone(server, races, items);
        SyncReport c = OfflineSync.Merge(cur2, baseline, cheat, 300, items);
        check(cur2.Profile.Level <= 3 && cur2.Profile.Wallet.Gold < 5000, "sync: arquivo editado não dá nível 400 nem 1 bilhão de ouro (nível " + cur2.Profile.Level + ", ouro " + cur2.Profile.Wallet.Gold + ")");
        check(cur2.Inventory.CountOf("lgd_super_fire_sword") == 0 && cur2.Profile.Wallet.Rubies <= 1, "sync: lendária e rubis infinitos recusados");
        check(cur2.Inventory.CountOf(cheat.Race.GemItemId) <= 4, "sync: joias limitadas pelo tempo jogado");
        check(c.XpClipped > 0 && c.GoldClipped > 0 && c.ItemsRejected.Count > 0, "sync: relatório mostra o que foi cortado");

        // jogou online depois de baixar: o ganho offline soma ao que já tem (não apaga o progresso online)
        PlayerState cur3 = Clone(server, races, items);
        cur3.GrantXpAndGold(0, 5000);
        OfflineSync.Merge(cur3, baseline, off, 3600, items);
        check(cur3.Profile.Wallet.Gold == 100 + 5000 + 300, "sync: ganho offline soma ao progresso feito online depois");

        // troca de raça offline é ignorada
        PlayerState race = Clone(baseline, races, items);
        race.Profile.Race = race.Profile.Race == RaceId.Angel ? RaceId.Demon : RaceId.Angel;
        PlayerState cur4 = Clone(server, races, items);
        check(OfflineSync.Merge(cur4, baseline, race, 3600, items).RaceIgnored && cur4.Profile.Race == server.Profile.Race, "sync: troca de raça offline não vale (só online)");
    }

    // ---------------- Fase 6 ----------------
    static void Phase6()
    {
        RaceCatalog races = RaceCatalog.CreateDefault();
        ItemCatalog items = ItemCatalog.CreateDefault(races);
        foreach (Recipe rc in Crafting.CreateDefault()) { bool okIds = items.Has(rc.OutputId); foreach (ItemDrop i in rc.Inputs) okIds &= items.Has(i.ItemId); check(okIds, "crafting: receita " + rc.Id + " usa itens que existem"); }
        PlayerState p = PlayerState.CreateNew(races, items, new SeededRandomSource(3));
        Recipe crystal = Crafting.CreateDefault()[0];
        check(Crafting.TryCraft(p, crystal, items) == CraftResult.NotEnoughGold, "crafting: sem ouro não cria");
        p.Profile.Wallet.Gold = 100;
        check(Crafting.TryCraft(p, crystal, items) == CraftResult.NotEnoughMaterials, "crafting: sem material não cria");
        p.Inventory.Add(ItemIds.IronOre, 10);
        check(Crafting.TryCraft(p, crystal, items) == CraftResult.Ok && p.Inventory.CountOf(ItemIds.MagicCrystal) == 1 && p.Inventory.CountOf(ItemIds.IronOre) == 0 && p.Profile.Wallet.Gold == 80, "crafting: consome material e ouro, entrega o item");
        check(Crafting.TryCraft(p, Crafting.CreateDefault().Find(r => r.Id == "rcp_knight"), items) == CraftResult.LevelTooLow, "crafting: receita exige nível");

        Combatant body = new Combatant(100, 100, 100, 10, 5, new CombatConfig());
        PowerState pw = new PowerState(); RacePower rp;
        check(pw.TrySupreme(p, body, out rp) == PowerResult.Locked, "supreme: bloqueada antes da evolução 5");
        p.Profile.Evolution.RestoreStageForTests(5);
        check(pw.TrySupreme(p, body, out rp) == PowerResult.Ok && rp.SupremeDamage > 1 && pw.TrySupreme(p, body, out rp) == PowerResult.Cooldown, "supreme: libera na evolução 5 e tem recarga");
        check(pw.TryForm(p, body) == PowerResult.Locked, "super evolução: só na evolução 10");
        p.Profile.Evolution.RestoreStageForTests(10);
        Combatant b2 = new Combatant(100, 100, 100, 10, 5, new CombatConfig());
        PlayerState human = PlayerState.CreateNew(races, items, new SeededRandomSource(3)); human.Profile.Race = RaceId.Human; human.Profile.Evolution.RestoreStageForTests(10);
        PowerState pw2 = new PowerState();
        DerivedStats s0 = human.ComputeStats();
        check(pw2.TryForm(human, b2) == PowerResult.Ok && Math.Abs(pw2.Apply(s0, RaceId.Human).Attack / s0.Attack - 1.7f) < 1e-3, "super evolução humana: +70% (Super Humano Evoluído)");
        pw2.Tick(RacePowers.FormDuration + 0.1f);
        check(!pw2.FormActive && pw2.TryForm(human, b2) == PowerResult.Cooldown, "super evolução: dura 30 s e tem recarga");
        check(RacePowers.For(RaceId.Dragon).FormFlight, "super evolução do Dragão libera voo");

        GuildService gs = new GuildService();
        check(gs.Create("a", "x", "sword", "#ffffff") == GuildResult.BadName && gs.Create("a", "Lobos de Prata", "wolf", "#c0c0c0") == GuildResult.Ok, "guilda: nome validado e criada");
        check(gs.Create("b", "lobos de prata", "moon", "#000000") == GuildResult.NameTaken, "guilda: nome único");
        check(gs.Invite("a", "b") == GuildResult.Ok && gs.Accept("b") == GuildResult.Ok && gs.Of("b").Name == "Lobos de Prata", "guilda: convite e entrada");
        check(gs.Kick("b", "a") == GuildResult.NotLeader && gs.Leave("a") == GuildResult.Ok && gs.Of("b").Leader == "b", "guilda: só o líder expulsa; líder sai e outro assume");

        PlayerState q = PlayerState.CreateNew(races, items, new SeededRandomSource(4)); q.Counters.PvpWins = 7; q.Profile.Wallet.Gold = 50;
        p.Counters.PvpWins = 3;
        List<RankEntry> top = Rankings.Top("pvp", new[] { new KeyValuePair<string, PlayerState>("P", p), new KeyValuePair<string, PlayerState>("Q", q) });
        check(top[0].Name == "Q" && top[0].Value == 7, "rankings: ordem por vitórias PvP");
        q.Counters.EnemyKills = 1;
        check(Achievements.Has("ach_first_blood", q) && !Achievements.Has("ach_hunter", q), "conquistas: condições");
        PlayerState back = SaveCodec.Restore(Json.Parse(Json.Serialize(SaveCodec.Capture(q))), races, items, new SeededRandomSource(1));
        check(back.Counters.PvpWins == 7 && back.Counters.EnemyKills == 1, "save: contadores de ranking são salvos");
    }
}
