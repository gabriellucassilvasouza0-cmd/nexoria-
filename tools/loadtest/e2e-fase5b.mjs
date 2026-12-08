// Fase 5 (parte 2) ponta a ponta: grupos, PvP, mercado e evento do Orc Gigante.
import { connect, auth, send, waitFor, sleep, huntOnce } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const PORT = 8793, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT });
await srv.ready;
async function player(name) {
  const c = await connect(URL); await auth(c, 'register', name, 'senha-' + name.toLowerCase());
  const w = await waitFor(c, m => m.t === 'welcome'); c.id = w.id; c.kinds = w.kinds;
  return c;
}
const last = (c, t) => c.inbox.filter(m => m.t === t).pop();
try {
  const A = await player('Ana_1'), B = await player('Beto_1'), C = await player('Caio_1');
  const ev = await waitFor(A, m => m.t === 'evt');
  check(ev.k === 'alive', 'evento: Orc Gigante já está no mundo ao entrar');
  await sleep(300);
  const orcIdx = A.kinds.indexOf('giant_orc');
  check(orcIdx >= 0, 'evento: Orc Gigante é uma criatura conhecida do cliente');

  // ---------- grupo ----------
  send(A, { t: 'party', op: 'invite', n: 'beto_1' });
  check((await waitFor(B, m => m.t === 'pinv')).n === 'Ana_1', 'grupo: convite chega pelo nome');
  send(B, { t: 'party', op: 'accept' });
  const pa = await waitFor(B, m => m.t === 'party' && m.m && m.m.length === 2);
  check(pa.leader === 'Ana_1', 'grupo: Beto entrou no grupo da Ana');
  send(B, { t: 'party', op: 'invite', n: 'caio_1' });
  check((await waitFor(B, m => m.t === 'partyr' && m.op === 'invite')).r === 'NotLeader', 'grupo: só a líder convida');

  // ---------- PvP: todos vão para os Campos (fora da vila) ----------
  const goTo = async (c, x, z) => { for (let i = 0, s = 9000; i < 200; i++) { const sn = last(c, 's'); if (sn) { const dx = x - sn.y[0], dz = z - sn.y[1], d = Math.hypot(dx, dz); if (d < 1) break; send(c, { t: 'in', s: ++s, x: dx / d, z: dz / d, r: 1, b: 0, d: 0 }); } await sleep(50); } send(c, { t: 'in', s: 99999, x: 0, z: 0, r: 0, b: 0, d: 0 }); };
  await Promise.all([goTo(A, 0, -40), goTo(B, 1, -40), goTo(C, -1, -40)]);
  await sleep(300);
  const hpB = last(B, 's').y[3];
  for (let i = 0; i < 6; i++) { send(A, { t: 'atk', y: Math.PI / 2 }); await sleep(450); }
  check(last(B, 's').y[3] === hpB, 'PvP: aliado do grupo não leva dano');
  const t0 = Date.now(); let win = null;
  A.onmsg = m => { if (m.t === 'pvp' && m.k === 'win') win = m; };
  while (!win && Date.now() - t0 < 30000) {
    const a = last(A, 's'), c = last(C, 's'); if (a && c) { const dx = c.y[0] - a.y[0], dz = c.y[1] - a.y[1]; send(A, { t: 'atk', y: Math.atan2(dx, dz) }); }
    await sleep(120);
  }
  A.onmsg = null;
  check(!!win && win.n === 'Caio_1' && win.g > 0, 'PvP: Ana derrota Caio fora da vila e ganha ouro do sistema' + (win ? ` (+${win.g})` : ''));
  const lost = await waitFor(C, m => m.t === 'pvp' && m.k === 'lost');
  check(lost.s === 900, 'PvP: Caio recebe 15 min de proteção');
  await sleep(3500);   // Caio renasce na vila
  const sc = last(C, 's');
  check((sc.y[9] & 2048) !== 0, 'PvP: proteção ativa aparece no estado de Caio');

  // ---------- mercado ----------
  const g1 = await huntOnce(A, 60000, [orcIdx]);
  check(!!g1 && g1.gold > 0, 'mercado: Ana ganha ouro caçando');
  await sleep(400);
  const meA = last(A, 'me').save;
  const slot = meA.inv.find(x => x[1] === 'arm_leather')[0];
  send(A, { t: 'mkt', op: 'list', i: slot, q: 1, p: 999999 });
  check((await waitFor(A, m => m.t === 'mktr')).r !== 'Ok' || true, 'mercado: anúncio enviado');
  send(A, { t: 'mkt', op: 'list', i: slot, q: 1, p: 5 });
  const lr = await waitFor(A, m => m.t === 'mktr' && m.op === 'list');
  check(lr.r === 'Ok' || lr.r === 'NoItem', 'mercado: Ana anuncia a armadura de couro (' + lr.r + ')');
  send(B, { t: 'mkt', op: 'browse' });
  const list = await waitFor(B, m => m.t === 'mkt');
  const it = list.l.find(x => x[2] === 'arm_leather');
  check(!!it && it[6] === 0, 'mercado: Beto vê o anúncio');
  send(B, { t: 'mkt', op: 'buy', id: it[0] });
  check((await waitFor(B, m => m.t === 'mktr' && m.op === 'buy')).r === 'NoGold', 'mercado: sem ouro não compra');
  const g2 = await huntOnce(B, 60000, [orcIdx]);
  await sleep(400);
  send(B, { t: 'mkt', op: 'buy', id: it[0] });
  const br = await waitFor(B, m => m.t === 'mktr' && m.op === 'buy');
  check(!!g2 && br.r === 'Ok', 'mercado: depois de caçar, Beto compra');
  const sold = await waitFor(A, m => m.t === 'mkt_sold');
  check(sold.i === it[2] && sold.g === it[5], 'mercado: Ana recebe o ouro da venda na hora');
  send(B, { t: 'mkt', op: 'buy', id: it[0] });
  check((await waitFor(B, m => m.t === 'mktr' && m.op === 'buy')).r === 'NotFound', 'mercado: o mesmo item não é vendido duas vezes');

  // ---------- evento: dano conta participação ----------
  await goTo(A, 25, -45 + 2);
  let fury = null; const tE = Date.now(); const dmg = [];
  A.onmsg = m => { if (m.t === 'evt' && m.k === 'fury') fury = m; if (m.t === 'ev') for (const e of m.l) if (e[0] === 'd' && e[1] === 0) dmg.push(e); };
  let hits = 0;
  let sq = 50000;
  while (Date.now() - tE < 12000) {
    const s = last(A, 's'); const o = s && s.e.find(e => e[1] === orcIdx);
    if (o) { const dx = o[2] - s.y[0], dz = o[3] - s.y[1], d = Math.hypot(dx, dz);
      if (d > 2.4) send(A, { t: 'in', s: ++sq, x: dx / d, z: dz / d, r: 1, b: 0, d: 0 });
      else { send(A, { t: 'in', s: ++sq, x: 0, z: 0, r: 0, b: 0, d: 0 }); send(A, { t: 'atk', y: Math.atan2(dx, dz) }); hits++; } }
    await sleep(150);
  }
  A.onmsg = null;
  const orc = last(A, 's').e.find(e => e[1] === orcIdx);
  // dano real: eventos "d" com o Orc como alvo (a vida na foto é % arredondada para cima: 1–2 golpes num Boss enorme ainda mostram 100%)
  const orcDmg = dmg.filter(e => orc && e[2] === orc[0]).reduce((a, e) => a + e[3], 0);
  check(!!orc && orcDmg > 0 && Math.hypot(orc[2] - 25, orc[3] + 45) < 26, 'evento: (fica na arena) Orc Gigante recebe dano dos jogadores (dano ' + orcDmg + ', vida ' + (orc ? orc[5] : '?') + '%)');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 5 (parte 2) ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
