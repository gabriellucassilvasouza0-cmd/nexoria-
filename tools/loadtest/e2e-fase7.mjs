// Fase 7 ponta a ponta: base offline assinada, recusa de falsificação/replay e limite pelo tempo real.
import { connect, auth, send, waitFor, sleep } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const PORT = 8794, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT });
await srv.ready;
try {
  const c = await connect(URL); await auth(c, 'register', 'Off_1', 'senha-off-123');
  const w = await waitFor(c, m => m.t === 'welcome');
  send(c, { t: 'off_get' });
  const base = await waitFor(c, m => m.t === 'off_base');
  check(!!base.sig && JSON.parse(base.s).race === w.save.race, 'base offline chega assinada');
  const forged = JSON.parse(base.s); forged.gold = 999999999; forged.level = 400;
  send(c, { t: 'off_sync', issued: base.issued, s: JSON.stringify(forged), sig: base.sig, off: forged, played: 3600 });
  check((await waitFor(c, m => m.t === 'off_r')).err === 'bad_signature', 'base alterada é recusada (assinatura)');
  const other = await connect(URL); await auth(other, 'register', 'Off_2', 'senha-off-123'); await waitFor(other, m => m.t === 'welcome');
  send(other, { t: 'off_sync', issued: base.issued, s: base.s, sig: base.sig, off: JSON.parse(base.s), played: 10 });
  check((await waitFor(other, m => m.t === 'off_r')).err === 'bad_signature', 'base de outra conta é recusada');
  await sleep(1500);
  const cheat = JSON.parse(base.s); cheat.gold = 999999999; cheat.inv.push([90, 'lgd_super_fire_sword', 1, 0]);
  send(c, { t: 'off_sync', issued: base.issued, s: base.s, sig: base.sig, off: cheat, played: 36000 });
  const r = await waitFor(c, m => m.t === 'off_r');
  const me = c.inbox.filter(m => m.t === 'me').pop();
  check(!r.err && r.goldCut > 999990000 && me.save.gold < 1000 && !me.save.inv.some(x => x[1] === 'lgd_super_fire_sword'),
    `tempo informado (10 h) limitado pelo real (~1,5 s): ouro e lendária cortados (aceito ${r.gold}, cortado ${r.goldCut})`);
  send(c, { t: 'off_sync', issued: base.issued, s: base.s, sig: base.sig, off: cheat, played: 10 });
  check((await waitFor(c, m => m.t === 'off_r')).err === 'already_used', 'a mesma base não sincroniza duas vezes');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 7 ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
