using System;
using Nexoria.Core;

// Runner mínimo sem dependências (compila com mcs/Mono ou dotnet). Retorna código != 0 se algo falhar.
public static class CoreTests
{
    static int _checks, _failures;

    static void Check(bool ok, string name)
    {
        _checks++;
        if (!ok) { _failures++; Console.WriteLine("FALHA: " + name); }
    }

    static CharacterProfile Make(RaceId race, int level)
    {
        CharacterProfile p = new CharacterProfile(race);
        p.GainXp(level - 1, delegate (int l) { return 1; }); // curva de teste: 1 XP por nível
        return p;
    }

    public static int Main()
    {
        RaceCatalog cat = RaceCatalog.CreateDefault();

        // --- Raças ---
        Check(cat.TotalWeight == 103, "soma dos pesos = 103");
        Check(cat.Get(RaceId.Human).BirthWeight == 50, "Humano 50");
        Check(cat.Get(RaceId.Elf).BirthWeight == 15 && cat.Get(RaceId.Orc).BirthWeight == 15, "Elfo/Orc 15");
        Check(cat.Get(RaceId.BeastHumanoid).BirthWeight == 8, "Fera 8");
        Check(cat.Get(RaceId.Vampire).BirthWeight == 3, "Vampiro 3");
        Check(cat.Get(RaceId.Angel).BirthWeight == 2 && cat.Get(RaceId.Demon).BirthWeight == 2, "Anjo/Demônio 2");
        Check(cat.Get(RaceId.Dragon).BirthWeight == 8, "Dragão 8");
        Check(cat.Get(RaceId.Elf).Rarity == RaceRarity.Rare && cat.Get(RaceId.Orc).Rarity == RaceRarity.Rare
              && cat.Get(RaceId.BeastHumanoid).Rarity == RaceRarity.Rare, "Raras: Elfo/Orc/Fera");
        Check(cat.Get(RaceId.Vampire).Rarity == RaceRarity.Epic && cat.Get(RaceId.Dragon).Rarity == RaceRarity.Epic, "Épicas: Vampiro/Dragão");
        Check(cat.Get(RaceId.Angel).Rarity == RaceRarity.Legendary && cat.Get(RaceId.Demon).Rarity == RaceRarity.Legendary, "Lendárias: Anjo/Demônio");

        // Distribuição efetiva por simulação (1.000.000 sorteios, semente fixa)
        int n = 1000000;
        int[] counts = new int[8];
        SeededRandomSource rng = new SeededRandomSource(12345);
        for (int i = 0; i < n; i++) counts[(int)RaceRoller.Roll(cat, rng).Id]++;
        foreach (RaceDefinition r in cat.Races)
        {
            double observed = (double)counts[(int)r.Id] / n;
            double expected = cat.EffectiveChance(r.Id);
            Check(Math.Abs(observed - expected) < 0.003, "distribuição " + r.Id + " obs=" + observed.ToString("F4") + " esp=" + expected.ToString("F4"));
        }
        SeededRandomSource a = new SeededRandomSource(7), b = new SeededRandomSource(7);
        bool same = true;
        for (int i = 0; i < 1000; i++) if (RaceRoller.Roll(cat, a).Id != RaceRoller.Roll(cat, b).Id) same = false;
        Check(same, "mesma semente => mesma sequência");

        // --- Evolução racial ---
        Check(RacialEvolution.TotalCost() == 275, "custo total 275 joias");
        Check(RacialEvolution.StageCosts[0] == 5 && RacialEvolution.StageCosts[9] == 50, "custos 5..50");
        RacialEvolution evo = new RacialEvolution();
        int gems = 4;
        Check(!evo.TryEvolve(ref gems) && evo.Stage == 0 && gems == 4, "sem joias suficientes não evolui");
        gems = 275;
        for (int s = 1; s <= 10; s++)
        {
            Check(evo.TryEvolve(ref gems) && evo.Stage == s, "evolui etapa " + s);
            Check(evo.SupremeUnlocked == (s >= 5), "supreme só a partir da etapa 5 (etapa " + s + ")");
            Check(evo.SuperEvolutionUnlocked == (s == 10), "super evolução só na etapa 10 (etapa " + s + ")");
        }
        Check(gems == 0, "gastou exatamente 275");
        int extra = 999;
        Check(!evo.TryEvolve(ref extra) && extra == 999 && evo.Stage == 10, "não passa da etapa 10");

        // --- Atributos ---
        CharacterProfile c1 = new CharacterProfile(RaceId.Human);
        Check(c1.UnspentPoints == 5, "nível 1 => 5 pontos");
        Check(!c1.TryAllocate(AttributeType.Strength, 6), "não aloca mais que o disponível");
        Check(c1.TryAllocate(AttributeType.Strength, 3) && c1.Attributes.Get(AttributeType.Strength) == 3 && c1.UnspentPoints == 2, "aloca 3 em Força");
        Check(!c1.TryAllocate(AttributeType.Agility, 0) && !c1.TryAllocate(AttributeType.Agility, -1), "rejeita quantidade <= 0");
        c1.Wallet.Rubies = 99;
        Check(!c1.TryResetAttributes() && c1.Attributes.Get(AttributeType.Strength) == 3 && c1.Wallet.Rubies == 99, "reset com 99 rubis falha sem alterar nada");
        c1.Wallet.Rubies = 100;
        Check(c1.TryResetAttributes() && c1.Attributes.Total == 0 && c1.Wallet.Rubies == 0 && c1.UnspentPoints == 5, "reset custa 100 rubis");
        CharacterProfile c500 = Make(RaceId.Human, 500);
        Check(c500.Level == 500 && c500.TotalAttributePoints == 2500, "nível 500 => 2500 pontos");

        // --- XP e nível máximo ---
        Check(c500.XpLocked && c500.GainXp(1000, delegate (int l) { return 1; }) == 0 && c500.Level == 500, "XP bloqueado no nível 500");
        CharacterProfile c2 = new CharacterProfile(RaceId.Human);
        c2.GainXp(250, delegate (int l) { return 100; });
        Check(c2.Level == 3 && c2.Xp == 50, "XP 250 com curva 100/nível => nível 3, 50 de sobra");
        CharacterProfile c3 = Make(RaceId.Human, 499);
        long consumed = c3.GainXp(10, delegate (int l) { return 1; });
        Check(c3.Level == 500 && consumed == 1 && c3.Xp == 0, "chega ao 500 e descarta o excedente");

        // --- Troca de raça ---
        CharacterProfile low = Make(RaceId.Human, 49);
        low.Wallet.Rubies = 500;
        Check(RaceChangeService.TryChange(low, cat, new SeededRandomSource(1)) == RaceChangeResult.LevelTooLow && low.Wallet.Rubies == 500, "troca bloqueada abaixo do nível 50");
        CharacterProfile poor = Make(RaceId.Human, 50);
        poor.Wallet.Rubies = 49;
        Check(RaceChangeService.TryChange(poor, cat, new SeededRandomSource(1)) == RaceChangeResult.NotEnoughRubies && poor.Wallet.Rubies == 49, "troca sem 50 rubis falha");

        // Procura uma semente que sorteia raça diferente e uma que sorteia a mesma
        bool testedDiff = false, testedSame = false;
        for (int seed = 0; seed < 200 && !(testedDiff && testedSame); seed++)
        {
            CharacterProfile p = Make(RaceId.Orc, 120);
            p.Wallet.Rubies = 50;
            p.TryAllocate(AttributeType.Vitality, 40);
            int g = 275;
            while (p.Evolution.TryEvolve(ref g)) { }
            long xpBefore = p.Xp;
            RaceId before = p.Race;
            RaceChangeResult res = RaceChangeService.TryChange(p, cat, new SeededRandomSource(seed));
            Check(res == RaceChangeResult.Ok && p.Wallet.Rubies == 0 && p.RaceChangesDone == 1, "troca ok custa 50 rubis (seed " + seed + ")");
            Check(p.Level == 120 && p.Xp == xpBefore && p.Attributes.Get(AttributeType.Vitality) == 40, "troca mantém nível/XP/atributos");
            if (p.Race != before)
            {
                Check(p.Evolution.Stage == 0, "raça nova => evolução zerada");
                testedDiff = true;
            }
            else
            {
                Check(p.Evolution.Stage == 10, "mesma raça sorteada => evolução mantida (decisão pendente)");
                testedSame = true;
            }
        }
        Check(testedDiff && testedSame, "cobriu os dois casos de sorteio na troca");

        CombatTests.Run(Check);
        Phase3Tests.Run(Check, "Assets/_Nexoria/Resources/Localization/pt-BR.txt");
        Phase4Tests.Run(Check, "Assets/_Nexoria/Resources/Localization/pt-BR.txt");
        Phase5Tests.Run(Check);

        Console.WriteLine(_checks + " verificações, " + _failures + " falhas.");
        return _failures == 0 ? 0 : 1;
    }
}
