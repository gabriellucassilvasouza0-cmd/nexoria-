// Fase 5B: grupo limpa a masmorra inteira online (áreas, portas, sala do Boss) e o Boss dá recompensa a cada membro (loot compartilhado).
import { connect, auth, send, waitFor, sleep } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const data = mkdtempSync(join(tmpdir(), 'nx5cb-'));
const PORT = 8796, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT, data });
await srv.ready;
let seq = 1;
async function player(name) { const c = await connect(URL); await auth(c, 'register', name, 'senha-' + name.toLowerCase()); c.w = await waitFor(c, m => m.t === 'welcome'); c.kinds = c.w.kinds; c.rews = []; c.dng = []; c.onmsg = m => { if (m.t === 'rew') c.rews.push(m); if (m.t === 'dng') c.dng.push(m); }; return c; }
function lastS(c) { const s = c.inbox.filter(m => m.t === 's').pop() || c.lastS; if (s) c.lastS = s; c.inbox = c.inbox.filter(m => m.t !== 's'); return s; }
async function goTo(c, x, z, tol = 1.5, ms = 30000) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    const s = lastS(c); if (!s) { await sleep(50); continue; }
    const dx = x - s.y[0], dz = z - s.y[1], d = Math.hypot(dx, dz);
    if (d < tol) { send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 }); return true; }
    send(c, { t: 'in', s: ++seq, x: dx / d, z: dz / d, r: d > 4 ? 1 : 0, b: 0, d: 0 });
    await sleep(50);
  }
  return false;
}
// luta sem parar contra o inimigo mais próximo da instância até a condição
async function fight(c, until, ms) {
  const t0 = Date.now(); let lastAtk = 0;
  while (!until() && Date.now() - t0 < ms && !c.closed) {
    const s = lastS(c); if (!s) { await sleep(50); continue; }
    const [x, z] = s.y;
    let best = null, bd = 1e9;
    for (const e of s.e) { const d = Math.hypot(e[2] - x, e[3] - z); if (d < bd) { bd = d; best = e; } }
    if (!best) { send(c, { t: 'in', s: ++seq, x: 0, z: -1, r: 1, b: 0, d: 0 }); await sleep(60); continue; }
    const dx = best[2] - x, dz = best[3] - z;
    if (bd > 1.6) send(c, { t: 'in', s: ++seq, x: dx / bd, z: dz / bd, r: bd > 8 ? 1 : 0, b: 0, d: 0 });
    else if (Date.now() - lastAtk > 350) { lastAtk = Date.now(); send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 }); send(c, { t: 'atk', y: Math.atan2(dx, dz) }); }   // ritmo humano (o anti-cheat derruba macro)
    await sleep(60);
  }
  send(c, { t: 'in', s: ++seq, x: 0, z: 0, r: 0, b: 0, d: 0 });
}
try {
  const team = [await player('Lider_1'), await player('Membro_2'), await player('Membro_3'), await player('Membro_4')];
  for (const m of team.slice(1)) { send(team[0], { t: 'party', op: 'invite', n: m.w.name }); await waitFor(m, x => x.t === 'pinv'); send(m, { t: 'party', op: 'accept' }); await sleep(200); }
  send(team[0], { t: 'party', op: 'config', loot: 'Shared', pvp: false });
  await sleep(300);
  check((await Promise.all(team.map((c, i) => goTo(c, -45 + i * 0.8, 3)))).every(Boolean), 'grupo de 4 andou até a entrada');
  await sleep(600);
  for (const c of team) send(c, { t: 'dng', op: 'enter', id: 'dng_valtena_catacombs' });
  await sleep(800);
  const enter = team.map(c => c.dng.find(m => m.k === 'enter'));
  check(enter.every(e => e && e.x0 === enter[0].x0), 'os 4 na mesma instância');
  const bossDown = () => team.some(c => c.dng.some(m => m.k === 'boss_down'));
  await Promise.all(team.map(c => fight(c, bossDown, 420000)));
  const opened = team[0].dng.filter(m => m.k === 'area' || m.k === 'boss_room').map(m => m.k);
  check(opened.includes('area') && opened.includes('boss_room'), 'portas abriram em ordem: ' + opened.join(' → '));
  check(bossDown(), 'Boss da masmorra derrotado online');
  check(team.every(c => !c.closed), 'ninguém foi derrubado pelo anti-cheat (ritmo normal de ataque)');
  await sleep(800);
  const bossRew = team.map(c => c.rews.filter(r => r.xp >= 1000).length);   // XP de Boss (15x o de inimigo comum)
  check(bossRew.every(n => n >= 1), 'loot compartilhado: cada membro recebeu a recompensa de Boss (' + bossRew.join(',') + ')');
  const last = team[0].dng.filter(m => m.k === 'boss_down').pop();
  check(last && last.b === 0 && last.rs >= 170, 'Boss volta em 3 min (faltam ' + (last && last.rs) + ' s)');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 5B (masmorra completa com Boss) ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
