// Fase 6 ponta a ponta: painel do criador, crafting, poderes, guildas, rankings e anti-cheat.
import { connect, auth, send, waitFor, sleep } from './nxclient.mjs';
import { startServer } from './server-proc.mjs';
import { mkdtempSync, writeFileSync, readFileSync, existsSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
let checks = 0, fails = 0;
const check = (ok, name) => { checks++; if (!ok) { fails++; console.log('FALHA: ' + name); } else console.log('ok   ' + name); };
const data = mkdtempSync(join(tmpdir(), 'nx6-'));
writeFileSync(join(data, 'admins.txt'), 'Criador_1\n');
const PORT = 8798, URL = `ws://127.0.0.1:${PORT}/ws`;
const srv = startServer({ port: PORT, data });
await srv.ready;
async function player(name) { const c = await connect(URL); await auth(c, 'register', name, 'senha-' + name.toLowerCase()); c.w = await waitFor(c, m => m.t === 'welcome'); return c; }
try {
  const adm = await player('Criador_1'), j = await player('Joao_1');
  check(adm.w.adm === true && j.w.adm === false, 'painel: só a conta listada em dados/admins.txt é criadora');
  send(j, { t: 'adm', cmd: 'gold', n: 'Joao_1', q: 999999 });
  await sleep(400);
  check(!j.inbox.some(m => m.t === 'admr') && readFileSync(join(data, 'admin.log'), 'utf8').includes('NEGADO'), 'painel: jogador comum é negado e registrado no log');
  send(adm, { t: 'adm', cmd: 'give', n: 'Joao_1', item: 'mat_iron_ore', q: 10 });
  check((await waitFor(adm, m => m.t === 'admr')).r === 'given:10', 'painel: criador doa itens');
  send(adm, { t: 'adm', cmd: 'gold', n: 'Joao_1', q: 500 });
  await waitFor(adm, m => m.t === 'admr');
  send(j, { t: 'act', a: 'craft', r: 'rcp_crystal' });
  const cr = await waitFor(j, m => m.t === 'actr');
  const me = j.inbox.filter(m => m.t === 'me').pop();
  check(cr.r === 'Ok' && me.save.inv.some(x => x[1] === 'mat_magic_crystal') && me.save.gold === 480, 'crafting pelo servidor: 10 minérios + 20 ouro = 1 cristal');
  send(j, { t: 'pow', k: 'sup' });
  check((await waitFor(j, m => m.t === 'powr')).r === 'Locked', 'supreme bloqueada antes da evolução 5 (decidido no servidor)');
  send(adm, { t: 'guild', op: 'create', n: 'Ordem do Sol', sym: 'sun', col: '#f2c94c' });
  check((await waitFor(adm, m => m.t === 'guildr')).r === 'Ok', 'guilda criada');
  send(adm, { t: 'guild', op: 'invite', n: 'joao_1' });
  check((await waitFor(j, m => m.t === 'ginv')).g === 'Ordem do Sol', 'convite de guilda chega');
  send(j, { t: 'guild', op: 'accept' });
  const g = await waitFor(j, m => m.t === 'guild' && m.name);
  check(g.m.length === 2 && g.leader === 'Criador_1' && g.sym === 'sun', 'guilda com 2 membros, símbolo e líder');
  check(existsSync(join(data, 'guildas.json')), 'guildas salvas em disco');
  send(j, { t: 'rank', c: 'wealth' });
  const rk = await waitFor(j, m => m.t === 'rank');
  check(rk.l.length >= 2 && rk.l[0][0] === 'Joao_1', 'ranking de riqueza com todos os jogadores');
  send(adm, { t: 'adm', cmd: 'event_respawn', q: 15 });
  check((await waitFor(adm, m => m.t === 'admr')).r === 'respawn_min:15', 'criador ajusta o respawn do evento (10 min a 1 h)');
  for (let i = 0; i < 160 && !j.closed; i++) { send(j, { t: 'atk', y: 0 }); await sleep(66); }   // 15 golpes/s por 10 s (macro)
  await sleep(800);
  check(j.closed === 4001 || j.inbox.some(m => m.t === 'kicked' && m.r === 'anticheat'), 'anti-cheat: macro de ataque é desconectado e registrado');
  send(adm, { t: 'adm', cmd: 'ban', n: 'Joao_1' });
  await waitFor(adm, m => m.t === 'admr');
  const again = await connect(URL);
  check((await auth(again, 'login', 'Joao_1', 'senha-joao_1')).code === 'Banned', 'banimento pelo painel impede o login');
} catch (e) { fails++; console.log('ERRO: ' + e.stack); }
finally { await srv.stop(); }
console.log(`\nFase 6 ponta a ponta: ${checks} verificações, ${fails} falhas.`);
process.exit(fails ? 1 : 0);
