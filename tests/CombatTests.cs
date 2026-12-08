using System;
using Nexoria.Core;

public static class CombatTests
{
    static Combatant Make(float hp, float atk, float def)
    {
        return new Combatant(hp, 100f, 50f, atk, def, new CombatConfig());
    }

    public static void Run(Action<bool, string> check)
    {
        CombatConfig cfg = new CombatConfig();

        // --- Mitigação ---
        check(Math.Abs(Combatant.Mitigate(20f, 100f, 100f) - 10f) < 0.001f, "mitigação: def 100 reduz 50%");
        check(Combatant.Mitigate(0.1f, 500f, 100f) >= 1f, "dano mínimo 1");

        // --- Ataque, combo, stamina ---
        Combatant p = Make(100f, 10f, 0f);
        float m;
        check(p.TryAttack(out m) && m == 1.0f && p.Stamina == 90f, "ataque 1: x1.0, gasta 10 stamina");
        check(!p.TryAttack(out m), "cooldown impede ataque imediato");
        p.Tick(0.4f);
        check(p.TryAttack(out m) && m == 1.1f, "combo passo 2: x1.1");
        p.Tick(0.4f);
        check(p.TryAttack(out m) && m == 1.6f, "combo passo 3: x1.6");
        p.Tick(1.0f); // passa da janela do combo
        check(p.TryAttack(out m) && m == 1.0f, "combo reinicia após a janela");

        Combatant tired = Make(100f, 10f, 0f);
        for (int i = 0; i < 10; i++) { tired.TryAttack(out m); tired.Tick(0.4f); }
        float before = tired.Stamina;
        check(before < cfg.AttackStaminaCost || tired.TryAttack(out m), "stamina baixa limita ataques (estado consistente)");

        Combatant empty = new Combatant(100f, 5f, 0f, 10f, 0f, cfg);
        check(!empty.TryAttack(out m), "sem stamina não ataca");

        // Regeneração de stamina só depois do atraso
        Combatant r = Make(100f, 10f, 0f);
        r.TryAttack(out m);
        r.Tick(0.5f);
        check(r.Stamina == 90f, "sem regenerar durante o atraso");
        r.Tick(1.0f);
        check(r.Stamina > 90f, "regenera depois do atraso");

        // --- Esquiva ---
        Combatant d = Make(100f, 10f, 0f);
        check(d.TryDodge() && d.Stamina == 78f && d.IsInvulnerable, "esquiva custa 22 e dá invulnerabilidade");
        check(d.ReceiveHit(50f).Outcome == HitOutcome.Evaded && d.Health == 100f, "golpe durante a esquiva é evitado");
        check(!d.TryDodge(), "esquiva em cooldown");
        d.Tick(0.4f);
        check(!d.IsInvulnerable, "invulnerabilidade acaba");
        check(d.ReceiveHit(50f).Outcome == HitOutcome.Damaged && d.Health == 50f, "depois da janela leva dano");

        // --- Bloqueio e parry ---
        Combatant b = Make(100f, 10f, 0f);
        b.SetBlocking(true);
        b.Tick(0.1f);
        HitResult hr = b.ReceiveHit(30f);
        check(hr.Outcome == HitOutcome.Parried && b.Health == 100f, "bloqueio logo ao apertar = parry, sem dano");
        b.Tick(0.3f);
        hr = b.ReceiveHit(30f);
        check(hr.Outcome == HitOutcome.Blocked && Math.Abs(hr.DamageTaken - 9f) < 0.01f && b.Stamina == 85f, "bloqueio normal reduz 70% e gasta stamina");

        Combatant gb = new Combatant(100f, 10f, 0f, 10f, 0f, cfg);
        gb.SetBlocking(true);
        gb.Tick(0.5f);
        hr = gb.ReceiveHit(30f);
        check(hr.Outcome == HitOutcome.GuardBroken && !gb.IsBlocking && gb.Stamina == 0f && gb.Health < 100f, "guarda quebra sem stamina");

        Combatant atkBlock = Make(100f, 10f, 0f);
        atkBlock.SetBlocking(true);
        check(!atkBlock.TryAttack(out m), "não ataca bloqueando");

        // --- Morte ---
        Combatant k = Make(10f, 10f, 0f);
        check(k.ReceiveHit(500f).Outcome == HitOutcome.Killed && k.IsDead, "morre");
        check(k.ReceiveHit(5f).Outcome == HitOutcome.AlreadyDead, "morto não leva mais golpes");
        k.Tick(100f);
        check(k.Health == 0f, "vida não regenera");

        // --- Atributos -> estatísticas ---
        CharacterProfile prof = new CharacterProfile(RaceId.Human);
        prof.TryAllocate(AttributeType.Strength, 3);
        prof.TryAllocate(AttributeType.Vitality, 2);
        Combatant fa = Combatant.FromAttributes(prof.Attributes, prof.Level, cfg);
        check(fa.Attack == 16f && fa.MaxHealth == 100f + 20f + 2f, "FromAttributes usa as fórmulas");

        // --- Boss: uma Fúria ---
        BossEncounter boss = new BossEncounter(Make(100f, 20f, 0f), new BossBrain(), 1, FuryProfile.Normal());
        HitResult br = boss.ReceiveHit(500f);
        check(br.Outcome == HitOutcome.FuryTriggered && !boss.Body.IsDead && boss.Body.Health == boss.Body.MaxHealth, "1ª vez que a vida zera: Fúria e cura total");
        check(Math.Abs(boss.Body.Attack - 27f) < 0.001f && boss.FuriesUsed == 1 && Math.Abs(boss.Brain.WindupScale - 0.75f) < 0.001f, "Fúria aumenta ataque e acelera");
        check(boss.ReceiveHit(5000f).Outcome == HitOutcome.Killed && boss.Body.IsDead, "2ª vez: morre de vez");
        boss.Body.Tick(1000f);
        check(boss.Body.Health == 0f, "boss derrotado não regenera até o respawn");
        boss.Reset();
        check(!boss.Body.IsDead && boss.FuriesUsed == 0 && boss.Body.Attack == 20f && boss.Brain.WindupScale == 1f, "respawn restaura tudo");

        // --- Boss de evento: duas Fúrias, mais vida ---
        BossEncounter ev = new BossEncounter(Make(100f, 20f, 0f), new BossBrain(), 2, FuryProfile.Event());
        ev.ReceiveHit(9999f);
        check(Math.Abs(ev.Body.MaxHealth - 125f) < 0.001f, "Fúria de evento aumenta vida máxima");
        ev.ReceiveHit(9999f);
        check(ev.FuriesUsed == 2 && !ev.Body.IsDead, "evento tem 2 Fúrias");
        check(ev.ReceiveHit(9999f).Outcome == HitOutcome.Killed, "3ª vez zerada mata o boss de evento");

        // --- IA corpo a corpo ---
        MeleeBrain mb = new MeleeBrain();
        check(mb.Update(0.1f, 50f, true) == AiAction.Idle, "IA longe: parada");
        check(mb.Update(0.1f, 8f, true) == AiAction.Chase, "IA perto: persegue");
        check(mb.Update(0.1f, 1.5f, true) == AiAction.Windup, "IA no alcance: prepara golpe");
        check(mb.Update(0.3f, 1.5f, true) == AiAction.Windup, "ainda preparando");
        check(mb.Update(0.4f, 1.5f, true) == AiAction.Strike, "golpeia ao fim da preparação");
        check(mb.Update(0.1f, 1.5f, true) == AiAction.Recover, "recupera depois do golpe");
        check(mb.Update(5f, 1.5f, true) == AiAction.Recover, "fim da recuperação");
        check(mb.Update(0.1f, 1.5f, true) == AiAction.Windup, "ataca de novo");
        check(mb.Update(0.1f, 1.5f, false) == AiAction.Idle, "alvo morto: IA para");

        // --- IA do Boss ---
        BossBrain bb = new BossBrain();
        check(bb.Update(0.1f, 100f, true) == BossAction.Idle, "boss longe: parado");
        check(bb.Update(0.1f, 20f, true) == BossAction.Chase, "boss persegue");
        check(bb.Update(0.1f, 3f, true) == BossAction.TelegraphSlash, "1º ataque: golpe");
        check(bb.Update(0.7f, 3f, true) == BossAction.StrikeSlash, "golpe acerta após a preparação");
        bb.Update(2f, 3f, true); // recupera
        check(bb.Update(0.1f, 3f, true) == BossAction.TelegraphSlam, "2º ataque alterna para pancada em área");
        check(bb.CurrentIsSlam && bb.CurrentMultiplier == 1.6f && bb.CurrentStrikeRadius == 6f, "pancada: x1.6 e raio 6");
        check(bb.Update(1.3f, 3f, true) == BossAction.StrikeSlam, "pancada acerta após preparação longa");
    }
}
