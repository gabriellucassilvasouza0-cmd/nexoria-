// Fase 6B ponta a ponta: estilos de luta (mestre e pergaminho), supremes de arma e de estilo, voo do Dragão.
import { connect, auth, send, waitFor, sleep } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const data = mkdtempSync(join(tmpdir(), 'nx6b-'));
writeFileSync(join(data, 'admins.txt'), 'Criador_1\n');
const PORT = 8793, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT, data });
await srv.ready;
let seq = 1;
async function player(name) { const c = await connect(URL); await auth(c, 'register', name, 'senha-' + name.toLowerCase()); c.w = await waitFor(c, m => m.t === 'welcome'); return c; }
const me = c => c.inbox.filter(m => m.t === 'me').pop();
function lastS(c) { const s = c.inbox.filter(m => m.t === 's').pop() || c.lastS; if (s) c.lastS = s; c.inbox = c.inbox.filter(m => m.t !== 's'); return s; }
async function adm(a, cmd, p) { send(a, Object.assign({ t: 'adm', cmd }, p)); return (await waitFor(a, m => m.t === 'admr' && m.cmd === cmd)).r; }
async function act(c, a, p = {}) { send(c, Object.assign({ t: 'act', a }, p)); return (await waitFor(c, m => m.t === 'actr' && m.a === a)).r; }
async function pow(c, k, y) { send(c, { t: 'pow', k, y }); return waitFor(c, m => m.t === 'powr' && m.k === k); }
const GEM = { Human: 'gem_human', Elf: 'gem_elf', Orc: 'gem_orc', BeastHumanoid: 'gem_beast', Vampire: 'gem_vampire', Angel: 'gem_angel', Demon: 'gem_demon', Dragon: 'gem_dragon' };
async function evolveTo(a, c, stage) {
  await sleep(300);
  const race = me(c) ? me(c).save.race : c.w.save.race;
  await adm(a, 'give', { n: c.w.name, item: GEM[race], q: 300 });
  for (let i = 0; i < stage; i++) await act(c, 'evolve');
  await sleep(300);
  return me(c).save.stage;
}
try {
  const a = await player('Criador_1'), j = await player('Lutador_1');
  // ----- estilos -----
  check((await act(j, 'style', { op: 'learn', s: 'karate' })) === 'LevelTooLow', 'mestre recusa nível baixo (servidor)');
  check((await adm(a, 'xp', { n: 'Lutador_1', q: 200000 })).startsWith('level:'), 'painel: criador dá XP');
  await adm(a, 'gold', { n: 'Lutador_1', q: 5000 });
  await sleep(300);
  const g0 = me(j).save.gold;
  check((await act(j, 'style', { op: 'learn', s: 'karate' })) === 'Ok', 'aprende Karatê com o mestre na vila humana');
  await sleep(300);
  check(me(j).save.gold === g0 - 800 && me(j).save.stys.includes('karate'), 'ouro cobrado e estilo salvo no personagem');
  check((await act(j, 'style', { op: 'learn', s: 'runic_fist' })) !== 'Ok', 'Punho Rúnico só com o mestre de Elficardia (nível 250)');
  check((await act(j, 'style', { op: 'learn', s: 'demonic' })) === 'NeedScroll', 'Demoníaco não se compra');
  check((await act(j, 'style', { op: 'set', s: 'angelic' })) === 'NotLearned', 'não usa estilo não aprendido');
  await adm(a, 'give', { n: 'Lutador_1', item: 'scroll_style_demonic', q: 1 });
  await sleep(300);
  const si = me(j).save.inv.find(x => x[1] === 'scroll_style_demonic')[0];
  check((await act(j, 'use', { i: si })) === 'style_learned', 'pergaminho de Boss ensina o Estilo Demoníaco');
  check((await act(j, 'style', { op: 'set', s: 'karate' })) === 'Ok', 'troca para Karatê');
  await act(j, 'use', { e: 0 });   // tira a arma: luta com o estilo
  // ----- supremes -----
  check((await pow(j, 'arm', 0)).r === 'Locked', 'suprema de estilo bloqueada antes da evolução 5');
  check((await evolveTo(a, j, 5)) === 5, 'evolução racial 5');
  const r1 = await pow(j, 'arm', 0);
  check(r1.r === 'Ok' && r1.id === 'sty_karate_thunder', 'sem arma: suprema do Karatê (' + r1.id + ')');
  const fx = await waitFor(j, m => m.t === 'ev' && m.l.some(e => e[0] === 'fx' && e[1] === 'arm'), 3000).catch(() => null);
  check(!!fx, 'efeito visual da suprema chega aos jogadores perto');
  check((await pow(j, 'arm', 0)).r === 'Cooldown', 'recarga da suprema de estilo');
  // acerta um inimigo de verdade
  let hitOk = false, casts = 0;
  for (let tries = 0; tries < 400 && !hitOk; tries++) {
    const s = lastS(j); if (!s) { await sleep(50); continue; }
    let best = null, bd = 1e9; for (const e of s.e) { const d = Math.hypot(e[2] - s.y[0], e[3] - s.y[1]); if (d < bd) { bd = d; best = e; } }
    if (!best) { send(j, { t: 'in', s: ++seq, x: 0.2, z: 1, r: 1, b: 0, d: 0 }); await sleep(60); continue; }
    const dx = best[2] - s.y[0], dz = best[3] - s.y[1];
    if (bd > 2.5) { send(j, { t: 'in', s: ++seq, x: dx / bd, z: dz / bd, r: 1, b: 0, d: 0 }); await sleep(60); continue; }
    send(j, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
    if (s.y[7] < 26) { await sleep(300); continue; }   // mana para a suprema (25)
    j.inbox = j.inbox.filter(m => m.t !== 'ev');
    const pr = await pow(j, 'arm', Math.atan2(dx, dz));
    if (pr.r === 'Cooldown') { await sleep(pr.cd * 1000 + 200); continue; }
    if (pr.r !== 'Ok') { await sleep(300); continue; }
    const ev = await waitFor(j, m => m.t === 'ev' && m.l.some(e => e[0] === 'd' && e[1] === 0), 2000).catch(() => null);
    hitOk = !!ev;
    if (!hitOk && ++casts < 3) continue;
    break;
  }
  check(hitOk, 'suprema de estilo causa dano no inimigo à frente (decidido no servidor)');
  await adm(a, 'give', { n: 'Lutador_1', item: 'wpn_iron_hammer', q: 1 });
  await sleep(300);
  await act(j, 'use', { i: me(j).save.inv.find(x => x[1] === 'wpn_iron_hammer')[0] });
  await sleep(18500);
  const r2 = await pow(j, 'arm', 0);
  check(r2.r === 'Ok' && r2.id === 'wsup_hammer_quake', 'com martelo: suprema do martelo (' + r2.id + ')');
  // ----- voo -----
  check((await pow(j, 'fly')).r === 'Locked', 'sem super evolução não voa');
  check((await adm(a, 'race', { n: 'Lutador_1', r: 'Dragon' })) === 'race:Dragon', 'painel: criador transforma em Dragão');
  check((await evolveTo(a, j, 10)) === 10, 'Dragão na evolução 10');
  for (let i = 0; i < 100 && !(lastS(j) && lastS(j).y[7] >= 41); i++) await sleep(200);   // espera mana para a forma (40)
  const fr = await pow(j, 'form');
  check(fr.r === 'Ok', 'super evolução do Dragão ativa (' + fr.r + ', mana ' + lastS(j).y[7].toFixed(0) + '/' + lastS(j).y[8].toFixed(0) + ')');
  const fl = await pow(j, 'fly');
  check(fl.r === 'Ok' && fl.on === true, 'levanta voo');
  await sleep(1500);
  const sf = lastS(j);
  check((sf.y[9] & 16384) !== 0, 'servidor marca o jogador como no ar');
  const st0 = sf.y[5]; await sleep(1500); const st1 = lastS(j).y[5];
  check(st1 < st0, 'voo gasta stamina (' + st0.toFixed(0) + ' → ' + st1.toFixed(0) + ')');
  const fl2 = await pow(j, 'fly');
  await sleep(1500);
  check(fl2.on === false && (lastS(j).y[9] & 16384) === 0, 'pousa quando desliga');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 6B (estilos, supremes e voo) ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
