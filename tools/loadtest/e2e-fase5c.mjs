// Fase 5B ponta a ponta: masmorra online por grupo (instância), modos de loot e missões online pela NPC.
import { connect, auth, send, waitFor, sleep, huntOnce } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const data = mkdtempSync(join(tmpdir(), 'nx5c-'));
const PORT = 8797, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT, data });
await srv.ready;
let seq = 1;
async function player(name) { const c = await connect(URL); await auth(c, 'register', name, 'senha-' + name.toLowerCase()); c.w = await waitFor(c, m => m.t === 'welcome'); c.kinds = c.w.kinds; return c; }
function lastS(c) { const s = c.inbox.filter(m => m.t === 's').pop() || c.lastS; if (s) c.lastS = s; c.inbox = c.inbox.filter(m => m.t !== 's'); return s; }
async function snap(c) { for (let i = 0; i < 40; i++) { await sleep(60); } return lastS(c); }
// anda até (x, z) da cena (z da cena = -z do mundo)
async function goTo(c, x, z, tol = 1.5, ms = 30000, stop = null) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (stop && stop()) { send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 }); return true; }
    const s = lastS(c); if (!s) { await sleep(50); continue; }
    const dx = x - s.y[0], dz = z - s.y[1], d = Math.hypot(dx, dz);
    if (d < tol) { send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 }); return true; }
    send(c, { t: 'in', s: ++seq, x: dx / d, z: dz / d, r: d > 4 ? 1 : 0, b: 0, d: 0 });
    await sleep(50);
  }
  send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
  return false;
}
const ENT = { x: -45, z: 5 };   // entrada das Catacumbas de Valtena na cena (mundo -45, -5)
try {
  const a = await player('Ana_1'), b = await player('Beto_1'), solo = await player('Caio_1');
  const bossIdx = a.kinds.indexOf('boss:dng_valtena_catacombs');
  check(bossIdx >= 0 && a.kinds.includes('skeleton'), 'tipos de masmorra e Bosses registrados no welcome');

  // ----- missões online -----
  send(a, { t: 'mis', op: 'accept', id: 'mis_raiders' });
  await sleep(300);
  check(!a.inbox.some(m => m.t === 'err'), 'na vila humana a NPC aceita a missão humana');
  send(b, { t: 'mis', op: 'accept', id: 'mis_thorns' });
  const e1 = await waitFor(b, m => m.t === 'err');
  check(e1.code === 'mis_npc' || e1.code === 'mis_unknown', 'missão de outro reino recusada fora da vila dele (' + e1.code + ')');
  const mis = await waitFor(a, m => m.t === 'mis' && m.id === 'mis_raiders');
  check(mis.k === 0, 'estado da missão chega do servidor');
  await sleep(2500);
  let sa = lastS(a), mine = sa.e.filter(e => e[7] & 8192);
  // a região (320 x 200 m) é maior que o raio de visão (70 m): percorre o campo até ver um
  for (const [wx, wz] of [[0, 60], [-70, 60], [-70, 130], [0, 130], [70, 130], [70, 60], [0, 0]]) {
    if (mine.length) break;
    await goTo(a, wx, wz, 2, 25000, () => { sa = lastS(a) || sa; mine = sa.e.filter(e => e[7] & 8192); return mine.length > 0; });
  }
  send(a, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
  const sb = lastS(b);
  check(mine.length >= 1 && mine.length <= 5, 'inimigos da missão aparecem marcados (' + mine.length + ' no raio de visão; até 5 ativos)');
  const spread = mine.length > 1 ? Math.max(...mine.map(e => Math.hypot(e[2] - mine[0][2], e[3] - mine[0][3]))) : 0;
  check(mine.length < 2 || spread > 10, 'espalhados pela região (distância máx. ' + spread.toFixed(1) + ' m)');
  check(!sb || !sb.e.some(e => e[7] & 8192), 'outro jogador não vê os inimigos da sua missão');
  const r1 = await huntOnce(a, 90000, [], e => (e[7] & 8192) !== 0);   // só os da missão (marcados)
  const mis2 = await waitFor(a, m => m.t === 'mis' && m.k === 1, 5000).catch(() => null);
  check(!!r1 && !!mis2, 'abate de inimigo da missão conta no servidor');
  send(a, { t: 'mis', op: 'abandon' });
  const ab = await waitFor(a, m => m.t === 'mis' && m.id === null);
  await sleep(400);
  const sa2 = lastS(a);
  check(!!ab && !sa2.e.some(e => e[7] & 8192), 'abandonar remove a missão e os inimigos dela');

  // ----- grupo e masmorra -----
  send(a, { t: 'party', op: 'invite', n: 'Beto_1' });
  await waitFor(b, m => m.t === 'pinv');
  send(b, { t: 'party', op: 'accept' });
  await waitFor(a, m => m.t === 'party' && m.m && m.m.length === 2);
  send(a, { t: 'party', op: 'config', loot: 'Shared', pvp: false });
  await sleep(300);
  send(a, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  { const ce = (await waitFor(a, m => m.t === 'err')).code; check(ce === 'dng_unknown' || ce === 'dng_far', 'entrar sem descobrir/longe é recusado (' + ce + ')'); }
  const walk = await Promise.all([goTo(a, ENT.x, ENT.z - 2), goTo(b, ENT.x + 1, ENT.z - 2), goTo(solo, ENT.x - 1, ENT.z - 2)]);
  check(walk.every(Boolean), 'três jogadores andaram até a entrada');
  await sleep(700);
  send(a, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  const da = await waitFor(a, m => m.t === 'dng' && m.k === 'enter');
  send(b, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  const db = await waitFor(b, m => m.t === 'dng' && m.k === 'enter');
  send(solo, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  const ds = await waitFor(solo, m => m.t === 'dng' && m.k === 'enter');
  check(da.x0 === db.x0 && db.n === 2, 'membros do grupo caem na MESMA instância');
  check(ds.x0 !== da.x0 && ds.n === 1, 'jogador sozinho recebe outra instância');
  check(da.loot === 'Shared' && da.a === 0 && da.r === 10, 'instância com loot do grupo e área 1 com 10 inimigos');
  await sleep(600);
  const s1 = lastS(a);
  check(Math.abs(s1.y[0] - da.x0) < 10 && s1.y[1] < 0, 'posição dentro da instância');
  const enemies = s1.e.filter(e => Math.abs(e[2] - da.x0) < 12);
  check(enemies.length === 10 && enemies.every(e => a.kinds[e[1]] === 'skeleton'), 'só a área atual acordada (10 esqueletos), nada do mundo aberto');
  check(!s1.p.some(p => Math.abs(p[1] - ds.x0) < 1), 'não vê o jogador da outra instância');
  check(!s1.e.some(e => e[1] === bossIdx), 'Boss dormindo enquanto as áreas não acabam');
  // porta: não passa do fim da área 1
  await goTo(a, da.x0, -200, 1, 4000);
  const sp = lastS(a);
  check(sp.y[1] >= -(16 + 34) - 0.01, 'porta fechada: não passa da área atual (z=' + sp.y[1].toFixed(1) + ')');
  const xpB0 = (b.inbox.filter(m => m.t === 'me').pop() || b.w).save.xp;
  const kill = await huntOnce(a, 90000);
  const st = await waitFor(a, m => m.t === 'dng' && m.k === 'state' && m.r === 9, 5000).catch(() => null);
  check(!!kill && !!st, 'abate na masmorra conta para a área (restam 9)');
  const rb = await waitFor(b, m => m.t === 'rew', 5000).catch(() => null);
  check(!!rb && rb.xp > 0 && rb.gold === 0, 'loot compartilhado: o outro membro ganha o XP (sem ouro) — xp ' + (rb && rb.xp));
  // saída
  await goTo(a, da.x0, -4, 1);
  send(a, { t: 'dng', op: 'leave' });
  await waitFor(a, m => m.t === 'dng' && m.k === 'left');
  await sleep(500);
  const s3 = lastS(a);
  check(Math.hypot(s3.y[0] - ENT.x, s3.y[1] - (ENT.z + 5)) < 3, 'sair volta para a frente da entrada');
  const dbs = await waitFor(b, m => m.t === 'dng' && m.k === 'state' && m.n === 1, 3000).catch(() => null);
  check(!!dbs, 'quem ficou é avisado (1 na instância)');
  b.ws.close(); solo.ws.close();
  await sleep(800);
  send(a, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  const again = await waitFor(a, m => m.t === 'dng' && m.k === 'enter');
  check(again.r === 10 && again.n === 1, 'instância vazia acaba; entrar de novo começa do zero');

  // ----- loot competitivo + PvP do grupo dentro da masmorra -----
  const d = await player('Dani_1'), e = await player('Edu_1');
  send(d, { t: 'party', op: 'invite', n: 'Edu_1' }); await waitFor(e, m => m.t === 'pinv'); send(e, { t: 'party', op: 'accept' });
  await waitFor(d, m => m.t === 'party' && m.m && m.m.length === 2);
  send(d, { t: 'party', op: 'config', loot: 'Compete', pvp: true }); await sleep(300);
  await Promise.all([goTo(d, ENT.x, ENT.z - 2), goTo(e, ENT.x + 1, ENT.z - 2)]); await sleep(600);
  send(d, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' }); send(e, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  const dd = await waitFor(d, m => m.t === 'dng' && m.k === 'enter'); await waitFor(e, m => m.t === 'dng' && m.k === 'enter');
  check(dd.loot === 'Compete' && dd.pvp === true, 'instância herda saque competitivo e PvP do líder');
  // PvP: D bate em E (mesmo grupo, PvP ligado na masmorra)
  await goTo(d, dd.x0, -4, 1); await goTo(e, dd.x0, -5.3, 1); await sleep(400);
  for (let i = 0; i < 6; i++) { send(d, { t: 'atk', y: Math.PI }); await sleep(450); }
  await sleep(500);
  const hit = e.inbox.filter(m => m.t === 'ev').some(m => m.l.some(x => x[0] === 'd' && x[1] === 1 && x[3] > 0));
  const se = lastS(e), nearFoe = se.e.some(x => Math.hypot(x[2] - se.y[0], x[3] - se.y[1]) < 6);
  check(hit && !nearFoe, 'PvP do grupo funciona dentro da masmorra quando o líder liga (sem inimigo perto: ' + !nearFoe + ')');
  e.inbox = e.inbox.filter(m => m.t !== 'rew');
  await huntOnce(d, 90000);
  await sleep(1500);
  check(!e.inbox.some(m => m.t === 'rew'), 'competitivo: só quem dá o golpe final ganha');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 5B (masmorras e missões online) ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
